using System.Net;
using System.Net.Http.Json;
using TaskForge.Api.Dtos;

namespace TaskForge.Api.Tests;

public class ProjectTests : ApiTestBase
{
    [Fact]
    public async Task Create_AsMember_Succeeds_WithZeroTaskCounts()
    {
        var (token, _) = await RegisterAsync("proj-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);

        var response = await SendAsync(HttpMethod.Post, "/api/projects", token,
            new { workspaceId = wsId, name = "Proj A", description = "Desc", color = "#ff0000" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var project = await response.Content.ReadFromJsonAsync<ProjectDto>(Json);
        Assert.NotNull(project);
        Assert.Equal("Proj A", project!.Name);
        Assert.Equal("#ff0000", project.Color);
        Assert.Equal(0, project.TotalTasks);
        Assert.Equal(wsId, project.WorkspaceId);
    }

    [Fact]
    public async Task Create_AsViewer_Returns403()
    {
        var (adminToken, _) = await RegisterAsync("proj2-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(adminToken);
        var (viewerToken, _) = await RegisterAsync("proj-viewer@taskforge.dev");
        await AddMemberAsync(adminToken, wsId, "proj-viewer@taskforge.dev", "Viewer");

        var response = await SendAsync(HttpMethod.Post, "/api/projects", viewerToken,
            new { workspaceId = wsId, name = "Nope" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_InWorkspaceWithoutMembership_Returns404_Isolation()
    {
        var (ownerToken, _) = await RegisterAsync("proj3-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(ownerToken);

        var (outsiderToken, _) = await RegisterAsync("proj3-outsider@taskforge.dev");
        var response = await SendAsync(HttpMethod.Post, "/api/projects", outsiderToken,
            new { workspaceId = wsId, name = "Intruder" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task List_ReturnsOnlyProjectsOfRequestedWorkspace()
    {
        var (token, _) = await RegisterAsync("proj4-owner@taskforge.dev");
        var ws1 = await CreateWorkspaceAsync(token, "WS1");
        var ws2 = await CreateWorkspaceAsync(token, "WS2");

        await CreateProjectAsync(token, ws1, "P1");
        await CreateProjectAsync(token, ws2, "P2");

        var response = await SendAsync(HttpMethod.Get, $"/api/projects?workspaceId={ws1}", token);
        var projects = await response.Content.ReadFromJsonAsync<List<ProjectDto>>(Json);

        Assert.Single(projects!);
        Assert.Equal("P1", projects![0].Name);
    }

    [Fact]
    public async Task Get_NonMemberProject_Returns404()
    {
        var (ownerToken, _) = await RegisterAsync("proj5-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(ownerToken);
        var projectId = await CreateProjectAsync(ownerToken, wsId);

        var (outsiderToken, _) = await RegisterAsync("proj5-outsider@taskforge.dev");
        var response = await SendAsync(HttpMethod.Get, $"/api/projects/{projectId}", outsiderToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_AsMember_Succeeds()
    {
        var (token, _) = await RegisterAsync("proj6-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);
        var projectId = await CreateProjectAsync(token, wsId, "Before");

        var response = await SendAsync(HttpMethod.Put, $"/api/projects/{projectId}", token,
            new { name = "After", status = "Paused" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var project = await response.Content.ReadFromJsonAsync<ProjectDto>(Json);
        Assert.Equal("After", project!.Name);
        Assert.Equal("Paused", project.Status.ToString());
    }

    [Fact]
    public async Task Delete_AsMember_Returns403()
    {
        var (adminToken, _) = await RegisterAsync("proj7-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(adminToken);
        var projectId = await CreateProjectAsync(adminToken, wsId);

        var (memberToken, _) = await RegisterAsync("proj7-member@taskforge.dev");
        await AddMemberAsync(adminToken, wsId, "proj7-member@taskforge.dev", "Member");

        var response = await SendAsync(HttpMethod.Delete, $"/api/projects/{projectId}", memberToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Delete_AsAdmin_Succeeds_AndTasksAreGone()
    {
        var (token, _) = await RegisterAsync("proj8-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);
        var projectId = await CreateProjectAsync(token, wsId);
        await CreateTaskAsync(token, projectId);

        var response = await SendAsync(HttpMethod.Delete, $"/api/projects/{projectId}", token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var get = await SendAsync(HttpMethod.Get, $"/api/projects/{projectId}", token);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task Delete_WithTaskDependencies_Succeeds()
    {
        var (token, _) = await RegisterAsync("proj9-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);
        var projectId = await CreateProjectAsync(token, wsId);
        var first = await CreateTaskAsync(token, projectId);
        var second = await CreateTaskAsync(token, projectId);

        // Sonra oluşturulan görev, önce oluşturulana bağımlı (RESTRICT FK'yi tetikleyen sıra)
        var dep = await SendAsync(HttpMethod.Post, $"/api/tasks/{second.Id}/dependencies", token,
            new { dependsOnTaskId = first.Id });
        Assert.Equal(HttpStatusCode.Created, dep.StatusCode);

        var response = await SendAsync(HttpMethod.Delete, $"/api/projects/{projectId}", token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var get = await SendAsync(HttpMethod.Get, $"/api/projects/{projectId}", token);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }
}
