using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskForge.Api.Auth;
using TaskForge.Api.Data;
using TaskForge.Api.Dtos;
using TaskForge.Api.Models;
using TaskForge.Api.Services;

namespace TaskForge.Api.Controllers;

[ApiController]
[Route("api/workspaces")]
[Authorize]
public class WorkspacesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWorkspaceAccessService _access;
    private readonly IActivityLogService _activity;

    public WorkspacesController(AppDbContext db, IWorkspaceAccessService access, IActivityLogService activity)
    {
        _db = db;
        _access = access;
        _activity = activity;
    }

    /// <summary>Kullanıcının üye olduğu workspace'ler.</summary>
    [HttpGet]
    public async Task<ActionResult<List<WorkspaceDto>>> List()
    {
        var userId = CurrentUser.GetId(User);

        var items = await _db.WorkspaceMembers.AsNoTracking()
            .Where(m => m.UserId == userId)
            .Join(_db.Workspaces, m => m.WorkspaceId, w => w.Id, (m, w) => new { Role = m.Role, Workspace = w })
            .Join(_db.Users, x => x.Workspace.OwnerId, u => u.Id, (x, owner) => new { x.Role, x.Workspace, OwnerName = owner.DisplayName })
            .OrderBy(x => x.Workspace.Name)
            .Select(x => new WorkspaceDto(
                x.Workspace.Id, x.Workspace.Name, x.Workspace.Description, x.Workspace.OwnerId, x.OwnerName,
                x.Workspace.CreatedAt, x.Role,
                _db.WorkspaceMembers.Count(mm => mm.WorkspaceId == x.Workspace.Id)))
            .ToListAsync();

        return Ok(items);
    }

    /// <summary>Yeni workspace oluşturur; oluşturan kullanıcı Admin olur.</summary>
    [HttpPost]
    public async Task<ActionResult<WorkspaceDto>> Create(CreateWorkspaceRequest request)
    {
        var userId = CurrentUser.GetId(User);

        var workspace = new Workspace
        {
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            OwnerId = userId,
            CreatedAt = DateTime.UtcNow,
        };
        _db.Workspaces.Add(workspace);
        await _db.SaveChangesAsync();

        _db.WorkspaceMembers.Add(new WorkspaceMember
        {
            WorkspaceId = workspace.Id,
            UserId = userId,
            Role = WorkspaceRole.Admin,
            JoinedAt = DateTime.UtcNow,
        });
        _activity.Log(workspace.Id, ActivityAction.WorkspaceCreated, userId, details: new { name = workspace.Name });
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created,
            await GetWorkspaceDtoAsync(workspace.Id, WorkspaceRole.Admin));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<WorkspaceDto>> GetById(int id)
    {
        var userId = CurrentUser.GetId(User);
        var role = await _access.EnsureMemberAsync(userId, id);
        return Ok(await GetWorkspaceDtoAsync(id, role));
    }

    /// <summary>Workspace adını/açıklamasını günceller (yalnızca Admin).</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<WorkspaceDto>> Update(int id, UpdateWorkspaceRequest request)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureAdminAsync(userId, id);

        var workspace = await _db.Workspaces.FirstOrDefaultAsync(w => w.Id == id);
        if (workspace is null) throw new NotFoundException("Workspace not found.");

        workspace.Name = request.Name.Trim();
        workspace.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();

        _activity.Log(id, ActivityAction.WorkspaceUpdated, userId, details: new { name = workspace.Name });
        await _db.SaveChangesAsync();

        return Ok(await GetWorkspaceDtoAsync(id, WorkspaceRole.Admin));
    }

    /// <summary>Workspace'i siler (yalnızca sahibi). Tüm proje/görev verileri cascade silinir.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureAdminAsync(userId, id);

        var workspace = await _db.Workspaces.FirstOrDefaultAsync(w => w.Id == id);
        if (workspace is null) throw new NotFoundException("Workspace not found.");
        if (workspace.OwnerId != userId)
            throw new ForbiddenAccessException("Only the workspace owner can delete this workspace.");

        // Bkz. ProjectsController.Delete: RESTRICT bağımlılık FK'si cascade silmeyi bozmasın.
        await using var tx = await _db.Database.BeginTransactionAsync();
        await _db.TaskDependencies
            .Where(d => _db.Tasks.Any(t => t.Project.WorkspaceId == id && (t.Id == d.TaskId || t.Id == d.DependsOnTaskId)))
            .ExecuteDeleteAsync();

        _db.Workspaces.Remove(workspace);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    // ---------- Üyeler ----------

    [HttpGet("{id:int}/members")]
    public async Task<ActionResult<List<WorkspaceMemberDto>>> GetMembers(int id)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureMemberAsync(userId, id);

        var members = await _db.WorkspaceMembers.AsNoTracking()
            .Where(m => m.WorkspaceId == id)
            .OrderBy(m => m.Role)
            .ThenBy(m => m.JoinedAt)
            .Join(_db.Users, m => m.UserId, u => u.Id, (m, u) => new WorkspaceMemberDto(
                u.Id, u.Email, u.DisplayName, m.Role, m.JoinedAt))
            .ToListAsync();

        return Ok(members);
    }

    /// <summary>Kayıtlı bir kullanıcıyı email ile workspace'e ekler (yalnızca Admin).</summary>
    [HttpPost("{id:int}/members")]
    public async Task<ActionResult<WorkspaceMemberDto>> AddMember(int id, AddMemberRequest request)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureAdminAsync(userId, id);

        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email);
        if (user is null)
            throw new BadRequestException("No registered user found with this email.");

        if (await _db.WorkspaceMembers.AnyAsync(m => m.WorkspaceId == id && m.UserId == user.Id))
            throw new ConflictException("User is already a member of this workspace.");

        var member = new WorkspaceMember
        {
            WorkspaceId = id,
            UserId = user.Id,
            Role = request.Role,
            JoinedAt = DateTime.UtcNow,
        };
        _db.WorkspaceMembers.Add(member);
        _activity.Log(id, ActivityAction.MemberAdded, userId, details: new { email, role = request.Role.ToString() });
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created,
            new WorkspaceMemberDto(user.Id, user.Email, user.DisplayName, member.Role, member.JoinedAt));
    }

    /// <summary>Üye rolünü değiştirir (yalnızca Admin; owner'ın rolü değiştirilemez).</summary>
    [HttpPut("{id:int}/members/{memberUserId:int}")]
    public async Task<ActionResult<WorkspaceMemberDto>> UpdateMemberRole(int id, int memberUserId, UpdateMemberRequest request)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureAdminAsync(userId, id);

        var workspace = await _db.Workspaces.FirstOrDefaultAsync(w => w.Id == id);
        if (workspace is null) throw new NotFoundException("Workspace not found.");
        if (workspace.OwnerId == memberUserId)
            throw new BadRequestException("The workspace owner's role cannot be changed.");

        var member = await _db.WorkspaceMembers
            .FirstOrDefaultAsync(m => m.WorkspaceId == id && m.UserId == memberUserId);
        if (member is null) throw new NotFoundException("Member not found.");

        member.Role = request.Role;
        _activity.Log(id, ActivityAction.MemberRoleChanged, userId, details: new { userId = memberUserId, role = request.Role.ToString() });
        await _db.SaveChangesAsync();

        var user = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == memberUserId);
        return Ok(new WorkspaceMemberDto(user.Id, user.Email, user.DisplayName, member.Role, member.JoinedAt));
    }

    /// <summary>Üyeyi workspace'ten çıkarır (yalnızca Admin; owner çıkarılamaz).</summary>
    [HttpDelete("{id:int}/members/{memberUserId:int}")]
    public async Task<IActionResult> RemoveMember(int id, int memberUserId)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureAdminAsync(userId, id);

        var workspace = await _db.Workspaces.FirstOrDefaultAsync(w => w.Id == id);
        if (workspace is null) throw new NotFoundException("Workspace not found.");
        if (workspace.OwnerId == memberUserId)
            throw new BadRequestException("The workspace owner cannot be removed from the workspace.");

        var member = await _db.WorkspaceMembers
            .FirstOrDefaultAsync(m => m.WorkspaceId == id && m.UserId == memberUserId);
        if (member is null) throw new NotFoundException("Member not found.");

        // Çıkarılan kişiye atanmış görevler atanmamış hale gelir; aksi halde bu görevler artık
        // geçerli olmayan bir atamayla kalır ve düzenlenemez.
        await using var tx = await _db.Database.BeginTransactionAsync();
        await _db.Tasks
            .Where(t => t.Project.WorkspaceId == id && t.AssigneeId == memberUserId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.AssigneeId, (int?)null));

        _db.WorkspaceMembers.Remove(member);
        _activity.Log(id, ActivityAction.MemberRemoved, userId, details: new { userId = memberUserId });
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    private async Task<WorkspaceDto> GetWorkspaceDtoAsync(int workspaceId, WorkspaceRole myRole) =>
        await _db.Workspaces.AsNoTracking()
            .Where(w => w.Id == workspaceId)
            .Select(w => new WorkspaceDto(
                w.Id, w.Name, w.Description, w.OwnerId, w.Owner.DisplayName, w.CreatedAt, myRole,
                _db.WorkspaceMembers.Count(m => m.WorkspaceId == w.Id)))
            .FirstAsync();
}