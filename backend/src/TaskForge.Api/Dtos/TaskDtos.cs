using System.ComponentModel.DataAnnotations;
using TaskForge.Api.Models;

namespace TaskForge.Api.Dtos;

public class CreateTaskRequest
{
    [Required]
    public int ProjectId { get; set; }

    [Required(ErrorMessage = "Title is required.")]
    [MaxLength(300)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(5000)]
    public string? Description { get; set; }

    public WorkflowStatus Status { get; set; } = WorkflowStatus.Todo;

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    public int? AssigneeId { get; set; }

    public DateTime? DueDate { get; set; }

    public List<int>? TagIds { get; set; }
}

/// <summary>PUT: modal tüm alanları gönderir; null değerler alanı temizler.</summary>
public class UpdateTaskRequest
{
    [MaxLength(300)]
    public string? Title { get; set; }

    [MaxLength(5000)]
    public string? Description { get; set; }

    public WorkflowStatus? Status { get; set; }

    public TaskPriority? Priority { get; set; }

    public int? AssigneeId { get; set; }

    public DateTime? DueDate { get; set; }

    public List<int>? TagIds { get; set; }
}

public class MoveTaskRequest
{
    [Required]
    public WorkflowStatus Status { get; set; }

    /// <summary>Hedef konum (0 tabanlı). null ise kolon sonuna eklenir.</summary>
    public int? OrderIndex { get; set; }
}

public record TagDto(int Id, string Name, string Color, int TaskCount = 0);

public class CreateTagRequest
{
    [Required]
    public int WorkspaceId { get; set; }

    [Required(ErrorMessage = "Name is required.")]
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Color must be a hex value like #1677ff.")]
    public string? Color { get; set; }
}

/// <summary>Birden çok etiket adını çözer: var olanları döner, olmayanları oluşturur (idempotent).</summary>
public class ResolveTagsRequest
{
    [Required]
    public int WorkspaceId { get; set; }

    [Required(ErrorMessage = "Names is required.")]
    [MaxLength(50)]
    public List<string> Names { get; set; } = [];
}

public class UpdateTagRequest
{
    [Required(ErrorMessage = "Name is required.")]
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Color must be a hex value like #1677ff.")]
    public string? Color { get; set; }
}

public record SubtaskDto(int Id, int TaskItemId, string Title, bool IsCompleted, DateTime CreatedAt);

public class CreateSubtaskRequest
{
    [Required(ErrorMessage = "Title is required.")]
    [MaxLength(300)]
    public string Title { get; set; } = string.Empty;
}

public class UpdateSubtaskRequest
{
    [Required(ErrorMessage = "Title is required.")]
    [MaxLength(300)]
    public string Title { get; set; } = string.Empty;

    public bool IsCompleted { get; set; }
}

/// <summary>Bağımlılık satırı: bu görev, DependsOnTask'ı bekler.</summary>
public record DependencyDto(int Id, int TaskId, int DependsOnTaskId, string DependsOnTitle, WorkflowStatus DependsOnStatus);

public class AddDependencyRequest
{
    [Required]
    public int DependsOnTaskId { get; set; }
}

/// <summary>Liste görünümü için görev özeti.</summary>
public record TaskListDto(
    int Id,
    int ProjectId,
    string Title,
    string? Description,
    WorkflowStatus Status,
    TaskPriority Priority,
    int OrderIndex,
    int? AssigneeId,
    string? AssigneeName,
    DateTime? DueDate,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<TagDto> Tags,
    int SubtaskTotal,
    int SubtaskCompleted);

/// <summary>Detay görünümü: alt görevler + bağımlılıklar dahil.</summary>
public record TaskDetailDto(
    int Id,
    int ProjectId,
    string Title,
    string? Description,
    WorkflowStatus Status,
    TaskPriority Priority,
    int OrderIndex,
    int? AssigneeId,
    string? AssigneeName,
    DateTime? DueDate,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<TagDto> Tags,
    IReadOnlyList<SubtaskDto> Subtasks,
    IReadOnlyList<DependencyDto> DependsOn)
{
    public int SubtaskTotal => Subtasks.Count;
    public int SubtaskCompleted => Subtasks.Count(s => s.IsCompleted);
}

public class CreateCommentRequest
{
    [Required(ErrorMessage = "Content is required.")]
    [MaxLength(2000)]
    public string Content { get; set; } = string.Empty;
}

public record CommentDto(int Id, int TaskItemId, int AuthorId, string AuthorDisplayName, string Content, DateTime CreatedAt);