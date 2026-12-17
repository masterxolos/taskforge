using System.Net;
using System.Net.Http.Json;
using System.Text;
using TaskForge.Api.Dtos;
using TaskForge.Api.Models;
using TaskForge.Api.Services;

namespace TaskForge.Api.Tests;

/// <summary>CsvParser birim testleri (HTTP'siz, saf mantık).</summary>
public class CsvParserTests
{
    [Fact]
    public void Parse_SimpleRows_ReturnsCells()
    {
        var rows = CsvParser.Parse("a,b,c\n1,2,3");
        Assert.Equal(2, rows.Count);
        Assert.Equal(["a", "b", "c"], rows[0]);
        Assert.Equal(["1", "2", "3"], rows[1]);
    }

    [Fact]
    public void Parse_QuotedFields_HandlesCommasNewlinesAndEscapedQuotes()
    {
        var content = "\"hello, world\",\"line1\nline2\",\"say \"\"hi\"\"\"\nplain,row";
        var rows = CsvParser.Parse(content);

        Assert.Equal(2, rows.Count);
        Assert.Equal("hello, world", rows[0][0]);
        Assert.Equal("line1\nline2", rows[0][1]);
        Assert.Equal("say \"hi\"", rows[0][2]);
        Assert.Equal(["plain", "row"], rows[1]);
    }

    [Fact]
    public void Parse_StripsBom_AndSkipsBlankLines()
    {
        var rows = CsvParser.Parse("\uFEFFa,b\n\nc,d");
        Assert.Equal(2, rows.Count);
        Assert.Equal("a", rows[0][0]); // BOM başlıktan temizlenmiş olmalı
        Assert.Equal("c", rows[1][0]);
    }

    [Fact]
    public void Parse_CrlfLineEndings_Works()
    {
        var rows = CsvParser.Parse("a,b\r\nc,d\r\n");
        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public void Escape_QuotesAndSeparators()
    {
        Assert.Equal("plain", CsvParser.Escape("plain"));
        Assert.Equal("\"a,b\"", CsvParser.Escape("a,b"));
        Assert.Equal("\"say \"\"hi\"\"\"", CsvParser.Escape("say \"hi\""));
        Assert.Equal(string.Empty, CsvParser.Escape(null));
    }

    [Fact]
    public void FormatRow_ThenParse_RoundTrips()
    {
        var fields = new string?[] { "id", "title with, comma", "quote\"inside", null };
        var line = CsvParser.FormatRow(fields);
        var rows = CsvParser.Parse(line + "\n");

        Assert.Single(rows);
        Assert.Equal("id", rows[0][0]);
        Assert.Equal("title with, comma", rows[0][1]);
        Assert.Equal("quote\"inside", rows[0][2]);
    }
}

/// <summary>ImportService saf dönüştürme mantığı testleri (DB gerektirmez).</summary>
public class ImportMappingTests
{
    private static readonly ImportService Service = new(null!, null!, null!);

    [Theory]
    [InlineData("Done", WorkflowStatus.Done)]
    [InlineData("Closed", WorkflowStatus.Done)]
    [InlineData("completed", WorkflowStatus.Done)]
    [InlineData("In Progress", WorkflowStatus.InProgress)]
    [InlineData("Doing", WorkflowStatus.InProgress)]
    [InlineData("Backlog", WorkflowStatus.Backlog)]
    [InlineData("Idea", WorkflowStatus.Backlog)]
    [InlineData("To Do", WorkflowStatus.Todo)]
    [InlineData("", WorkflowStatus.Todo)]
    [InlineData("garbage-value", WorkflowStatus.Todo)]
    public void MapStatus_MapsKeywords(string raw, WorkflowStatus expected) =>
        Assert.Equal(expected, ImportService.MapStatus(raw));

    [Theory]
    [InlineData("Urgent", TaskPriority.Urgent)]
    [InlineData("Critical", TaskPriority.Urgent)]
    [InlineData("High", TaskPriority.High)]
    [InlineData("Major", TaskPriority.High)]
    [InlineData("Low", TaskPriority.Low)]
    [InlineData("Medium", TaskPriority.Medium)]
    [InlineData(null, TaskPriority.Medium)]
    public void MapPriority_MapsKeywords(string? raw, TaskPriority expected) =>
        Assert.Equal(expected, ImportService.MapPriority(raw));

