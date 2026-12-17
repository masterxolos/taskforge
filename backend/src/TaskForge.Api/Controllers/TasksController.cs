using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskForge.Api.Auth;
using TaskForge.Api.Data;
using TaskForge.Api.Dtos;
using TaskForge.Api.Models;
using TaskForge.Api.Services;

namespace TaskForge.Api.Controllers;

/// <summary>Görev listeleme sıralama alanları.</summary>
public enum TaskSortField { OrderIndex = 0, CreatedAt = 1, DueDate = 2, Priority = 3, Title = 4 }

/// <summary>Sıralama yönü.</summary>
public enum SortDirection { Asc = 0, Desc = 1 }

[ApiController]
[Route("api")]
[Authorize]
public class TasksController : ControllerBase
{
    private const int MaxPageSize = 100;

    private readonly AppDbContext _db;
    private readonly IWorkspaceAccessService _access;
    private readonly IActivityLogService _activity;
    private readonly ITaskOperationsService _ops;

    public TasksController(AppDbContext db, IWorkspaceAccessService access,
        IActivityLogService activity, ITaskOperationsService ops)
    {
        _db = db;
        _access = access;
        _activity = activity;
        _ops = ops;
    }

    // ---------- Görev listeleme / CRUD ----------

    /// <summary>Proje görevleri: filtre, arama, sıralama ve sayfalama destekler.</summary>
    [HttpGet("tasks")]
    public async Task<ActionResult<PagedResult<TaskListDto>>> ListTasks(
        [FromQuery] int projectId,
        [FromQuery] WorkflowStatus[]? status,
        [FromQuery] TaskPriority[]? priority,
        [FromQuery] int? assigneeId,
        [FromQuery] int[]? tagIds,
        [FromQuery] string? search,
        [FromQuery] TaskSortField sortBy = TaskSortField.OrderIndex,
        [FromQuery] SortDirection sortDir = SortDirection.Asc,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var userId = CurrentUser.GetId(User);

        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId);
        if (project is null) throw new NotFoundException("Project not found.");
        await _access.EnsureMemberAsync(userId, project.WorkspaceId);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = _db.Tasks.AsNoTracking().Where(t => t.ProjectId == projectId);

        if (status is { Length: > 0 }) query = query.Where(t => status.Contains(t.Status));
        if (priority is { Length: > 0 }) query = query.Where(t => priority.Contains(t.Priority));
        if (assigneeId.HasValue) query = query.Where(t => t.AssigneeId == assigneeId.Value);
        if (tagIds is { Length: > 0 }) query = query.Where(t => t.Tags.Any(tt => tagIds.Contains(tt.TagId)));
        if (!string.IsNullOrWhiteSpace(search))
        {
            // SQLite'ta Contains büyük/küçük harfe duyarlı olabilir; iki tarafı da küçültüyoruz.
            var term = TextFold.Fold(search.Trim())!;
            query = query.Where(t => t.Title.ToLower().Contains(term)
                || (t.Description != null && t.Description.ToLower().Contains(term)));
        }

        var desc = sortDir == SortDirection.Desc;
        IOrderedQueryable<TaskItem> ordered = sortBy switch
        {
            TaskSortField.CreatedAt => desc ? query.OrderByDescending(t => t.CreatedAt) : query.OrderBy(t => t.CreatedAt),
            TaskSortField.DueDate => desc
                ? query.OrderByDescending(t => t.DueDate ?? DateTime.MinValue)
                : query.OrderBy(t => t.DueDate ?? DateTime.MaxValue),
            TaskSortField.Priority => desc ? query.OrderByDescending(t => t.Priority) : query.OrderBy(t => t.Priority),
            TaskSortField.Title => desc ? query.OrderByDescending(t => t.Title) : query.OrderBy(t => t.Title),
            _ => desc ? query.OrderByDescending(t => t.OrderIndex) : query.OrderBy(t => t.OrderIndex),
        };
        ordered = ordered.ThenBy(t => t.Id);

