using System.Net;
using System.Net.Http.Json;
using TaskForge.Api.Dtos;

namespace TaskForge.Api.Tests;

public class DashboardActivityTests : ApiTestBase
{
    [Fact]
    public async Task Stats_ReflectTaskCountsByStatusAndPriority()
    {
        var (token, wsId) = await SetupWorkspaceAsync();
        var projectId = await CreateProjectAsync(token, wsId);

        await CreateTaskAsync(token, projectId, new Dictionary<string, object?>
        {
            ["status"] = "Done", ["priority"] = "High",
        });
        await CreateTaskAsync(token, projectId, new Dictionary<string, object?>
        {
            ["status"] = "Todo", ["priority"] = "Urgent",
        });
        await CreateTaskAsync(token, projectId, new Dictionary<string, object?>
        {
            ["status"] = "InProgress", ["priority"] = "Low",
        });

        var stats = await GetStatsAsync(token, wsId);

        Assert.Equal(3, stats.TotalTasks);
        Assert.Equal(1, stats.DoneTasks);
        Assert.Equal(1, stats.TasksByStatus["Done"]);
        Assert.Equal(1, stats.TasksByStatus["Todo"]);
        Assert.Equal(1, stats.TasksByStatus["InProgress"]);
        Assert.Equal(0, stats.TasksByStatus["Backlog"]);
        Assert.Equal(1, stats.TasksByPriority["High"]);
        Assert.Equal(1, stats.TasksByPriority["Urgent"]);
    }

    [Fact]
    public async Task Stats_CountOverdueAndDueSoonTasks()
    {
        var (token, wsId) = await SetupWorkspaceAsync();
        var projectId = await CreateProjectAsync(token, wsId);
        var now = DateTime.UtcNow;

        // Gecikmiş: geçmiş tarih, Done değil
        await CreateTaskAsync(token, projectId, new Dictionary<string, object?>
        {
            ["status"] = "InProgress",
            ["dueDate"] = now.AddDays(-2).ToString("O"),
        });
        // Yaklaşan: 3 gün sonra
        await CreateTaskAsync(token, projectId, new Dictionary<string, object?>
        {
            ["status"] = "Todo",
            ["dueDate"] = now.AddDays(3).ToString("O"),
        });
        // Gecikmiş ama Done -> sayılmamalı
        await CreateTaskAsync(token, projectId, new Dictionary<string, object?>
        {
            ["status"] = "Done",
            ["dueDate"] = now.AddDays(-5).ToString("O"),
        });

        var stats = await GetStatsAsync(token, wsId);

        Assert.Equal(1, stats.OverdueCount);
        Assert.Equal(1, stats.DueSoonCount);
    }

    [Fact]
    public async Task Stats_TaskDueToday_IsDueSoon_NotOverdue()
    {
        var (token, wsId) = await SetupWorkspaceAsync();
        var projectId = await CreateProjectAsync(token, wsId);

        // Son tarih takvim günü olarak saklanır: bugünün gece yarısı (UTC)
        await CreateTaskAsync(token, projectId, new Dictionary<string, object?>
        {
            ["status"] = "Todo",
            ["dueDate"] = DateTime.UtcNow.Date.ToString("yyyy-MM-dd") + "T00:00:00Z",
        });

        var stats = await GetStatsAsync(token, wsId);

        Assert.Equal(0, stats.OverdueCount);
        Assert.Equal(1, stats.DueSoonCount);
    }

    [Fact]
    public async Task Stats_ForNonMemberWorkspace_Returns404()
    {
        var (ownerToken, wsId) = await SetupWorkspaceAsync();
        var (outsiderToken, _) = await RegisterAsync("dash-outsider@taskforge.dev");

        var response = await SendAsync(HttpMethod.Get, $"/api/dashboard/stats?workspaceId={wsId}", outsiderToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Activity_LogsTaskCreated_WithTaskTitle()
    {
        var (token, wsId) = await SetupWorkspaceAsync();
        var projectId = await CreateProjectAsync(token, wsId);
        var task = await CreateTaskAsync(token, projectId, new Dictionary<string, object?>
        {
            ["title"] = "Ship the feature",
        });

        var response = await SendAsync(HttpMethod.Get, $"/api/workspaces/{wsId}/activity?page=1&pageSize=50", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var page = await response.Content.ReadFromJsonAsync<PagedResult<ActivityLogDto>>(Json);
        Assert.NotNull(page);
        Assert.Contains(page!.Items, a =>
            a.Action.ToString() == "TaskCreated" && a.TaskTitle == "Ship the feature");
    }

    [Fact]
    public async Task Activity_PaginationEnvelope_IsCorrect()
    {
        var (token, wsId) = await SetupWorkspaceAsync();
        var projectId = await CreateProjectAsync(token, wsId);
        for (var i = 0; i < 3; i++)
            await CreateTaskAsync(token, projectId);

        var response = await SendAsync(HttpMethod.Get, $"/api/workspaces/{wsId}/activity?page=1&pageSize=2", token);
        var page = await response.Content.ReadFromJsonAsync<PagedResult<ActivityLogDto>>(Json);

        Assert.NotNull(page);
        Assert.Equal(2, page!.Items.Count);
        // WorkspaceCreated + ProjectCreated + 3 x TaskCreated = 5 kayıt
        Assert.Equal(5, page.TotalCount);
        Assert.Equal(3, page.TotalPages);
        Assert.Equal(2, page.PageSize);
    }

    [Fact]
    public async Task Activity_ForNonMemberWorkspace_Returns404()
    {
        var (ownerToken, wsId) = await SetupWorkspaceAsync();
        var (outsiderToken, _) = await RegisterAsync("act-outsider@taskforge.dev");

        var response = await SendAsync(HttpMethod.Get, $"/api/workspaces/{wsId}/activity", outsiderToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Yardımcılar ----------

    private async Task<(string Token, int WorkspaceId)> SetupWorkspaceAsync()
    {
        var (token, _) = await RegisterAsync("dash-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);
        return (token, wsId);
    }

    private async Task<DashboardStatsDto> GetStatsAsync(string token, int workspaceId)
    {
        var response = await SendAsync(HttpMethod.Get, $"/api/dashboard/stats?workspaceId={workspaceId}", token);
        response.EnsureSuccessStatusCode();
        var stats = await response.Content.ReadFromJsonAsync<DashboardStatsDto>(Json);
        Assert.NotNull(stats);
        return stats!;
    }

    [Fact]
    public async Task ProjectCreated_Activity_HasTheProjectId()
    {
        var (token, wsId) = await SetupWorkspaceAsync();
        var projectId = await CreateProjectAsync(token, wsId);

        var response = await SendAsync(HttpMethod.Get, $"/api/workspaces/{wsId}/activity?page=1&pageSize=50", token);
        var page = await response.Content.ReadFromJsonAsync<PagedResult<ActivityLogDto>>(Json);
        var created = Assert.Single(page!.Items, a => a.Action.ToString() == "ProjectCreated");
        Assert.Equal(projectId, created.ProjectId);
    }
}
