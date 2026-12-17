using System.Text;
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
        // Proje Id'si ancak kaydedildikten sonra oluşur; log ondan sonra yazılmalı (önceden ProjectId=0 kaydediliyordu).
        await using var tx = await _db.Database.BeginTransactionAsync();
        _db.Projects.Add(project);
        await _db.SaveChangesAsync();
        _activity.Log(request.WorkspaceId, ActivityAction.ProjectCreated, userId, projectId: project.Id, details: new { name = project.Name });
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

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

        // TaskDependency.DependsOnTask FK'si RESTRICT: cascade silme sırasında bir görev, kendisine bağımlı
        // başka bir görevden önce silinirse SQLite hata verir. Bu yüzden önce projenin bağımlılıkları silinir.
        await using var tx = await _db.Database.BeginTransactionAsync();
        await _db.TaskDependencies
            .Where(d => _db.Tasks.Any(t => t.ProjectId == id && (t.Id == d.TaskId || t.Id == d.DependsOnTaskId)))
            .ExecuteDeleteAsync();

        _activity.Log(project.WorkspaceId, ActivityAction.ProjectDeleted, userId, details: new { name = project.Name });
        _db.Projects.Remove(project);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    /// <summary>
    /// Proje görevlerini dışa aktarır: format=csv (düz tablo, Jira/Trello uyumlu kolonlar)
    /// veya format=json (alt görevler, etiketler, bağımlılıklar ve yorumlarla tam yapı).
    /// </summary>
    [HttpGet("{id:int}/export")]
    public async Task<IActionResult> Export(int id, [FromQuery] string format = "csv")
    {
        var userId = CurrentUser.GetId(User);
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        if (project is null) throw new NotFoundException("Project not found.");
        await _access.EnsureMemberAsync(userId, project.WorkspaceId);

        var tasks = await _db.Tasks.AsNoTracking()
            .Where(t => t.ProjectId == id)
            .OrderBy(t => t.OrderIndex).ThenBy(t => t.Id)
            .Select(t => new
            {
                t.Id, t.Title, t.Description, t.Status, t.Priority, t.DueDate, t.CreatedAt, t.UpdatedAt,
                AssigneeName = t.Assignee != null ? t.Assignee.DisplayName : null,
                Tags = t.Tags.Select(tt => tt.Tag.Name).ToList(),
                Subtasks = t.Subtasks.OrderBy(s => s.Id)
                    .Select(s => new { s.Title, s.IsCompleted }).ToList(),
                Dependencies = t.Dependencies.Select(d => new { d.DependsOnTaskId, DependsOnTitle = d.DependsOnTask.Title }).ToList(),
                Comments = t.Comments.OrderByDescending(c => c.CreatedAt)
                    .Select(c => new { AuthorName = c.Author.DisplayName, c.Content, c.CreatedAt }).ToList(),
            })
            .ToListAsync();

        var safeName = string.Join('_', project.Name.Split(Path.GetInvalidFileNameChars()));
        if (string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
        {
            var json = System.Text.Json.JsonSerializer.Serialize(new
            {
                project = new { project.Id, project.Name, project.Description, project.Color },
                exportedAt = DateTime.UtcNow,
                tasks,
            }, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)
            {
                WriteIndented = true,
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
            });

            return File(Encoding.UTF8.GetBytes(json), "application/json", $"{safeName}-{id}-export.json");
        }

        // CSV: bir satır = bir görev; alt görevler/bağımlılıklar/yorumlar hücre içinde birleştirilir.
        var sb = new StringBuilder();
        sb.AppendLine(CsvParser.FormatRow(["Id", "Title", "Description", "Status", "Priority", "Assignee",
            "Labels", "Due Date", "Created At", "Updated At", "Subtasks", "Dependencies", "Comments"]));

        foreach (var t in tasks)
        {
            var subtasks = string.Join(" | ", t.Subtasks.Select(s => $"{s.Title} [{(s.IsCompleted ? "x" : " ")}]"));
            var deps = string.Join(" | ", t.Dependencies.Select(d => $"#{d.DependsOnTaskId} {d.DependsOnTitle}"));
            var comments = string.Join(" | ", t.Comments.Select(c => $"{c.AuthorName}: {c.Content}"));

            sb.AppendLine(CsvParser.FormatRow([
                t.Id.ToString(), t.Title, t.Description, t.Status.ToString(), t.Priority.ToString(),
                t.AssigneeName, string.Join(", ", t.Tags),
                t.DueDate?.ToString("yyyy-MM-dd"),
                t.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"), t.UpdatedAt.ToString("yyyy-MM-dd HH:mm:ss"),
                subtasks, deps, comments,
            ]));
        }

        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"{safeName}-{id}-export.csv");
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