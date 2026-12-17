using Microsoft.EntityFrameworkCore;
using TaskForge.Api.Data;
using TaskForge.Api.Models;

namespace TaskForge.Api.Services;

/// <summary>
/// Workspace bazlı yetkilendirme. Tüm workspace kaynaklarına erişim önce buradan geçer;
/// üye olmayan kullanıcılara varlığı sızdırmamak için 404 döner (veri izolasyonu).
/// </summary>
public interface IWorkspaceAccessService
{
    Task<WorkspaceRole?> GetRoleAsync(int userId, int workspaceId);
    Task<WorkspaceRole> EnsureMemberAsync(int userId, int workspaceId);
    Task EnsureCanWriteAsync(int userId, int workspaceId);
    Task EnsureAdminAsync(int userId, int workspaceId);
}

public class WorkspaceAccessService : IWorkspaceAccessService
{
    private readonly AppDbContext _db;

    public WorkspaceAccessService(AppDbContext db) => _db = db;

    public async Task<WorkspaceRole?> GetRoleAsync(int userId, int workspaceId) =>
        await _db.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId && m.UserId == userId)
            .Select(m => (WorkspaceRole?)m.Role)
            .FirstOrDefaultAsync();

    public async Task<WorkspaceRole> EnsureMemberAsync(int userId, int workspaceId)
    {
        var role = await GetRoleAsync(userId, workspaceId);
        if (role is null)
            throw new NotFoundException("Workspace not found or you are not a member of it.");
        return role.Value;
    }

    /// <summary>Admin ve Member yazabilir; Viewer salt okunur.</summary>
    public async Task EnsureCanWriteAsync(int userId, int workspaceId)
    {
        var role = await EnsureMemberAsync(userId, workspaceId);
        if (role == WorkspaceRole.Viewer)
            throw new ForbiddenAccessException("Viewers have read-only access to this workspace.");
    }

    public async Task EnsureAdminAsync(int userId, int workspaceId)
    {
        var role = await EnsureMemberAsync(userId, workspaceId);
        if (role != WorkspaceRole.Admin)
            throw new ForbiddenAccessException("This action requires the Admin role in this workspace.");
    }
}