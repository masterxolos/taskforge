using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using TaskForge.Api.Dtos;

namespace TaskForge.Api.Tests;

/// <summary>
/// Ortak test altyapısı: her test metodu taze factory + izole DB ile çalışır (xUnit sınıf örneği başına).
/// </summary>
public abstract class ApiTestBase : IDisposable
{
    /// <summary>Sunucu enum'ları string serileştirir (JsonStringEnumConverter); istemci de aynı ayarı kullanmalı.</summary>
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    protected readonly ApiFactory Factory = new();
    protected readonly HttpClient Client;

    protected ApiTestBase() => Client = Factory.CreateClient();

    public void Dispose()
    {
        Client.Dispose();
        Factory.Dispose();
    }

    // ---------- Ham istek yardımcıları ----------

    protected async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url,
        string? token = null, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await Client.SendAsync(request);
    }

    // ---------- Auth yardımcıları ----------

    protected async Task<(string Token, int UserId)> RegisterAsync(
        string email, string password = "Passw0rd!", string displayName = "Test User")
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/register",
            body: new { email, password, displayName });
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Json);
        Assert.NotNull(auth);
        return (auth!.Token, auth.User.Id);
    }

    // ---------- Workspace / proje / görev yardımcıları ----------

    protected async Task<int> CreateWorkspaceAsync(string token, string name = "Test WS")
    {
        var response = await SendAsync(HttpMethod.Post, "/api/workspaces", token, new { name });
        response.EnsureSuccessStatusCode();

        var workspace = await response.Content.ReadFromJsonAsync<WorkspaceDto>(Json);
        Assert.NotNull(workspace);
        return workspace!.Id;
    }

    protected async Task AddMemberAsync(string adminToken, int workspaceId, string email, string role)
    {
        var response = await SendAsync(HttpMethod.Post, $"/api/workspaces/{workspaceId}/members",
            adminToken, new { email, role });
        response.EnsureSuccessStatusCode();
    }

    protected async Task<int> CreateProjectAsync(string token, int workspaceId, string name = "Test Project")
    {
        var response = await SendAsync(HttpMethod.Post, "/api/projects", token,
            new { workspaceId, name });
        response.EnsureSuccessStatusCode();

        var project = await response.Content.ReadFromJsonAsync<ProjectDto>(Json);
        Assert.NotNull(project);
        return project!.Id;
    }

    protected async Task<TaskDetailDto> CreateTaskAsync(string token, int projectId, object? overrides = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["projectId"] = projectId,
            ["title"] = $"Task {Guid.NewGuid():N}"[..20],
        };
        if (overrides is not null)
        {
            foreach (var pair in (Dictionary<string, object?>)overrides)
                body[pair.Key] = pair.Value;
        }

        var response = await SendAsync(HttpMethod.Post, "/api/tasks", token, body);
        response.EnsureSuccessStatusCode();

        var task = await response.Content.ReadFromJsonAsync<TaskDetailDto>(Json);
        Assert.NotNull(task);
        return task!;
    }

    protected async Task<PagedResult<TaskListDto>> GetTasksAsync(string token, string query)
    {
        var response = await SendAsync(HttpMethod.Get, $"/api/tasks?{query}", token);
        response.EnsureSuccessStatusCode();

        var page = await response.Content.ReadFromJsonAsync<PagedResult<TaskListDto>>(Json);
        Assert.NotNull(page);
        return page!;
    }
}