using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TaskForge.Api.Dtos;

namespace TaskForge.Api.Tests;

public class DependencyTests : ApiTestBase
{
    private async Task<(string Token, int WorkspaceId, int ProjectId, List<int> TaskIds)> SetupAsync()
    {
        var (token, _) = await RegisterAsync("dep-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);
        var projectId = await CreateProjectAsync(token, wsId);

        var ids = new List<int>();
        for (var i = 0; i < 3; i++)
            ids.Add((await CreateTaskAsync(token, projectId)).Id);

        return (token, wsId, projectId, ids);
    }

    private static async Task<string> GetProblemDetailAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty("detail", out var detail) ? detail.GetString() ?? "" : json;
    }

    [Fact]
    public async Task Add_ValidDependency_Returns201_AndAppearsInDetail()
    {
        var (token, _, _, ids) = await SetupAsync();

        var response = await SendAsync(HttpMethod.Post, $"/api/tasks/{ids[1]}/dependencies", token,
            new { dependsOnTaskId = ids[0] });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var detail = await (await SendAsync(HttpMethod.Get, $"/api/tasks/{ids[1]}", token))
            .Content.ReadFromJsonAsync<TaskDetailDto>(Json);
        Assert.Single(detail!.DependsOn);
        Assert.Equal(ids[0], detail.DependsOn[0].DependsOnTaskId);
    }

    [Fact]
    public async Task SelfDependency_Returns400()
    {
        var (token, _, _, ids) = await SetupAsync();

        var response = await SendAsync(HttpMethod.Post, $"/api/tasks/{ids[0]}/dependencies", token,
            new { dependsOnTaskId = ids[0] });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CrossProjectDependency_Returns400()
    {
        var (token, wsId, _, ids) = await SetupAsync();
        var otherProjectId = await CreateProjectAsync(token, wsId, "Other Project");
        var otherTaskId = (await CreateTaskAsync(token, otherProjectId)).Id;

        var response = await SendAsync(HttpMethod.Post, $"/api/tasks/{ids[0]}/dependencies", token,
            new { dependsOnTaskId = otherTaskId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DuplicateDependency_Returns409()
    {
        var (token, _, _, ids) = await SetupAsync();

        await SendAsync(HttpMethod.Post, $"/api/tasks/{ids[1]}/dependencies", token,
            new { dependsOnTaskId = ids[0] });
        var second = await SendAsync(HttpMethod.Post, $"/api/tasks/{ids[1]}/dependencies", token,
            new { dependsOnTaskId = ids[0] });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task DirectCircularDependency_Returns409()
    {
        var (token, _, _, ids) = await SetupAsync();

        // t2 -> t1 eklenir
        var first = await SendAsync(HttpMethod.Post, $"/api/tasks/{ids[1]}/dependencies", token,
            new { dependsOnTaskId = ids[0] });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        // t1 -> t2 denemesi döngü oluşturur
        var second = await SendAsync(HttpMethod.Post, $"/api/tasks/{ids[0]}/dependencies", token,
            new { dependsOnTaskId = ids[1] });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var detail = await GetProblemDetailAsync(second);
        Assert.Contains("circular", detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TransitiveCircularDependency_Returns409()
    {
        var (token, _, _, ids) = await SetupAsync();

        // zincir: t3 -> t2 -> t1 (üçü de geçerli)
        Assert.Equal(HttpStatusCode.Created,
            (await SendAsync(HttpMethod.Post, $"/api/tasks/{ids[2]}/dependencies", token,
                new { dependsOnTaskId = ids[1] })).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await SendAsync(HttpMethod.Post, $"/api/tasks/{ids[1]}/dependencies", token,
                new { dependsOnTaskId = ids[0] })).StatusCode);

        // t1 -> t3 denemesi dolaylı döngü yaratır (t1 <- t2 <- t3)
        var closing = await SendAsync(HttpMethod.Post, $"/api/tasks/{ids[0]}/dependencies", token,
            new { dependsOnTaskId = ids[2] });

        Assert.Equal(HttpStatusCode.Conflict, closing.StatusCode);
    }

    [Fact]
    public async Task DeleteDependency_Succeeds()
    {
        var (token, _, _, ids) = await SetupAsync();

        var add = await SendAsync(HttpMethod.Post, $"/api/tasks/{ids[1]}/dependencies", token,
            new { dependsOnTaskId = ids[0] });
        var created = await add.Content.ReadFromJsonAsync<DependencyDto>(Json);

        var remove = await SendAsync(HttpMethod.Delete, $"/api/dependencies/{created!.Id}", token);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);

        var detail = await (await SendAsync(HttpMethod.Get, $"/api/tasks/{ids[1]}", token))
            .Content.ReadFromJsonAsync<TaskDetailDto>(Json);
        Assert.Empty(detail!.DependsOn);
    }
}