        var totalCount = await ordered.CountAsync();

        // EF Core koleksiyon projeksiyonunu çeviremediği için iki aşamalı okuma:
        // 1) görev özetleri, 2) etiketler + alt görev sayıları, sonra bellekte birleştirme.
        var rows = await ordered.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(t => new
            {
                t.Id, t.ProjectId, t.Title, t.Description, t.Status, t.Priority, t.OrderIndex,
                t.AssigneeId,
                AssigneeName = t.Assignee != null ? t.Assignee.DisplayName : null,
                t.DueDate, t.CreatedAt, t.UpdatedAt,
            })
            .ToListAsync();

        var taskIds = rows.Select(r => r.Id).ToList();

        var tagRows = await _db.TaskTags.AsNoTracking()
            .Where(tt => taskIds.Contains(tt.TaskItemId))
            .Select(tt => new { tt.TaskItemId, TagId = tt.Tag.Id, TagName = tt.Tag.Name, TagColor = tt.Tag.Color })
            .ToListAsync();

        var subtaskStats = await _db.Subtasks.AsNoTracking()
            .Where(s => taskIds.Contains(s.TaskItemId))
            .GroupBy(s => s.TaskItemId)
            .Select(g => new { TaskItemId = g.Key, Total = g.Count(), Completed = g.Count(s => s.IsCompleted) })
            .ToListAsync();

        var items = rows.Select(r => new TaskListDto(
                r.Id, r.ProjectId, r.Title, r.Description, r.Status, r.Priority, r.OrderIndex,
                r.AssigneeId, r.AssigneeName, r.DueDate, r.CreatedAt, r.UpdatedAt,
                tagRows.Where(tr => tr.TaskItemId == r.Id)
                    .Select(tr => new TagDto(tr.TagId, tr.TagName, tr.TagColor))
                    .ToList(),
                subtaskStats.FirstOrDefault(s => s.TaskItemId == r.Id)?.Total ?? 0,
                subtaskStats.FirstOrDefault(s => s.TaskItemId == r.Id)?.Completed ?? 0))
            .ToList();

