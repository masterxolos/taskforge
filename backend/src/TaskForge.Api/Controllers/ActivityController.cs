using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskForge.Api.Auth;
using TaskForge.Api.Data;
using TaskForge.Api.Dtos;
using TaskForge.Api.Services;

namespace TaskForge.Api.Controllers;

[ApiController]
[Route("api/workspaces")]
[Authorize]
public class ActivityController : ControllerBase
{
    private const int MaxPageSize = 100;

    private readonly AppDbContext _db;
    private readonly IWorkspaceAccessService _access;

    public ActivityController(AppDbContext db, IWorkspaceAccessService access)
    {
        _db = db;
        _access = access;
    }

    /// <summary>Workspace aktivite geçmişi (audit log), yeniden eskiye, sayfalı.</summary>
    [HttpGet("{id:int}/activity")]
    public async Task<ActionResult<PagedResult<ActivityLogDto>>> GetActivity(
        int id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureMemberAsync(userId, id);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = _db.ActivityLogs.AsNoTracking().Where(a => a.WorkspaceId == id);
        var totalCount = await query.CountAsync();

        var rows = await query
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new { a.Id, a.Action, a.Details, a.UserId, a.ProjectId, a.TaskItemId, a.CreatedAt })
            .ToListAsync();

        var userIds = rows.Select(r => r.UserId).Distinct().ToList();
        var nameMap = await _db.Users.Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName);

        var taskIds = rows.Where(r => r.TaskItemId.HasValue).Select(r => r.TaskItemId!.Value).Distinct().ToList();
        var titleMap = taskIds.Count > 0
            ? await _db.Tasks.Where(t => taskIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Title)
            : new Dictionary<int, string>();

        var items = rows.Select(r => new ActivityLogDto(
                r.Id, r.Action, r.Details, r.UserId,
                nameMap.GetValueOrDefault(r.UserId, "Unknown"),
                r.ProjectId, r.TaskItemId,
                r.TaskItemId.HasValue ? titleMap.GetValueOrDefault(r.TaskItemId.Value) : null,
                r.CreatedAt))
            .ToList();

        return Ok(new PagedResult<ActivityLogDto>(items, totalCount, page, pageSize));
    }
}