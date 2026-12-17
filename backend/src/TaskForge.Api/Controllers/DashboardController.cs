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
[Route("api/dashboard")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWorkspaceAccessService _access;

    public DashboardController(AppDbContext db, IWorkspaceAccessService access)
    {
        _db = db;
        _access = access;
    }

    /// <summary>Workspace genelindeki görev istatistikleri ve son aktiviteler.</summary>
    [HttpGet("stats")]
    public async Task<ActionResult<DashboardStatsDto>> GetStats([FromQuery] int workspaceId)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureMemberAsync(userId, workspaceId);

        var now = DateTime.UtcNow;
        var projectIds = await _db.Projects.Where(p => p.WorkspaceId == workspaceId)
            .Select(p => p.Id).ToListAsync();
        var tasksQ = _db.Tasks.AsNoTracking().Where(t => projectIds.Contains(t.ProjectId));

        var totalTasks = await tasksQ.CountAsync();
        var doneTasks = await tasksQ.CountAsync(t => t.Status == WorkflowStatus.Done);
        // Son tarih bir takvim günüdür (YYYY-MM-DDT00:00:00Z): son günü bugün olan görev gecikmiş sayılmaz.
        var today = now.Date;
        var overdueCount = await tasksQ.CountAsync(t => t.DueDate != null && t.DueDate < today && t.Status != WorkflowStatus.Done);
        var dueSoonCount = await tasksQ.CountAsync(t =>
            t.DueDate != null && t.DueDate >= today && t.DueDate < today.AddDays(8) && t.Status != WorkflowStatus.Done);
        var completedLast7Days = await tasksQ.CountAsync(t => t.Status == WorkflowStatus.Done && t.UpdatedAt >= now.AddDays(-7));
        var myOpenTaskCount = await tasksQ.CountAsync(t => t.AssigneeId == userId && t.Status != WorkflowStatus.Done);

        var statusGroups = await tasksQ.GroupBy(t => t.Status)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
        var byStatus = Enum.GetValues<WorkflowStatus>().ToDictionary(
            s => s.ToString(), s => statusGroups.FirstOrDefault(x => x.Key == s)?.Count ?? 0);

        var priorityGroups = await tasksQ.GroupBy(t => t.Priority)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
        var byPriority = Enum.GetValues<TaskPriority>().ToDictionary(
            p => p.ToString(), p => priorityGroups.FirstOrDefault(x => x.Key == p)?.Count ?? 0);

        var projects = await _db.Projects.AsNoTracking()
            .Where(p => p.WorkspaceId == workspaceId)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new ProjectProgressDto(
                p.Id, p.Name, p.Color,
                _db.Tasks.Count(t => t.ProjectId == p.Id),
                _db.Tasks.Count(t => t.ProjectId == p.Id && t.Status == WorkflowStatus.Done),
                0))
            .ToListAsync();

        var projectsWithProgress = projects
            .Select(p => p with
            {
                ProgressPercent = p.TotalTasks == 0 ? 0 : Math.Round(100.0 * p.DoneTasks / p.TotalTasks, 1),
            })
            .ToList();

        // Son aktiviteler (en yeni 8 kayıt)
        var rows = await _db.ActivityLogs.AsNoTracking()
            .Where(a => a.WorkspaceId == workspaceId)
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Take(8)
            .Select(a => new { a.Id, a.Action, a.Details, a.UserId, a.ProjectId, a.TaskItemId, a.CreatedAt })
            .ToListAsync();

        var userIds = rows.Select(r => r.UserId).Distinct().ToList();
        var nameMap = await _db.Users.Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName);
        var taskIds = rows.Where(r => r.TaskItemId.HasValue).Select(r => r.TaskItemId!.Value).Distinct().ToList();
        var titleMap = taskIds.Count > 0
            ? await _db.Tasks.Where(t => taskIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Title)
            : new Dictionary<int, string>();

        var recentActivity = rows.Select(r => new ActivityLogDto(
                r.Id, r.Action, r.Details, r.UserId,
                nameMap.GetValueOrDefault(r.UserId, "Unknown"),
                r.ProjectId, r.TaskItemId,
                r.TaskItemId.HasValue ? titleMap.GetValueOrDefault(r.TaskItemId.Value) : null,
                r.CreatedAt))
            .ToList();

        return Ok(new DashboardStatsDto(
            totalTasks, doneTasks, overdueCount, dueSoonCount, completedLast7Days, myOpenTaskCount,
            byStatus, byPriority, projectsWithProgress, recentActivity));
    }
}