    [Theory]
    [InlineData("2026-12-31", new[] { 2026, 12, 31 })]
    [InlineData("12/31/2026", new[] { 2026, 12, 31 })]
    [InlineData("31.12.2026", new[] { 2026, 12, 31 })]
    [InlineData("Dec 31, 2026", new[] { 2026, 12, 31 })]
    [InlineData("2026-12-31T00:00:00Z", new[] { 2026, 12, 31 })]
    public void ParseDueDate_MultipleFormats(string raw, int[] expected)
    {
        var result = ImportService.ParseDueDate(raw);
        Assert.NotNull(result);
        Assert.Equal(expected[0], result!.Value.Year);
        Assert.Equal(expected[1], result.Value.Month);
        Assert.Equal(expected[2], result.Value.Day);
    }

    [Theory]
    [InlineData("not-a-date")]
    [InlineData(null)]
    [InlineData("")]
    public void ParseDueDate_InvalidReturnsNull(string? raw) =>
        Assert.Null(ImportService.ParseDueDate(raw));

    [Fact]
    public async Task Preview_JiraCsv_DetectsSourceAndMapping()
    {
        var csv = "Issue key,Summary,Status,Priority,Assignee,Labels,Due Date\n" +
                  "PROJ-1,First task,In Progress,High,alice@taskforge.dev,bug;urgent,2026-12-31\n";

        var preview = await Service.PreviewAsync(csv);

        Assert.Equal(ImportSource.Jira, preview.Source);
        Assert.Equal("Summary", preview.Mapping.Title);
        Assert.Equal("Status", preview.Mapping.Status);
        Assert.Equal(1, preview.RowCount);
        Assert.Single(preview.SampleRows);
        Assert.Equal("First task", preview.SampleRows[0]["title"]);
        Assert.Equal("InProgress", preview.SampleRows[0]["status"]);
    }

    [Fact]
    public async Task Preview_TrelloCsv_DetectsSource()
    {
        var csv = "List,Card,Members,Labels\nTo Do,My card,,\n";
        var preview = await Service.PreviewAsync(csv);
        Assert.Equal(ImportSource.Trello, preview.Source);
    }

    [Fact]
    public async Task Preview_MissingTitleColumn_ThrowsBadRequest()
    {
        var csv = "Status,Priority\nDone,High\n";
        await Assert.ThrowsAsync<BadRequestException>(() => Service.PreviewAsync(csv));
    }

