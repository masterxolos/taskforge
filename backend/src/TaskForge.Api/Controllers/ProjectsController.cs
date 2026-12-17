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
[Route("api/projects")]
[Authorize]
public class ProjectsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWorkspaceAccessService _access;
    private readonly IActivityLogService _activity;

    public ProjectsController(AppDbContext db, IWorkspaceAccessService access, IActivityLogService activity)
    {
        _db = db;
        _access = access;
        _activity = activity;
    }

    /// <summary>Workspace'in projeleri (görev sayılarıyla).</summary>
    [HttpGet]
    public async Task<ActionResult<List<ProjectDto>>> List([FromQuery] int workspaceId)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureMemberAsync(userId, workspaceId);

        var projects = await _db.Projects.AsNoTracking()
            .Where(p => p.WorkspaceId == workspaceId)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new ProjectDto(
                p.Id, p.WorkspaceId, p.Name, p.Description, p.Color, p.Status, p.CreatedAt, p.UpdatedAt,
                _db.Tasks.Count(t => t.ProjectId == p.Id),
                _db.Tasks.Count(t => t.ProjectId == p.Id && t.Status == WorkflowStatus.Done)))
            .ToListAsync();

        return Ok(projects);
    }

    /// <summary>Proje oluşturur (Admin/Member).</summary>
    [HttpPost]
    public async Task<ActionResult<ProjectDto>> Create(CreateProjectRequest request)
    {
        var userId = CurrentUser.GetId(User);
        await _access.EnsureCanWriteAsync(userId, request.WorkspaceId);

        var project = new Project
        {
            WorkspaceId = request.WorkspaceId,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Color = string.IsNullOrWhiteSpace(request.Color) ? "#1677ff" : request.Color,
            Status = ProjectStatus.Active,
            CreatedById = userId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        _db.Projects.Add(project);
        _activity.Log(request.WorkspaceId, ActivityAction.ProjectCreated, userId, projectId: project.Id, details: new { name = project.Name });
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created,
            new ProjectDto(project.Id, project.WorkspaceId, project.Name, project.Description, project.Color,
                project.Status, project.CreatedAt, project.UpdatedAt, 0, 0));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProjectDto>> GetById(int id)
    {
        var userId = CurrentUser.GetId(User);
        var dto = await GetProjectDtoAsync(id);
        if (dto is null) throw new NotFoundException("Project not found.");
        await _access.EnsureMemberAsync(userId, dto.WorkspaceId);
        return Ok(dto);
    }

    /// <summary>Proje günceller (Admin/Member).</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<ProjectDto>> Update(int id, UpdateProjectRequest request)
    {
        var userId = CurrentUser.GetId(User);
        var existing = await _db.Projects.FirstOrDefaultAsync(p => p.Id == id);
        if (existing is null) throw new NotFoundException("Project not found.");
        await _access.EnsureCanWriteAsync(userId, existing.WorkspaceId);

        if (!string.IsNullOrWhiteSpace(request.Name)) existing.Name = request.Name.Trim();
        if (request.Description is not null)
            existing.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (!string.IsNullOrWhiteSpace(request.Color)) existing.Color = request.Color;
        if (request.Status.HasValue) existing.Status = request.Status.Value;
        existing.UpdatedAt = DateTime.UtcNow;

        _activity.Log(existing.WorkspaceId, ActivityAction.ProjectUpdated, userId, projectId: id, details: new { name = existing.Name });
        await _db.SaveChangesAsync();

        return Ok(await GetProjectDtoAsync(id)!);
    }

    /// <summary>Proje siler (yalnızca Admin). Görevler cascade silinir.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = CurrentUser.GetId(User);
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == id);
        if (project is null) throw new NotFoundException("Project not found.");
        await _access.EnsureAdminAsync(userId, project.WorkspaceId);

        _activity.Log(project.WorkspaceId, ActivityAction.ProjectDeleted, userId, details: new { name = project.Name });
        _db.Projects.Remove(project);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private async Task<ProjectDto?> GetProjectDtoAsync(int projectId) =>
        await _db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId)
            .Select(p => new ProjectDto(
                p.Id, p.WorkspaceId, p.Name, p.Description, p.Color, p.Status, p.CreatedAt, p.UpdatedAt,
                _db.Tasks.Count(t => t.ProjectId == p.Id),
                _db.Tasks.Count(t => t.ProjectId == p.Id && t.Status == WorkflowStatus.Done)))
            .FirstOrDefaultAsync();
}