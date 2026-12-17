using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TaskForge.Api.Data;
using TaskForge.Api.Dtos;
using TaskForge.Api.Models;

namespace TaskForge.Api.Services;

/// <summary>Jira/Trello/Linear/Asana CSV dışa aktarımlarını TaskForge görevlerine dönüştürür.</summary>
public interface IImportService
{
    Task<ImportPreviewDto> PreviewAsync(string content);
    Task<ImportResultDto> ExecuteAsync(int userId, ImportRequest request);
}

public class ImportService : IImportService
{
    public const int MaxRows = 500;
    private const int MaxContentChars = 2_000_000;

    private readonly AppDbContext _db;
    private readonly ITagService _tags;
    private readonly IActivityLogService _activity;

    public ImportService(AppDbContext db, ITagService tags, IActivityLogService activity)
    {
        _db = db;
        _tags = tags;
        _activity = activity;
    }

    // ---------- Başlık imzaları (normalize: küçük harf, kırpılmış) ----------

    private static readonly string[] TitleCandidates = ["summary", "card", "title", "task name", "name"];
    private static readonly string[] DescriptionCandidates = ["description", "notes", "details", "content"];
    private static readonly string[] StatusCandidates = ["status", "state", "list", "stage", "column"];
    private static readonly string[] PriorityCandidates = ["priority", "importance"];
    private static readonly string[] AssigneeCandidates = ["assignee", "members", "member", "assigned to", "owner"];
    private static readonly string[] LabelCandidates = ["labels", "tags", "label", "tag"];
    private static readonly string[] DueDateCandidates = ["due date", "duedate", "deadline", "due on", "end date"];

    public async Task<ImportPreviewDto> PreviewAsync(string content)
    {
        if (content is { Length: > MaxContentChars })
            throw new BadRequestException("CSV content is too large (max ~2 MB).");

        var rows = ParseContent(content);
        if (rows.Count == 0) throw new BadRequestException("The CSV file is empty.");

        var header = rows[0].Select(Normalize).ToList();
        var source = DetectSource(header);
        var mapping = BuildMapping(rows[0]); // orijinal başlıklar (gösterim için)

        if (mapping.Title is null)
            throw new BadRequestException("No title column found. Expected one of: " + string.Join(", ", TitleCandidates) + ".");

        var dataRows = rows.Skip(1).ToList();
        var warnings = new List<string>();
        if (dataRows.Count > MaxRows)
            warnings.Add($"File has {dataRows.Count} rows; only the first {MaxRows} will be imported.");
        if (mapping.Status is null)
            warnings.Add("No status column found — all tasks will be created as 'Todo'.");
        if (source == ImportSource.Generic)
            warnings.Add("Unknown format: columns were matched generically. Review the mapping before importing.");

        var sample = dataRows.Take(10).Select(r => new Dictionary<string, string>
        {
            ["title"] = MapCell(header, mapping.Title, r) ?? "",
            ["status"] = MapStatus(MapCell(header, mapping.Status, r)).ToString(),
            ["priority"] = MapPriority(MapCell(header, mapping.Priority, r)).ToString(),
            ["assignee"] = MapCell(header, mapping.Assignee, r) ?? "",
            ["labels"] = MapCell(header, mapping.Labels, r) ?? "",
            ["dueDate"] = ParseDueDate(MapCell(header, mapping.DueDate, r))?.ToString("yyyy-MM-dd") ?? "",
        }).ToList();

        return new ImportPreviewDto(source, mapping, dataRows.Count, sample, warnings);
    }

    public async Task<ImportResultDto> ExecuteAsync(int userId, ImportRequest request)
    {
        if (request.Content.Length > MaxContentChars)
            throw new BadRequestException("CSV content is too large (max ~2 MB).");

        var rows = ParseContent(request.Content);
        if (rows.Count < 2) throw new BadRequestException("The CSV file has no data rows.");

        var header = rows[0].Select(Normalize).ToList();
        var source = DetectSource(header);
        var mapping = BuildMapping(rows[0]); // orijinal başlıklar (gösterim için)
        if (mapping.Title is null)
            throw new BadRequestException("No title column found in the CSV.");

        // Hedef proje workspace'e ait olmalı.
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == request.ProjectId);
        if (project is null || project.WorkspaceId != request.WorkspaceId)
            throw new NotFoundException("Project not found in this workspace.");

        var dataRows = rows.Skip(1).Take(MaxRows).ToList();