    [Fact]
    public async Task Preview_EmptyContent_ThrowsBadRequest() =>
        await Assert.ThrowsAsync<BadRequestException>(() => Service.PreviewAsync(""));
}

/// <summary>Export/import uç noktalarının entegrasyon testleri.</summary>
public class ExportImportTests : ApiTestBase
{
    [Fact]
    public async Task ExportCsv_Member_ReturnsFileWithTasks()
    {
        var (token, _) = await RegisterAsync("export-csv@taskforge.dev");
        var ws = await CreateWorkspaceAsync(token);
        var project = await CreateProjectAsync(token, ws, "Export Project");

        // Etiket + alt görev + yorumlu bir görev oluştur.
        var resolveResp = await SendAsync(HttpMethod.Post, "/api/tags/resolve", token,
            new { workspaceId = ws, names = new[] { "bug" } });
        resolveResp.EnsureSuccessStatusCode();
        var resolvedTags = await resolveResp.Content.ReadFromJsonAsync<List<TagDto>>(Json);
        Assert.NotNull(resolvedTags);
        var tagId = resolvedTags![0].Id;

        var task = await CreateTaskAsync(token, project, new Dictionary<string, object?>
        {
            ["title"] = "Exportable task",
            ["description"] = "Has a comma, and \"quotes\"",
            ["status"] = WorkflowStatus.InProgress,
            ["priority"] = TaskPriority.High,
            ["tagIds"] = new[] { tagId },
        });
        await SendAsync(HttpMethod.Post, $"/api/tasks/{task.Id}/subtasks", token, new { title = "Sub step" });
        await SendAsync(HttpMethod.Post, $"/api/tasks/{task.Id}/comments", token, new { content = "Nice work" });

        var response = await SendAsync(HttpMethod.Get, $"/api/projects/{project}/export?format=csv", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("text/csv", response.Content.Headers.ContentType?.ToString());

        var csv = await response.Content.ReadAsStringAsync();
        Assert.Contains("Title", csv);                 // başlık satırı
        Assert.Contains("Exportable task", csv);
        Assert.Contains("\"Has a comma, and \"\"quotes\"\"\"", csv); // kaçış doğruluğu
        Assert.Contains("InProgress", csv);
        Assert.Contains("High", csv);
        Assert.Contains("bug", csv);                   // etiket
        Assert.Contains("Sub step [ ]", csv);          // alt görev
        Assert.Contains("Nice work", csv);             // yorum
    }

    [Fact]
    public async Task ExportJson_Member_ReturnsFullStructure()
    {
        var (token, _) = await RegisterAsync("export-json@taskforge.dev");
        var ws = await CreateWorkspaceAsync(token);
        var project = await CreateProjectAsync(token, ws);

        var taskA = await CreateTaskAsync(token, project, new Dictionary<string, object?> { ["title"] = "Parent" });
        var taskB = await CreateTaskAsync(token, project, new Dictionary<string, object?> { ["title"] = "Child" });
        await SendAsync(HttpMethod.Post, $"/api/tasks/{taskB.Id}/dependencies", token,
            new { dependsOnTaskId = taskA.Id });

        var response = await SendAsync(HttpMethod.Get, $"/api/projects/{project}/export?format=json", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("application/json", response.Content.Headers.ContentType?.ToString());

        using var doc = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.Equal(project.ToString(), root.GetProperty("project").GetProperty("id").GetInt32().ToString());
        var tasks = root.GetProperty("tasks").EnumerateArray().ToList();
        Assert.Equal(2, tasks.Count);

        var child = tasks.First(t => t.GetProperty("title").GetString() == "Child");
        var dep = child.GetProperty("dependencies")[0];
        Assert.Equal(taskA.Id, dep.GetProperty("dependsOnTaskId").GetInt32());
    }

    [Fact]
    public async Task Export_NonMember_Returns404()
    {
        var (ownerToken, _) = await RegisterAsync("export-owner@taskforge.dev");
        var ws = await CreateWorkspaceAsync(ownerToken);
        var project = await CreateProjectAsync(ownerToken, ws);

        var (outsiderToken, _) = await RegisterAsync("export-outsider@taskforge.dev");
        var response = await SendAsync(HttpMethod.Get, $"/api/projects/{project}/export", outsiderToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Export_Unauthenticated_Returns401()
    {
        var (token, _) = await RegisterAsync("export-auth@taskforge.dev");
        var ws = await CreateWorkspaceAsync(token);
        var project = await CreateProjectAsync(token, ws);

        var response = await SendAsync(HttpMethod.Get, $"/api/projects/{project}/export", token: null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Import_JiraCsv_CreatesTasksWithMapping()
    {
        var (token, userId) = await RegisterAsync("import-jira@taskforge.dev", displayName: "Import Bot");
        var ws = await CreateWorkspaceAsync(token);
        var project = await CreateProjectAsync(token, ws);

        // İkinci kullanıcıyı üye yap; atama e-posta eşleştirmesi bunu bulmalı.
        var (otherToken, _) = await RegisterAsync("import-target@taskforge.dev", displayName: "Target Person");
        await AddMemberAsync(token, ws, "import-target@taskforge.dev", "Member");

        var csv = string.Join('\n',
            "Issue key,Summary,Status,Priority,Assignee,Labels,Due Date",
            "PROJ-1,Imported one,Done,Urgent,import-target@taskforge.dev,alpha; beta,2026-12-31",
            "PROJ-2,Imported two,Backlog,Low,,gamma",
            "PROJ-3,,Todo,High,,");

        var runResp = await SendAsync(HttpMethod.Post, "/api/import", token, new
        {
            workspaceId = ws,
            projectId = project,
            fileName = "jira-export.csv",
            content = csv,
        });
        runResp.EnsureSuccessStatusCode();

        var result = await runResp.Content.ReadFromJsonAsync<ImportResultDto>(Json);
        Assert.NotNull(result);
        Assert.Equal(2, result!.Created);   // boş başlı satır atlandı
        Assert.Equal(1, result.Skipped);
        Assert.Equal(0, result.UnmatchedAssignees);
        Assert.Equal(3, result.TagsCreated); // alpha, beta, gamma

        // Görevler gerçekten oluştu mu + eşlemeler doğru mu?
        var page = await GetTasksAsync(token, $"projectId={project}&pageSize=50");
        Assert.Equal(2, page.Items.Count);

        var one = page.Items.First(t => t.Title == "Imported one");
        Assert.Equal(WorkflowStatus.Done, one.Status);
        Assert.Equal(TaskPriority.Urgent, one.Priority);
        Assert.NotNull(one.AssigneeId);

        var two = page.Items.First(t => t.Title == "Imported two");
        Assert.Equal(WorkflowStatus.Backlog, two.Status);
        Assert.Null(two.AssigneeId);
    }

    [Fact]
    public async Task Import_PreviewReportsSourceAndWarnings()
    {
        var (token, _) = await RegisterAsync("import-preview@taskforge.dev");
        var ws = await CreateWorkspaceAsync(token);

        var csv = "Summary,Status\nOnly task,Doing\n";
        var resp = await SendAsync(HttpMethod.Post, "/api/import/preview", token, new
        {
            workspaceId = ws,
            projectId = 0,
            content = csv,
        });
        resp.EnsureSuccessStatusCode();

        var preview = await resp.Content.ReadFromJsonAsync<ImportPreviewDto>(Json);
        Assert.NotNull(preview);
        Assert.Equal(1, preview!.RowCount);
        Assert.Equal("Summary", preview.Mapping.Title);
    }

    [Fact]
    public async Task Import_WrongWorkspaceProject_Rejected()
    {
        var (tokenA, _) = await RegisterAsync("import-ws-a@taskforge.dev");
        var wsA = await CreateWorkspaceAsync(tokenA, "WS A");
        var projectB = await CreateProjectAsync(tokenA, wsA);

        // Başka workspace üyesi: proje kendi workspace'inde değil → reddedilmeli.
        var (tokenB, _) = await RegisterAsync("import-ws-b@taskforge.dev");
        var wsB = await CreateWorkspaceAsync(tokenB, "WS B");

        var csv = "Summary\nSneaky task\n";
        var resp = await SendAsync(HttpMethod.Post, "/api/import", tokenB, new
        {
            workspaceId = wsB,
            projectId = projectB, // wsA'ya ait
            content = csv,
        });

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task Import_ViewerRole_Forbidden()
    {
        var (adminToken, _) = await RegisterAsync("import-admin@taskforge.dev");
        var ws = await CreateWorkspaceAsync(adminToken);
        var project = await CreateProjectAsync(adminToken, ws);

        var (viewerToken, _) = await RegisterAsync("import-viewer@taskforge.dev");
        await AddMemberAsync(adminToken, ws, "import-viewer@taskforge.dev", "Viewer");

        var csv = "Summary\nNope\n";
        var resp = await SendAsync(HttpMethod.Post, "/api/import", viewerToken, new
        {
            workspaceId = ws,
            projectId = project,
            content = csv,
        });

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task Import_WithMembersSharingADisplayName_Succeeds_AndIsLogged()
    {
        var (token, _) = await RegisterAsync("import-dup-owner@taskforge.dev", displayName: "Same Name");
        var ws = await CreateWorkspaceAsync(token);
        var project = await CreateProjectAsync(token, ws);
        await RegisterAsync("import-dup-other@taskforge.dev", displayName: "Same Name");
        await AddMemberAsync(token, ws, "import-dup-other@taskforge.dev", "Member");

        var csv = string.Join('\n',
            "Summary,Status,Assignee",
            "First,Todo,Same Name",
            "Second,Todo,import-dup-other@taskforge.dev",
            "Third,Done,");

        var runResp = await SendAsync(HttpMethod.Post, "/api/import", token, new
        {
            workspaceId = ws,
            projectId = project,
            fileName = "dup.csv",
            content = csv,
        });
        Assert.Equal(HttpStatusCode.OK, runResp.StatusCode);

        var result = await runResp.Content.ReadFromJsonAsync<ImportResultDto>(Json);
        Assert.Equal(3, result!.Created);
        Assert.Equal(1, result.UnmatchedAssignees); // "Same Name" belirsiz: iki üyeye uyuyor

        // Her durum sütunu kendi içinde 0'dan numaralanır.
        var page = await GetTasksAsync(token, $"projectId={project}&pageSize=50");
        Assert.Equal(0, page.Items.Single(t => t.Title == "First").OrderIndex);
        Assert.Equal(1, page.Items.Single(t => t.Title == "Second").OrderIndex);
        Assert.Equal(0, page.Items.Single(t => t.Title == "Third").OrderIndex);

        var activity = await SendAsync(HttpMethod.Get, $"/api/workspaces/{ws}/activity?page=1&pageSize=50", token);
        var log = await activity.Content.ReadFromJsonAsync<PagedResult<ActivityLogDto>>(Json);
        Assert.Contains(log!.Items, a => a.Action.ToString() == "TaskImported" && a.ProjectId == project);
    }

    [Fact]
    public async Task ExportCsv_FormulaLikeTitle_IsNeutralized()
    {
        var (token, _) = await RegisterAsync("export-formula@taskforge.dev");
        var ws = await CreateWorkspaceAsync(token);
        var project = await CreateProjectAsync(token, ws);
        await CreateTaskAsync(token, project, new Dictionary<string, object?>
        {
            ["title"] = "=HYPERLINK(\"http://example.invalid\",\"x\")",
        });

        var response = await SendAsync(HttpMethod.Get, $"/api/projects/{project}/export?format=csv", token);
        var csv = await response.Content.ReadAsStringAsync();

        Assert.Contains("'=HYPERLINK", csv);
        Assert.DoesNotContain(",=HYPERLINK", csv);
        Assert.DoesNotContain(",\"=HYPERLINK", csv);
    }
}
