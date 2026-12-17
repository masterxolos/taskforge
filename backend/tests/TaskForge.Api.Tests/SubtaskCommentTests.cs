using System.Net;
using System.Net.Http.Json;
using TaskForge.Api.Dtos;

namespace TaskForge.Api.Tests;

public class SubtaskCommentTests : ApiTestBase
{
    private async Task<(string Token, int ProjectId, TaskDetailDto Task)> SetupAsync()
    {
        var (token, _) = await RegisterAsync("sc-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);
        var projectId = await CreateProjectAsync(token, wsId);
        var task = await CreateTaskAsync(token, projectId);
        return (token, projectId, task);
    }

    [Fact]
    public async Task CreateSubtask_Returns201_AndShowsInDetail()
    {
        var (token, _, task) = await SetupAsync();

        var response = await SendAsync(HttpMethod.Post, $"/api/tasks/{task.Id}/subtasks", token,
            new { title = "Write tests" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var detail = await (await SendAsync(HttpMethod.Get, $"/api/tasks/{task.Id}", token))
            .Content.ReadFromJsonAsync<TaskDetailDto>(Json);
        Assert.Single(detail!.Subtasks);
        Assert.Equal("Write tests", detail.Subtasks[0].Title);
        Assert.False(detail.Subtasks[0].IsCompleted);
    }

    [Fact]
    public async Task UpdateSubtask_TogglesCompletion()
    {
        var (token, _, task) = await SetupAsync();
        var created = await (await SendAsync(HttpMethod.Post, $"/api/tasks/{task.Id}/subtasks", token,
            new { title = "Step one" })).Content.ReadFromJsonAsync<SubtaskDto>(Json);

        var response = await SendAsync(HttpMethod.Put, $"/api/subtasks/{created!.Id}", token,
            new { title = "Step one (done)", isCompleted = true });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var detail = await (await SendAsync(HttpMethod.Get, $"/api/tasks/{task.Id}", token))
            .Content.ReadFromJsonAsync<TaskDetailDto>(Json);
        Assert.True(detail!.Subtasks[0].IsCompleted);
        Assert.Equal("Step one (done)", detail.Subtasks[0].Title);
    }

    [Fact]
    public async Task DeleteSubtask_Returns204_AndRemovesFromDetail()
    {
        var (token, _, task) = await SetupAsync();
        var created = await (await SendAsync(HttpMethod.Post, $"/api/tasks/{task.Id}/subtasks", token,
            new { title = "Temporary" })).Content.ReadFromJsonAsync<SubtaskDto>(Json);

        var response = await SendAsync(HttpMethod.Delete, $"/api/subtasks/{created!.Id}", token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var detail = await (await SendAsync(HttpMethod.Get, $"/api/tasks/{task.Id}", token))
            .Content.ReadFromJsonAsync<TaskDetailDto>(Json);
        Assert.Empty(detail!.Subtasks);
    }

    [Fact]
    public async Task AddComment_Returns201_WithAuthorInfo()
    {
        var (token, _, task) = await SetupAsync();

        var response = await SendAsync(HttpMethod.Post, $"/api/tasks/{task.Id}/comments", token,
            new { content = "First thought" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var comment = await response.Content.ReadFromJsonAsync<CommentDto>(Json);
        Assert.NotNull(comment);
        Assert.Equal("First thought", comment!.Content);
        Assert.NotEqual(0, comment.AuthorId);
        Assert.False(string.IsNullOrWhiteSpace(comment.AuthorDisplayName));
    }

    [Fact]
    public async Task ListComments_ReturnsAllInOrder()
    {
        var (token, _, task) = await SetupAsync();
        await SendAsync(HttpMethod.Post, $"/api/tasks/{task.Id}/comments", token, new { content = "One" });
        await SendAsync(HttpMethod.Post, $"/api/tasks/{task.Id}/comments", token, new { content = "Two" });

        var response = await SendAsync(HttpMethod.Get, $"/api/tasks/{task.Id}/comments", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var comments = await response.Content.ReadFromJsonAsync<List<CommentDto>>(Json);
        Assert.Equal(2, comments!.Count);
        Assert.Equal("One", comments[0].Content);
        Assert.Equal("Two", comments[1].Content);
    }

    [Fact]
    public async Task DeleteOwnComment_Succeeds()
    {
        var (token, _, task) = await SetupAsync();
        var comment = await (await SendAsync(HttpMethod.Post, $"/api/tasks/{task.Id}/comments", token,
            new { content = "Mine" })).Content.ReadFromJsonAsync<CommentDto>(Json);

        var response = await SendAsync(HttpMethod.Delete, $"/api/comments/{comment!.Id}", token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task DeleteOtherUsersComment_AsMember_Returns403()
    {
        var (ownerToken, _, task) = await SetupAsync();
        var comment = await (await SendAsync(HttpMethod.Post, $"/api/tasks/{task.Id}/comments", ownerToken,
            new { content = "Owner's comment" })).Content.ReadFromJsonAsync<CommentDto>(Json);

        // İkinci üye ekle ve onunla giriş yap
        var wsResponse = await SendAsync(HttpMethod.Get, "/api/workspaces", ownerToken);
        var workspaces = await wsResponse.Content.ReadFromJsonAsync<List<WorkspaceDto>>(Json);
        var (aliceToken, _) = await RegisterAsync("sc-alice@taskforge.dev");
        await AddMemberAsync(ownerToken, workspaces![0].Id, "sc-alice@taskforge.dev", "Member");

        var response = await SendAsync(HttpMethod.Delete, $"/api/comments/{comment!.Id}", aliceToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Viewer_CannotAddComment_Returns403()
    {
        var (adminToken, _, task) = await SetupAsync();
        var wsResponse = await SendAsync(HttpMethod.Get, "/api/workspaces", adminToken);
        var workspaces = await wsResponse.Content.ReadFromJsonAsync<List<WorkspaceDto>>(Json);
        var (viewerToken, _) = await RegisterAsync("sc-viewer@taskforge.dev");
        await AddMemberAsync(adminToken, workspaces![0].Id, "sc-viewer@taskforge.dev", "Viewer");

        var response = await SendAsync(HttpMethod.Post, $"/api/tasks/{task.Id}/comments", viewerToken,
            new { content = "Viewer comment" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}