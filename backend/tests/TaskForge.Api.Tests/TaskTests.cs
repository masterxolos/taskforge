using System.Net;
using System.Net.Http.Json;
using TaskForge.Api.Dtos;

namespace TaskForge.Api.Tests;

public class TaskTests : ApiTestBase
{
    private async Task<(string Token, int ProjectId)> SetupProjectAsync()
    {
        var (token, _) = await RegisterAsync("tasks-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);
        var projectId = await CreateProjectAsync(token, wsId);
        return (token, projectId);
    }

    [Fact]
    public async Task Create_AppendsTaskToEndOfStatusColumn()
    {
        var (token, projectId) = await SetupProjectAsync();

        var first = await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "Todo" });
        var second = await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "Todo" });

        Assert.Equal(0, first.OrderIndex);
        Assert.Equal(1, second.OrderIndex);
    }

    [Fact]
    public async Task Create_EmptyTitle_Returns400()
    {
        var (token, projectId) = await SetupProjectAsync();

        var response = await SendAsync(HttpMethod.Post, "/api/tasks", token,
            new { projectId, title = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithNonMemberAssignee_Returns400()
    {
        var (token, projectId) = await SetupProjectAsync();
        var (_, aliceId) = await RegisterAsync("tasks-alice@taskforge.dev");

        var response = await SendAsync(HttpMethod.Post, "/api/tasks", token,
            new { projectId, title = "Bad assignee", assigneeId = aliceId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_Pagination_ReturnsEnvelopeShape()
    {
        var (token, projectId) = await SetupProjectAsync();
        for (var i = 0; i < 5; i++)
            await CreateTaskAsync(token, projectId);

        var page1 = await GetTasksAsync(token, $"projectId={projectId}&page=1&pageSize=2");
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(5, page1.TotalCount);
        Assert.Equal(3, page1.TotalPages);
        Assert.Equal(1, page1.Page);

        var page3 = await GetTasksAsync(token, $"projectId={projectId}&page=3&pageSize=2");
        Assert.Single(page3.Items);
    }

    [Fact]
    public async Task List_FiltersByStatus()
    {
        var (token, projectId) = await SetupProjectAsync();
        await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "Todo" });
        await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "Done" });

        var result = await GetTasksAsync(token, $"projectId={projectId}&status=Done");

        Assert.Single(result.Items);
        Assert.All(result.Items, t => Assert.Equal("Done", t.Status.ToString()));
    }

    [Fact]
    public async Task List_SearchesTitleAndDescription()
    {
        var (token, projectId) = await SetupProjectAsync();
        await CreateTaskAsync(token, projectId, new Dictionary<string, object?>
        {
            ["title"] = "Alpha release",
            ["description"] = "Contains beta notes inside",
        });
        await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["title"] = " unrelated" });

        var byTitle = await GetTasksAsync(token, $"projectId={projectId}&search=alpha");
        Assert.Single(byTitle.Items);

        var byDescription = await GetTasksAsync(token, $"projectId={projectId}&search=beta notes");
        Assert.Single(byDescription.Items);

        var noMatch = await GetTasksAsync(token, $"projectId={projectId}&search=zzz-nothing");
        Assert.Empty(noMatch.Items);
    }

    [Fact]
    public async Task List_SortsByDueDateAscending_WithNullsLast()
    {
        var (token, projectId) = await SetupProjectAsync();
        var now = DateTime.UtcNow;

        var noDue = await CreateTaskAsync(token, projectId);
        var later = await CreateTaskAsync(token, projectId, new Dictionary<string, object?>
        {
            ["dueDate"] = now.AddDays(5).ToString("O"),
        });
        var sooner = await CreateTaskAsync(token, projectId, new Dictionary<string, object?>
        {
            ["dueDate"] = now.AddDays(1).ToString("O"),
        });

        var result = await GetTasksAsync(token, $"projectId={projectId}&sortBy=DueDate&sortDir=Asc");

        Assert.Equal(new[] { sooner.Id, later.Id, noDue.Id }, result.Items.Select(t => t.Id).ToArray());
    }

    [Fact]
    public async Task GetDetail_IncludesSubtasksAndDependencies()
    {
        var (token, projectId) = await SetupProjectAsync();
        var taskA = await CreateTaskAsync(token, projectId);
        var taskB = await CreateTaskAsync(token, projectId);

        await SendAsync(HttpMethod.Post, $"/api/tasks/{taskA.Id}/subtasks", token, new { title = "Sub one" });
        await SendAsync(HttpMethod.Post, $"/api/tasks/{taskB.Id}/dependencies", token,
            new { dependsOnTaskId = taskA.Id });

        var detailA = await (await SendAsync(HttpMethod.Get, $"/api/tasks/{taskA.Id}", token))
            .Content.ReadFromJsonAsync<TaskDetailDto>(Json);
        Assert.Single(detailA!.Subtasks);
        Assert.Equal("Sub one", detailA.Subtasks[0].Title);

        var detailB = await (await SendAsync(HttpMethod.Get, $"/api/tasks/{taskB.Id}", token))
            .Content.ReadFromJsonAsync<TaskDetailDto>(Json);
        Assert.Single(detailB!.DependsOn);
        Assert.Equal(taskA.Title, detailB.DependsOn[0].DependsOnTitle);
    }

    [Fact]
    public async Task Update_AppliesFields_AndClearsAssigneeAndDueDate()
    {
        var (token, projectId) = await SetupProjectAsync();
        var (_, aliceId) = await RegisterAsync("tasks-alice2@taskforge.dev");
        var wsResponse = await SendAsync(HttpMethod.Get, "/api/workspaces", token);
        var workspaces = await wsResponse.Content.ReadFromJsonAsync<List<WorkspaceDto>>(Json);
        await AddMemberAsync(token, workspaces![0].Id, "tasks-alice2@taskforge.dev", "Member");

        var task = await CreateTaskAsync(token, projectId, new Dictionary<string, object?>
        {
            ["assigneeId"] = aliceId,
            ["dueDate"] = DateTime.UtcNow.AddDays(3).ToString("O"),
        });

        // PUT tüm alanları açıkça gönderir; null = temizle semantiği
        var response = await SendAsync(HttpMethod.Put, $"/api/tasks/{task.Id}", token, new
        {
            title = "Renamed task",
            description = (string?)"New description",
            status = "Todo",
            priority = "High",
            assigneeId = (int?)null,
            dueDate = (DateTime?)null,
            tagIds = (List<int>?)null,
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await (await SendAsync(HttpMethod.Get, $"/api/tasks/{task.Id}", token))
            .Content.ReadFromJsonAsync<TaskDetailDto>(Json);
        Assert.Equal("Renamed task", updated!.Title);
        Assert.Equal("High", updated.Priority.ToString());
        Assert.Null(updated.AssigneeId);
        Assert.Null(updated.DueDate);
    }

    [Fact]
    public async Task Move_UpdatesStatusAndReordersColumn()
    {
        var (token, projectId) = await SetupProjectAsync();
        var t1 = await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "Todo" });
        var t2 = await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "Todo" });

        // t1 -> InProgress (sona ekle)
        var moved = await SendAsync(HttpMethod.Patch, $"/api/tasks/{t1.Id}/move", token,
            new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        var movedDetail = await moved.Content.ReadFromJsonAsync<TaskDetailDto>(Json);
        Assert.Equal("InProgress", movedDetail!.Status.ToString());

        // t3 -> InProgress (t1'in ardına eklenir)
        var t3 = await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "InProgress" });
        Assert.Equal(1, t3.OrderIndex);

        // t2'yi InProgress kolonunun başına (orderIndex 0) taşı
        await SendAsync(HttpMethod.Patch, $"/api/tasks/{t2.Id}/move", token,
            new { status = "InProgress", orderIndex = 0 });

        var column = await GetTasksAsync(token, $"projectId={projectId}&status=InProgress&pageSize=50");
        Assert.Equal(new[] { t2.Id, t1.Id, t3.Id }, column.Items.Select(t => t.Id).ToArray());
    }

    [Fact]
    public async Task Delete_RemovesTaskAndCascadesDependenciesCommentsSubtasks()
    {
        var (token, projectId) = await SetupProjectAsync();
        var taskA = await CreateTaskAsync(token, projectId);
        var taskB = await CreateTaskAsync(token, projectId);

        await SendAsync(HttpMethod.Post, $"/api/tasks/{taskA.Id}/subtasks", token, new { title = "Doomed sub" });
        await SendAsync(HttpMethod.Post, $"/api/tasks/{taskA.Id}/comments", token, new { content = "Doomed comment" });
        await SendAsync(HttpMethod.Post, $"/api/tasks/{taskB.Id}/dependencies", token,
            new { dependsOnTaskId = taskA.Id });

        var delete = await SendAsync(HttpMethod.Delete, $"/api/tasks/{taskA.Id}", token);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var getA = await SendAsync(HttpMethod.Get, $"/api/tasks/{taskA.Id}", token);
        Assert.Equal(HttpStatusCode.NotFound, getA.StatusCode);

        // taskB hâlâ duruyor ama bağımlılık satırı temizlenmiş olmalı
        var detailB = await (await SendAsync(HttpMethod.Get, $"/api/tasks/{taskB.Id}", token))
            .Content.ReadFromJsonAsync<TaskDetailDto>(Json);
        Assert.Empty(detailB!.DependsOn);
    }

    [Fact]
    public async Task Create_AsViewer_Returns403()
    {
        var (adminToken, _) = await RegisterAsync("tasks-viewer-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(adminToken);
        var projectId = await CreateProjectAsync(adminToken, wsId);
        var (viewerToken, _) = await RegisterAsync("tasks-viewer@taskforge.dev");
        await AddMemberAsync(adminToken, wsId, "tasks-viewer@taskforge.dev", "Viewer");

        var response = await SendAsync(HttpMethod.Post, "/api/tasks", viewerToken,
            new { projectId, title = "Viewer task" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithTags_AssociatesTagsInDetail()
    {
        var (token, projectId) = await SetupProjectAsync();
        var wsResponse = await SendAsync(HttpMethod.Get, "/api/workspaces", token);
        var workspaces = await wsResponse.Content.ReadFromJsonAsync<List<WorkspaceDto>>(Json);

        var tagResponse = await SendAsync(HttpMethod.Post, "/api/tags", token,
            new { workspaceId = workspaces![0].Id, name = "Bug", color = "#f5222d" });
        Assert.Equal(HttpStatusCode.Created, tagResponse.StatusCode);
        var tag = await tagResponse.Content.ReadFromJsonAsync<TagDto>(Json);

        var task = await CreateTaskAsync(token, projectId, new Dictionary<string, object?>
        {
            ["tagIds"] = new List<int> { tag!.Id },
        });

        Assert.Single(task.Tags);
        Assert.Equal("Bug", task.Tags[0].Name);
    }

    [Fact]
    public async Task Create_WithUnknownTagId_Returns400()
    {
        var (token, projectId) = await SetupProjectAsync();

        var response = await SendAsync(HttpMethod.Post, "/api/tasks", token,
            new { projectId, title = "Bad tag", tagIds = new List<int> { 999_999 } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_SearchIsCaseInsensitive_ForNonAsciiLetters()
    {
        var (token, projectId) = await SetupProjectAsync();
        await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["title"] = "Ödeme planı" });
        await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["title"] = "İstanbul ofisi" });
        await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["title"] = "Çalışma takvimi" });

        var odeme = await GetTasksAsync(token, $"projectId={projectId}&search={Uri.EscapeDataString("ödeme")}");
        Assert.Single(odeme.Items);

        var istanbul = await GetTasksAsync(token, $"projectId={projectId}&search={Uri.EscapeDataString("istanbul")}");
        Assert.Single(istanbul.Items);

        var calisma = await GetTasksAsync(token, $"projectId={projectId}&search={Uri.EscapeDataString("ÇALIŞMA")}");
        Assert.Single(calisma.Items);
    }

    [Fact]
    public async Task Move_ToAnotherColumn_KeepsTheRequestedPosition()
    {
        var (token, projectId) = await SetupProjectAsync();
        var t1 = await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "Todo" });
        var t2 = await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "Todo" });
        var t3 = await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "InProgress" });
        var t4 = await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "InProgress" });

        // t1 (Todo'nun başı) -> InProgress'in sonu
        await SendAsync(HttpMethod.Patch, $"/api/tasks/{t1.Id}/move", token,
            new { status = "InProgress", orderIndex = 2 });

        var inProgress = await GetTasksAsync(token, $"projectId={projectId}&status=InProgress&pageSize=50");
        Assert.Equal(new[] { t3.Id, t4.Id, t1.Id }, inProgress.Items.Select(t => t.Id).ToArray());
        Assert.Equal(new[] { 0, 1, 2 }, inProgress.Items.Select(t => t.OrderIndex).ToArray());

        var todo = await GetTasksAsync(token, $"projectId={projectId}&status=Todo&pageSize=50");
        Assert.Equal(new[] { t2.Id }, todo.Items.Select(t => t.Id).ToArray());
        Assert.Equal(0, todo.Items[0].OrderIndex);
    }

    [Fact]
    public async Task Delete_RenumbersTheRestOfTheColumn()
    {
        var (token, projectId) = await SetupProjectAsync();
        var a = await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "Todo" });
        var b = await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "Todo" });
        var c = await CreateTaskAsync(token, projectId, new Dictionary<string, object?> { ["status"] = "Todo" });

        var delete = await SendAsync(HttpMethod.Delete, $"/api/tasks/{b.Id}", token);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var todo = await GetTasksAsync(token, $"projectId={projectId}&status=Todo&pageSize=50");
        Assert.Equal(new[] { a.Id, c.Id }, todo.Items.Select(t => t.Id).ToArray());
        Assert.Equal(new[] { 0, 1 }, todo.Items.Select(t => t.OrderIndex).ToArray());
    }
}
