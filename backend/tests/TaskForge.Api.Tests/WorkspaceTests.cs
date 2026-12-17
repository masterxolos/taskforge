using System.Net;
using System.Net.Http.Json;
using TaskForge.Api.Dtos;

namespace TaskForge.Api.Tests;

public class WorkspaceTests : ApiTestBase
{
    [Fact]
    public async Task Create_MakesOwnerAnAdminMember()
    {
        var (token, userId) = await RegisterAsync("owner@taskforge.dev");

        var response = await SendAsync(HttpMethod.Post, "/api/workspaces", token,
            new { name = "Acme", description = "Main workspace" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var ws = await response.Content.ReadFromJsonAsync<WorkspaceDto>(Json);
        Assert.NotNull(ws);
        Assert.Equal("Admin", ws!.MyRole.ToString());
        Assert.Equal(1, ws.MemberCount);
        Assert.Equal(userId, ws.OwnerId);

        var members = await SendAsync(HttpMethod.Get, $"/api/workspaces/{ws.Id}/members", token);
        var memberList = await members.Content.ReadFromJsonAsync<List<WorkspaceMemberDto>>(Json);
        Assert.Single(memberList!);
        Assert.Equal("Admin", memberList![0].Role.ToString());
    }

    [Fact]
    public async Task List_OnlyReturnsWorkspacesUserIsMemberOf()
    {
        var (ownerToken, _) = await RegisterAsync("ws-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(ownerToken, "Owner WS");

        var (otherToken, _) = await RegisterAsync("ws-outsider@taskforge.dev");
        var otherList = await SendAsync(HttpMethod.Get, "/api/workspaces", otherToken);
        var outsiderWorkspaces = await otherList.Content.ReadFromJsonAsync<List<WorkspaceDto>>(Json);
        Assert.NotNull(outsiderWorkspaces);
        Assert.Empty(outsiderWorkspaces!);

        var ownerList = await SendAsync(HttpMethod.Get, "/api/workspaces", ownerToken);
        var workspaces = await ownerList.Content.ReadFromJsonAsync<List<WorkspaceDto>>(Json);
        Assert.Single(workspaces!);
        Assert.Equal(wsId, workspaces![0].Id);
    }

    [Fact]
    public async Task Get_NonMemberWorkspace_Returns404_Isolation()
    {
        var (ownerToken, _) = await RegisterAsync("iso-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(ownerToken);

        var (outsiderToken, _) = await RegisterAsync("iso-outsider@taskforge.dev");
        var response = await SendAsync(HttpMethod.Get, $"/api/workspaces/{wsId}", outsiderToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_AsAdmin_Succeeds()
    {
        var (token, _) = await RegisterAsync("upd-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token, "Old Name");

        var response = await SendAsync(HttpMethod.Put, $"/api/workspaces/{wsId}", token,
            new { name = "New Name", description = "Updated" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var ws = await response.Content.ReadFromJsonAsync<WorkspaceDto>(Json);
        Assert.Equal("New Name", ws!.Name);
    }

    [Fact]
    public async Task Update_AsViewer_Returns403()
    {
        var (adminToken, _) = await RegisterAsync("upd2-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(adminToken);
        var (viewerToken, _) = await RegisterAsync("viewer1@taskforge.dev");
        await AddMemberAsync(adminToken, wsId, "viewer1@taskforge.dev", "Viewer");

        var response = await SendAsync(HttpMethod.Put, $"/api/workspaces/{wsId}", viewerToken,
            new { name = "Hacked" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Delete_ByOwner_Succeeds_ThenWorkspaceIsGone()
    {
        var (token, _) = await RegisterAsync("del-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);

        var delete = await SendAsync(HttpMethod.Delete, $"/api/workspaces/{wsId}", token);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var get = await SendAsync(HttpMethod.Get, $"/api/workspaces/{wsId}", token);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task Delete_ByNonOwnerAdmin_Returns403()
    {
        var (ownerToken, _) = await RegisterAsync("del2-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(ownerToken);

        // İkinci kullanıcıya Admin rolü ver ama sahibi o olmasın
        var (adminToken, _) = await RegisterAsync("del2-admin@taskforge.dev");
        await AddMemberAsync(ownerToken, wsId, "del2-admin@taskforge.dev", "Admin");

        var response = await SendAsync(HttpMethod.Delete, $"/api/workspaces/{wsId}", adminToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AddMember_ByRegisteredEmail_Succeeds()
    {
        var (adminToken, _) = await RegisterAsync("mem-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(adminToken);
        await RegisterAsync("member1@taskforge.dev", displayName: "Member One");

        var response = await SendAsync(HttpMethod.Post, $"/api/workspaces/{wsId}/members", adminToken,
            new { email = "member1@taskforge.dev", role = "Member" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var members = await SendAsync(HttpMethod.Get, $"/api/workspaces/{wsId}/members", adminToken);
        var list = await members.Content.ReadFromJsonAsync<List<WorkspaceMemberDto>>(Json);
        Assert.Equal(2, list!.Count);
        Assert.Contains(list, m => m.Email == "member1@taskforge.dev" && m.Role.ToString() == "Member");
    }

    [Fact]
    public async Task AddMember_UnknownEmail_Returns400()
    {
        var (adminToken, _) = await RegisterAsync("mem2-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(adminToken);

        var response = await SendAsync(HttpMethod.Post, $"/api/workspaces/{wsId}/members", adminToken,
            new { email = "ghost@taskforge.dev", role = "Member" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AddMember_Duplicate_Returns409()
    {
        var (adminToken, _) = await RegisterAsync("mem3-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(adminToken);
        await RegisterAsync("dup-member@taskforge.dev");

        await SendAsync(HttpMethod.Post, $"/api/workspaces/{wsId}/members", adminToken,
            new { email = "dup-member@taskforge.dev", role = "Member" });
        var second = await SendAsync(HttpMethod.Post, $"/api/workspaces/{wsId}/members", adminToken,
            new { email = "dup-member@taskforge.dev", role = "Viewer" });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task AddMember_AsNonAdmin_Returns403()
    {
        var (adminToken, _) = await RegisterAsync("mem4-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(adminToken);
        var (memberToken, _) = await RegisterAsync("plain-member@taskforge.dev");
        await AddMemberAsync(adminToken, wsId, "plain-member@taskforge.dev", "Member");

        var response = await SendAsync(HttpMethod.Post, $"/api/workspaces/{wsId}/members", memberToken,
            new { email = "someone@taskforge.dev", role = "Admin" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ChangeMemberRole_AsAdmin_Succeeds_OwnerRoleIsProtected()
    {
        var (adminToken, adminId) = await RegisterAsync("role-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(adminToken);
        var (_, targetId) = await RegisterAsync("role-target@taskforge.dev");
        await AddMemberAsync(adminToken, wsId, "role-target@taskforge.dev", "Viewer");

        // Viewer -> Member
        var change = await SendAsync(HttpMethod.Put, $"/api/workspaces/{wsId}/members/{targetId}", adminToken,
            new { role = "Member" });
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);

        // Owner'ın rolü değiştirilemez
        var ownerChange = await SendAsync(HttpMethod.Put, $"/api/workspaces/{wsId}/members/{adminId}", adminToken,
            new { role = "Viewer" });
        Assert.Equal(HttpStatusCode.BadRequest, ownerChange.StatusCode);
    }

    [Fact]
    public async Task RemoveMember_Succeeds_OwnerCannotBeRemoved()
    {
        var (adminToken, adminId) = await RegisterAsync("rm-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(adminToken);
        var (_, targetId) = await RegisterAsync("rm-target@taskforge.dev");
        await AddMemberAsync(adminToken, wsId, "rm-target@taskforge.dev", "Member");

        var remove = await SendAsync(HttpMethod.Delete, $"/api/workspaces/{wsId}/members/{targetId}", adminToken);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);

        var members = await SendAsync(HttpMethod.Get, $"/api/workspaces/{wsId}/members", adminToken);
        var list = await members.Content.ReadFromJsonAsync<List<WorkspaceMemberDto>>(Json);
        Assert.DoesNotContain(list!, m => m.UserId == targetId);

        // Owner çıkarılamaz
        var removeOwner = await SendAsync(HttpMethod.Delete, $"/api/workspaces/{wsId}/members/{adminId}", adminToken);
        Assert.Equal(HttpStatusCode.BadRequest, removeOwner.StatusCode);
    }

    [Fact]
    public async Task Delete_WithTaskDependencies_Succeeds()
    {
        var (token, _) = await RegisterAsync("ws-dep-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);
        var projectId = await CreateProjectAsync(token, wsId);
        var first = await CreateTaskAsync(token, projectId);
        var second = await CreateTaskAsync(token, projectId);

        var dep = await SendAsync(HttpMethod.Post, $"/api/tasks/{second.Id}/dependencies", token,
            new { dependsOnTaskId = first.Id });
        Assert.Equal(HttpStatusCode.Created, dep.StatusCode);

        var delete = await SendAsync(HttpMethod.Delete, $"/api/workspaces/{wsId}", token);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var get = await SendAsync(HttpMethod.Get, $"/api/workspaces/{wsId}", token);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task RemoveMember_UnassignsTheirTasks_AndTasksStayEditable()
    {
        var (adminToken, _) = await RegisterAsync("rm2-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(adminToken);
        var (_, targetId) = await RegisterAsync("rm2-target@taskforge.dev");
        await AddMemberAsync(adminToken, wsId, "rm2-target@taskforge.dev", "Member");
        var projectId = await CreateProjectAsync(adminToken, wsId);
        var task = await CreateTaskAsync(adminToken, projectId, new Dictionary<string, object?> { ["assigneeId"] = targetId });
        Assert.Equal(targetId, task.AssigneeId);

        var remove = await SendAsync(HttpMethod.Delete, $"/api/workspaces/{wsId}/members/{targetId}", adminToken);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);

        var detail = await (await SendAsync(HttpMethod.Get, $"/api/tasks/{task.Id}", adminToken))
            .Content.ReadFromJsonAsync<TaskDetailDto>(Json);
        Assert.Null(detail!.AssigneeId);

        var update = await SendAsync(HttpMethod.Put, $"/api/tasks/{task.Id}", adminToken,
            new { title = "Renamed after member left", assigneeId = (int?)null });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
    }

    [Fact]
    public async Task AddMember_And_ChangeRole_WithUndefinedRoleNumber_Returns400()
    {
        var (adminToken, _) = await RegisterAsync("role-undef-admin@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(adminToken);
        var (_, targetId) = await RegisterAsync("role-undef-target@taskforge.dev");

        var add = await SendAsync(HttpMethod.Post, $"/api/workspaces/{wsId}/members", adminToken,
            new { email = "role-undef-target@taskforge.dev", role = 99 });
        Assert.Equal(HttpStatusCode.BadRequest, add.StatusCode);

        await AddMemberAsync(adminToken, wsId, "role-undef-target@taskforge.dev", "Member");
        var change = await SendAsync(HttpMethod.Put, $"/api/workspaces/{wsId}/members/{targetId}", adminToken,
            new { role = 99 });
        Assert.Equal(HttpStatusCode.BadRequest, change.StatusCode);
    }
}