        // Üyeler (atama eşleştirmesi için) ve mevcut görev sayısı (sıralama için).
        var members = await _db.Users
            .Where(u => _db.WorkspaceMembers.Any(m => m.WorkspaceId == request.WorkspaceId && m.UserId == u.Id))
            .ToListAsync();
        // Aynı görünen ada sahip birden fazla üye olabilir: bu isimler belirsizdir ve eşleştirilmez
        // (e-posta ile eşleştirme yine çalışır). Önceden ToDictionary burada 500 hatası veriyordu.
        var memberByName = members
            .GroupBy(m => TextFold.Fold(m.DisplayName)!)
            .Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.First());
        var memberByEmail = members.ToDictionary(m => m.Email.ToLowerInvariant(), m => m);

        // Sıra her durum sütununda ayrı tutulur: her sütun için mevcut en büyük OrderIndex'ten devam edilir.
        var nextOrderIndex = await _db.Tasks
            .Where(t => t.ProjectId == request.ProjectId)
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Next = g.Max(t => t.OrderIndex) + 1 })
            .ToDictionaryAsync(x => x.Status, x => x.Next);

        // Tüm satırlardaki etiket adlarını topla ve tek turda çöz (idempotent).
        var allLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in dataRows)
            foreach (var label in SplitMulti(MapCell(header, mapping.Labels, row)))
                if (label.Length is > 0 and <= 50) allLabels.Add(label);

        var resolved = await _tags.ResolveAsync(request.WorkspaceId, allLabels, userId);
        var tagByName = resolved.Tags
            .GroupBy(t => TextFold.Fold(t.Name)!)
            .ToDictionary(g => g.Key, g => g.First());
        var tagsCreated = resolved.CreatedCount;

        var created = 0;
        var skipped = 0;
        var unmatchedAssignees = 0;
        var errors = new List<string>();

        foreach (var row in dataRows)
        {
            var title = MapCell(header, mapping.Title, row)?.Trim();
            if (string.IsNullOrEmpty(title))
            {
                skipped++;
                continue;
            }
            if (title.Length > 300) title = title[..300];

            var status = MapStatus(MapCell(header, mapping.Status, row));
            var orderIndex = nextOrderIndex.GetValueOrDefault(status);
            nextOrderIndex[status] = orderIndex + 1;

            var task = new TaskItem
            {
                ProjectId = request.ProjectId,
                Title = title,
                Description = NullIfEmpty(MapCell(header, mapping.Description, row)),
                Status = status,
                Priority = MapPriority(MapCell(header, mapping.Priority, row)),
                OrderIndex = orderIndex,
                DueDate = ParseDueDate(MapCell(header, mapping.DueDate, row)),
                CreatedById = userId,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };

            var assigneeRaw = MapCell(header, mapping.Assignee, row);
            if (!string.IsNullOrWhiteSpace(assigneeRaw))
            {
                var matched = MatchMember(assigneeRaw, memberByName, memberByEmail);
                if (matched is not null) task.AssigneeId = matched.Id;
                else unmatchedAssignees++;
            }

            foreach (var label in SplitMulti(MapCell(header, mapping.Labels, row)))
            {
                if (tagByName.TryGetValue(TextFold.Fold(label)!, out var tag) && task.Tags.All(tt => tt.TagId != tag.Id))
                    task.Tags.Add(new TaskTag { TagId = tag.Id });
            }

            _db.Tasks.Add(task);
            created++;
        }

        // Aktivite kaydı aynı SaveChanges ile yazılır (önceden SaveChanges'ten sonra eklendiği için hiç kaydedilmiyordu).
        _activity.Log(request.WorkspaceId, ActivityAction.TaskImported, userId, projectId: request.ProjectId,
            details: new { source = source.ToString(), fileName = request.FileName, created, skipped });
        await _db.SaveChangesAsync();

        return new ImportResultDto(created, skipped, unmatchedAssignees, tagsCreated, errors);
    }

    // ---------- Yardımcılar ----------

    private List<List<string>> ParseContent(string content)
    {
        if (string.IsNullOrWhiteSpace(content)) throw new BadRequestException("CSV content is required.");
        var rows = CsvParser.Parse(content);
        if (rows.Count == 0) throw new BadRequestException("The CSV file is empty.");
        return rows;
    }

    private static string Normalize(string s) =>
        s.Trim().Trim('\uFEFF').ToLowerInvariant();

    private static ImportSource DetectSource(List<string> header)
    {
        var set = header.ToHashSet();
        if (set.Contains("issue key") || (set.Contains("summary") && set.Contains("status")))
            return ImportSource.Jira;
        if (set.Contains("list") && set.Contains("card"))
            return ImportSource.Trello;
        if ((set.Contains("title") && (set.Contains("state") || set.Contains("team"))) || set.Contains("issue id"))
            return ImportSource.Linear;
        if (set.Contains("task name"))
            return ImportSource.Asana;
        return ImportSource.Generic;
    }

    private static ImportMappingDto BuildMapping(List<string> rawHeader)
    {
        // Eşleştirme normalize edilmiş başlıklardan yapılır; DTO'ya orijinal (gösterilebilir) ad yazılır.
        var norm = rawHeader.Select(Normalize).ToList();

        string? Find(string[] candidates)
        {
            for (var i = 0; i < norm.Count; i++)
                if (candidates.Contains(norm[i])) return rawHeader[i];

            // tam eşleşme yoksa "due date (utc)" gibi varyantlar için prefix fallback
            foreach (var c in candidates)
            {
                var idx = norm.FindIndex(h => h.StartsWith(c, StringComparison.Ordinal));
                if (idx >= 0) return rawHeader[idx];
            }
            return null;
        }

        return new ImportMappingDto(
            Find(TitleCandidates), Find(DescriptionCandidates), Find(StatusCandidates),
            Find(PriorityCandidates), Find(AssigneeCandidates), Find(LabelCandidates), Find(DueDateCandidates));
    }

    /// <summary>Bir hücreyi okur: eşleşen başlık yoksa null. mappedHeader orijinal büyük/küçük harflidir.</summary>
    private static string? MapCell(List<string> normalizedHeader, string? mappedHeader, List<string> row)
    {
        if (mappedHeader is null) return null;
        var idx = normalizedHeader.IndexOf(Normalize(mappedHeader));
        if (idx < 0 || idx >= row.Count) return null;
        return row[idx];
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>Çok değerli hücreleri ayırır: "a, b; c" → [a, b, c].</summary>
    private static IEnumerable<string> SplitMulti(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return [];
        return value.Split([',', ';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>Durum anahtar kelimelerini WorkflowStatus'a eşler; bilinmeyen → Todo.</summary>
    public static WorkflowStatus MapStatus(string? raw)
    {
        var s = (raw ?? "").Trim().ToLowerInvariant();
        if (s.Length == 0) return WorkflowStatus.Todo;

        if (ContainsAny(s, "done", "closed", "completed", "complete", "finished", "resolved", "shipped", "kapat"))
            return WorkflowStatus.Done;
        if (ContainsAny(s, "in progress", "doing", "started", "development", "in review", "review", "qa", "testing", "active"))
            return WorkflowStatus.InProgress;
        if (ContainsAny(s, "backlog", "idea", "triage", "future", "someday", "icebox"))
            return WorkflowStatus.Backlog;
        // "to do"/"todo"/"open"/"new"/"next" ve diğerleri → Todo (varsayılan akış).
        return WorkflowStatus.Todo;
    }

    /// <summary>Öncelik anahtar kelimelerini TaskPriority'ye eşler; bilinmeyen → Medium.</summary>
    public static TaskPriority MapPriority(string? raw)
    {
        var s = (raw ?? "").Trim().ToLowerInvariant();
        if (s.Length == 0) return TaskPriority.Medium;

        if (ContainsAny(s, "urgent", "critical", "blocker", "highest")) return TaskPriority.Urgent;
        if (ContainsAny(s, "high", "major", "important")) return TaskPriority.High;
        if (ContainsAny(s, "low", "minor", "trivial", "lowest")) return TaskPriority.Low;
        return TaskPriority.Medium; // medium/normal/default ve bilinmeyenler
    }

    private static bool ContainsAny(string value, params string[] keywords) =>
        keywords.Any(k => value.Contains(k, StringComparison.Ordinal));

    /// <summary>Atama eşleştirmesi: tam ad veya e-posta (büyük/küçük harf duyarsız).</summary>
    private static User? MatchMember(string raw, Dictionary<string, User> byName, Dictionary<string, User> byEmail)
    {
        foreach (var token in SplitMulti(raw))
        {
            if (byName.TryGetValue(TextFold.Fold(token)!, out var byDisplayName)) return byDisplayName;
            if (byEmail.TryGetValue(token.ToLowerInvariant(), out var byMail)) return byMail;
        }
        return null;
    }

    /// <summary>Çoklu tarih biçimlerini dener; başarısızsa null.</summary>
    public static DateTime? ParseDueDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var s = raw.Trim();

        string[] formats = ["yyyy-MM-dd", "MM/dd/yyyy", "dd.MM.yyyy", "MMM d, yyyy", "MMMM d, yyyy", "d MMM yyyy"];
        if (DateTime.TryParseExact(s, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact))
            return DateTime.SpecifyKind(exact.Date, DateTimeKind.Utc);

        // ISO 8601 (ör. 2026-12-16T00:00:00Z) ve serbest biçimler.
        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var loose))
            return loose.Date;

        return null;
    }
}