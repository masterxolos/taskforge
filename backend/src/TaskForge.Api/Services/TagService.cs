using Microsoft.EntityFrameworkCore;
using TaskForge.Api.Data;
using TaskForge.Api.Models;

namespace TaskForge.Api.Services;

/// <summary>Etiket çözümleme sonucu: çözülen etiketler + bu turda oluşturulanların sayısı.</summary>
public record TagResolveResult(IReadOnlyList<Tag> Tags, int CreatedCount);

/// <summary>Etiket adlarını workspace kapsamında çözer (var olanı eşleştirir, yenisini oluşturur).</summary>
public interface ITagService
{
    /// <summary>Yetkilendirme çağıran tarafından doğrulanmış olmalıdır.</summary>
    Task<TagResolveResult> ResolveAsync(int workspaceId, IEnumerable<string> names, int userId);
}

public class TagService : ITagService
{
    private readonly AppDbContext _db;
    private readonly IActivityLogService _activity;

    public TagService(AppDbContext db, IActivityLogService activity)
    {
        _db = db;
        _activity = activity;
    }

    public async Task<TagResolveResult> ResolveAsync(int workspaceId, IEnumerable<string> names, int userId)
    {
        var cleaned = names
            .Select(n => n.Trim())
            .Where(n => n.Length > 0 && n.Length <= 50)
            .DistinctBy(n => TextFold.Fold(n))
            .ToList();

        if (cleaned.Count == 0) return new TagResolveResult([], 0);

        // SQLite'ta Contains case-sensitive olduğundan tüm workspace etiketleri çekilip
        // eşleştirme bellek içinde normalize edilerek yapılır (etiket sayısı küçük).
        var existing = await _db.Tags.AsNoTracking()
            .Where(t => t.WorkspaceId == workspaceId)
            .ToListAsync();
        // Büyük/küçük harf farkıyla aynı isimde birden fazla etiket olabilir; ilki kullanılır (çökme yerine).
        var byName = existing
            .GroupBy(t => TextFold.Fold(t.Name)!)
            .ToDictionary(g => g.Key, g => g.OrderBy(t => t.Id).First());

        var result = new List<Tag>();
        var createdCount = 0;
        foreach (var name in cleaned)
        {
            if (byName.TryGetValue(TextFold.Fold(name)!, out var found))
            {
                result.Add(found);
                continue;
            }

            var tag = new Tag
            {
                WorkspaceId = workspaceId,
                Name = name,
                Color = "#8c8c8c",
            };
            _db.Tags.Add(tag);
            _activity.Log(workspaceId, ActivityAction.TagCreated, userId, details: new { name });
            await _db.SaveChangesAsync();
            result.Add(tag);
            createdCount++;
        }

        return new TagResolveResult(result, createdCount);
    }
}