        return Ok(new PagedResult<TaskListDto>(items, totalCount, page, pageSize));
    }

    /// <summary>Görev oluşturur (Admin/Member). OrderIndex kolon sonuna eklenir.</summary>
    [HttpPost("tasks")]
    public async Task<ActionResult<TaskDetailDto>> CreateTask(CreateTaskRequest request)
    {
        var userId = CurrentUser.GetId(User);

        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == request.ProjectId);
        if (project is null) throw new NotFoundException("Project not found.");
        await _access.EnsureCanWriteAsync(userId, project.WorkspaceId);

        await ValidateAssigneeAsync(request.AssigneeId, project.WorkspaceId);
        await ValidateTagsAsync(request.TagIds, project.WorkspaceId);

        var orderIndex = await _db.Tasks.CountAsync(t => t.ProjectId == project.Id && t.Status == request.Status);

        var task = new TaskItem
        {
            ProjectId = project.Id,
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Status = request.Status,
            Priority = request.Priority,
            OrderIndex = orderIndex,
            AssigneeId = request.AssigneeId,
            DueDate = request.DueDate,
            CreatedById = userId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        _db.Tasks.Add(task);
        await _db.SaveChangesAsync();

        if (request.TagIds is { Count: > 0 })
        {
            foreach (var tagId in request.TagIds.Distinct())
                _db.TaskTags.Add(new TaskTag { TaskItemId = task.Id, TagId = tagId });
        }

        _activity.Log(project.WorkspaceId, ActivityAction.TaskCreated, userId, project.Id, task.Id,
            new { title = task.Title });
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, await LoadTaskDetailAsync(task.Id));
    }

    [HttpGet("tasks/{id:int}")]
    public async Task<ActionResult<TaskDetailDto>> GetTask(int id)
    {
        var userId = CurrentUser.GetId(User);
        var location = await _db.Tasks.AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => new { t.ProjectId })
            .FirstOrDefaultAsync();
        if (location is null) throw new NotFoundException("Task not found.");

        var project = await _db.Projects.AsNoTracking().FirstAsync(p => p.Id == location.ProjectId);
        await _access.EnsureMemberAsync(userId, project.WorkspaceId);

        return Ok(await LoadTaskDetailAsync(id));
    }

    /// <summary>
    /// Görev günceller. Alan semantiği: Title/Status/Priority null ise korunur;
    /// Description/AssigneeId/DueDate null ise TEMİZLENİR (frontend her zaman tüm alanları gönderir).
    /// TagIds null ise değişmez, boş liste ise tüm etiketler kaldırılır.
    /// </summary>
    [HttpPut("tasks/{id:int}")]
    public async Task<ActionResult<TaskDetailDto>> UpdateTask(int id, UpdateTaskRequest request)
    {
        var userId = CurrentUser.GetId(User);

        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id);
        if (task is null) throw new NotFoundException("Task not found.");
        var project = await _db.Projects.FirstAsync(p => p.Id == task.ProjectId);
        await _access.EnsureCanWriteAsync(userId, project.WorkspaceId);

        if (request.Title is not null)
        {
            var title = request.Title.Trim();
            if (title.Length == 0) throw new BadRequestException("Title cannot be empty.");
            task.Title = title;
        }

        task.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();

        // Yalnızca atanan kişi değiştiyse doğrula: istemci her güncellemede mevcut değeri de gönderir.
        if (request.AssigneeId != task.AssigneeId)
            await ValidateAssigneeAsync(request.AssigneeId, project.WorkspaceId);
        task.AssigneeId = request.AssigneeId;
        task.DueDate = request.DueDate;

        if (request.Priority.HasValue) task.Priority = request.Priority.Value;

        if (request.Status.HasValue && request.Status.Value != task.Status)
            await _ops.MoveAsync(task, request.Status.Value, null); // yeni kolonun sonuna ekle + yeniden numarala

        if (request.TagIds is not null)
        {
            await ValidateTagsAsync(request.TagIds, project.WorkspaceId);
            var existing = await _db.TaskTags.Where(tt => tt.TaskItemId == id).ToListAsync();
            _db.TaskTags.RemoveRange(existing);
            foreach (var tagId in request.TagIds.Distinct())
                _db.TaskTags.Add(new TaskTag { TaskItemId = id, TagId = tagId });
        }

        task.UpdatedAt = DateTime.UtcNow;
        _activity.Log(project.WorkspaceId, ActivityAction.TaskUpdated, userId, project.Id, id, new { title = task.Title });
        await _db.SaveChangesAsync();

        return Ok(await LoadTaskDetailAsync(id));
    }

    /// <summary>Görev siler; alt görevler, yorumlar ve bağımlılık satırları da temizlenir.</summary>
    [HttpDelete("tasks/{id:int}")]
    public async Task<IActionResult> DeleteTask(int id)
    {
        var userId = CurrentUser.GetId(User);

        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id);
        if (task is null) throw new NotFoundException("Task not found.");
        var project = await _db.Projects.FirstAsync(p => p.Id == task.ProjectId);
        await _access.EnsureCanWriteAsync(userId, project.WorkspaceId);

        // Başka görevler bu göreve bağımlıysa o satırlar açıkça silinir (FK Restrict).
        var referencing = await _db.TaskDependencies.Where(d => d.DependsOnTaskId == id).ToListAsync();
        if (referencing.Count > 0) _db.TaskDependencies.RemoveRange(referencing);

        // Kolonda boşluk kalmasın: kalan görevler 0'dan yeniden numaralanır.
        await _ops.RenumberColumnAsync(task.ProjectId, task.Status, task.Id);

        _activity.Log(project.WorkspaceId, ActivityAction.TaskDeleted, userId, project.Id, null, new { title = task.Title });
        _db.Tasks.Remove(task);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Kanban taşıma ----------

    /// <summary>Drag-drop: görevi yeni kolona/konumuna taşır.</summary>
    [HttpPatch("tasks/{id:int}/move")]
    public async Task<ActionResult<TaskDetailDto>> MoveTask(int id, MoveTaskRequest request)
    {
        var userId = CurrentUser.GetId(User);

        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id);
        if (task is null) throw new NotFoundException("Task not found.");
        var project = await _db.Projects.FirstAsync(p => p.Id == task.ProjectId);
        await _access.EnsureCanWriteAsync(userId, project.WorkspaceId);

        var oldStatus = task.Status;
        await _ops.MoveAsync(task, request.Status, request.OrderIndex);

        _activity.Log(project.WorkspaceId, ActivityAction.TaskMoved, userId, project.Id, id, new
        {
            title = task.Title,
            from = oldStatus.ToString(),
            to = request.Status.ToString(),
        });
        await _db.SaveChangesAsync();

        return Ok(await LoadTaskDetailAsync(id));
    }

    // ---------- Alt görevler ----------

    [HttpPost("tasks/{id:int}/subtasks")]
    public async Task<ActionResult<SubtaskDto>> CreateSubtask(int id, CreateSubtaskRequest request)
    {
        var userId = CurrentUser.GetId(User);
        var (task, project) = await LoadTaskWithProjectAsync(id);
        await _access.EnsureCanWriteAsync(userId, project.WorkspaceId);

        var subtask = new Subtask
        {
            TaskItemId = task.Id,
            Title = request.Title.Trim(),
            IsCompleted = false,
            CreatedAt = DateTime.UtcNow,
        };
        _db.Subtasks.Add(subtask);
        _activity.Log(project.WorkspaceId, ActivityAction.SubtaskAdded, userId, project.Id, task.Id, new { title = subtask.Title });
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, ToDto(subtask));
    }

    [HttpPut("subtasks/{subtaskId:int}")]
    public async Task<ActionResult<SubtaskDto>> UpdateSubtask(int subtaskId, UpdateSubtaskRequest request)
    {
        var userId = CurrentUser.GetId(User);
        var title = request.Title.Trim();
        if (title.Length == 0) throw new BadRequestException("Title cannot be empty.");

        var subtask = await _db.Subtasks.FirstOrDefaultAsync(s => s.Id == subtaskId);
        if (subtask is null) throw new NotFoundException("Subtask not found.");
        var task = await _db.Tasks.FirstAsync(t => t.Id == subtask.TaskItemId);
        var project = await _db.Projects.FirstAsync(p => p.Id == task.ProjectId);
        await _access.EnsureCanWriteAsync(userId, project.WorkspaceId);

        subtask.Title = title;
        subtask.IsCompleted = request.IsCompleted;
        _activity.Log(project.WorkspaceId, ActivityAction.SubtaskUpdated, userId, project.Id, task.Id, new { title });
        await _db.SaveChangesAsync();

        return Ok(ToDto(subtask));
    }

    [HttpDelete("subtasks/{subtaskId:int}")]
    public async Task<IActionResult> DeleteSubtask(int subtaskId)
    {
        var userId = CurrentUser.GetId(User);

        var subtask = await _db.Subtasks.FirstOrDefaultAsync(s => s.Id == subtaskId);
        if (subtask is null) throw new NotFoundException("Subtask not found.");
        var task = await _db.Tasks.FirstAsync(t => t.Id == subtask.TaskItemId);
        var project = await _db.Projects.FirstAsync(p => p.Id == task.ProjectId);
        await _access.EnsureCanWriteAsync(userId, project.WorkspaceId);

        _activity.Log(project.WorkspaceId, ActivityAction.SubtaskDeleted, userId, project.Id, task.Id, new { title = subtask.Title });
        _db.Subtasks.Remove(subtask);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Bağımlılıklar ----------

    /// <summary>Bağımlılık ekler. Circular bağımlılık 409, self/çapraz proje 400 döner.</summary>
    [HttpPost("tasks/{id:int}/dependencies")]
    public async Task<ActionResult<DependencyDto>> AddDependency(int id, AddDependencyRequest request)
    {
        var userId = CurrentUser.GetId(User);
        var (task, project) = await LoadTaskWithProjectAsync(id);
        await _access.EnsureCanWriteAsync(userId, project.WorkspaceId);

        var dependency = await _ops.AddDependencyAsync(task.Id, request.DependsOnTaskId);

        _activity.Log(project.WorkspaceId, ActivityAction.DependencyAdded, userId, project.Id, task.Id,
            new { taskId = task.Id, dependsOnTaskId = request.DependsOnTaskId });
        await _db.SaveChangesAsync();

        var dto = await _db.TaskDependencies.AsNoTracking()
            .Where(d => d.Id == dependency.Id)
            .Select(d => new DependencyDto(d.Id, d.TaskId, d.DependsOnTaskId, d.DependsOnTask.Title, d.DependsOnTask.Status))
            .FirstAsync();

        return StatusCode(StatusCodes.Status201Created, dto);
    }

    [HttpDelete("dependencies/{dependencyId:int}")]
    public async Task<IActionResult> DeleteDependency(int dependencyId)
    {
        var userId = CurrentUser.GetId(User);

        var dependency = await _db.TaskDependencies.FirstOrDefaultAsync(d => d.Id == dependencyId);
        if (dependency is null) throw new NotFoundException("Dependency not found.");
        var task = await _db.Tasks.FirstAsync(t => t.Id == dependency.TaskId);
        var project = await _db.Projects.FirstAsync(p => p.Id == task.ProjectId);
        await _access.EnsureCanWriteAsync(userId, project.WorkspaceId);

        _activity.Log(project.WorkspaceId, ActivityAction.DependencyRemoved, userId, project.Id, task.Id,
            new { taskId = dependency.TaskId, dependsOnTaskId = dependency.DependsOnTaskId });
        _db.TaskDependencies.Remove(dependency);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Yorumlar ----------

    [HttpGet("tasks/{id:int}/comments")]
    public async Task<ActionResult<List<CommentDto>>> GetComments(int id)
    {
        var userId = CurrentUser.GetId(User);
        var (task, project) = await LoadTaskWithProjectAsync(id);
        await _access.EnsureMemberAsync(userId, project.WorkspaceId);

        var comments = await _db.Comments.AsNoTracking()
            .Where(c => c.TaskItemId == task.Id)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new CommentDto(c.Id, c.TaskItemId, c.AuthorId, c.Author.DisplayName, c.Content, c.CreatedAt))
            .ToListAsync();

        return Ok(comments);
    }

    [HttpPost("tasks/{id:int}/comments")]
    public async Task<ActionResult<CommentDto>> AddComment(int id, CreateCommentRequest request)
    {
        var userId = CurrentUser.GetId(User);
        var (task, project) = await LoadTaskWithProjectAsync(id);
        await _access.EnsureCanWriteAsync(userId, project.WorkspaceId);

        var comment = new Comment
        {
            TaskItemId = task.Id,
            AuthorId = userId,
            Content = request.Content.Trim(),
            CreatedAt = DateTime.UtcNow,
        };
        _db.Comments.Add(comment);
        _activity.Log(project.WorkspaceId, ActivityAction.CommentAdded, userId, project.Id, task.Id, details: null);
        await _db.SaveChangesAsync();

        var author = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
        return StatusCode(StatusCodes.Status201Created,
            new CommentDto(comment.Id, comment.TaskItemId, author.Id, author.DisplayName, comment.Content, comment.CreatedAt));
    }

    /// <summary>Yorumu yazar veya workspace Admin'i siler.</summary>
    [HttpDelete("comments/{commentId:int}")]
    public async Task<IActionResult> DeleteComment(int commentId)
    {
        var userId = CurrentUser.GetId(User);

        var comment = await _db.Comments.FirstOrDefaultAsync(c => c.Id == commentId);
        if (comment is null) throw new NotFoundException("Comment not found.");
        var task = await _db.Tasks.FirstAsync(t => t.Id == comment.TaskItemId);
        var project = await _db.Projects.FirstAsync(p => p.Id == task.ProjectId);
        var role = await _access.EnsureMemberAsync(userId, project.WorkspaceId);

        if (comment.AuthorId != userId && role != WorkspaceRole.Admin)
            throw new ForbiddenAccessException("You can only delete your own comments.");

        _activity.Log(project.WorkspaceId, ActivityAction.CommentDeleted, userId, project.Id, task.Id, details: null);
        _db.Comments.Remove(comment);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Yardımcılar ----------

    private async Task<(TaskItem Task, Project Project)> LoadTaskWithProjectAsync(int taskId)
    {
        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null) throw new NotFoundException("Task not found.");
        var project = await _db.Projects.FirstAsync(p => p.Id == task.ProjectId);
        return (task, project);
    }

    private async Task ValidateAssigneeAsync(int? assigneeId, int workspaceId)
    {
        if (assigneeId is null) return;
        var isMember = await _db.WorkspaceMembers.AnyAsync(m => m.WorkspaceId == workspaceId && m.UserId == assigneeId.Value);
        if (!isMember) throw new BadRequestException("Assignee must be a member of the workspace.");
    }

    private async Task ValidateTagsAsync(List<int>? tagIds, int workspaceId)
    {
        if (tagIds is null || tagIds.Count == 0) return;
        var distinct = tagIds.Distinct().ToList();
        var validCount = await _db.Tags.CountAsync(t => t.WorkspaceId == workspaceId && distinct.Contains(t.Id));
        if (validCount != distinct.Count)
            throw new BadRequestException("One or more tags do not belong to this workspace.");
    }

    private async Task<TaskDetailDto> LoadTaskDetailAsync(int taskId)
    {
        var task = await _db.Tasks.AsNoTracking()
            .Where(t => t.Id == taskId)
            .Select(t => new
            {
                t.Id, t.ProjectId, t.Title, t.Description, t.Status, t.Priority, t.OrderIndex,
                t.AssigneeId,
                AssigneeName = t.Assignee != null ? t.Assignee.DisplayName : null,
                t.DueDate, t.CreatedAt, t.UpdatedAt,
            })
            .FirstAsync();

        var tags = await _db.TaskTags.AsNoTracking()
            .Where(tt => tt.TaskItemId == taskId)
            .Select(tt => new TagDto(tt.Tag.Id, tt.Tag.Name, tt.Tag.Color))
            .ToListAsync();

        var subtasks = await _db.Subtasks.AsNoTracking()
            .Where(s => s.TaskItemId == taskId)
            .OrderBy(s => s.Id)
            .Select(s => new SubtaskDto(s.Id, s.TaskItemId, s.Title, s.IsCompleted, s.CreatedAt))
            .ToListAsync();

        var dependencies = await _db.TaskDependencies.AsNoTracking()
            .Where(d => d.TaskId == taskId)
            .Select(d => new DependencyDto(d.Id, d.TaskId, d.DependsOnTaskId, d.DependsOnTask.Title, d.DependsOnTask.Status))
            .ToListAsync();

        return new TaskDetailDto(
            task.Id, task.ProjectId, task.Title, task.Description, task.Status, task.Priority, task.OrderIndex,
            task.AssigneeId, task.AssigneeName, task.DueDate, task.CreatedAt, task.UpdatedAt,
            tags, subtasks, dependencies);
    }

    private static SubtaskDto ToDto(Subtask s) => new(s.Id, s.TaskItemId, s.Title, s.IsCompleted, s.CreatedAt);
}