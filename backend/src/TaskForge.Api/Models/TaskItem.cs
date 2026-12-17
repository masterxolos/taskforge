namespace TaskForge.Api.Models;

public class TaskItem
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public WorkflowStatus Status { get; set; } = WorkflowStatus.Todo;
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    /// <summary>Kolon içindeki sıralama (drag-drop ile güncellenir).</summary>
    public int OrderIndex { get; set; }

    public int? AssigneeId { get; set; }
    public User? Assignee { get; set; }
    public DateTime? DueDate { get; set; }
    public int CreatedById { get; set; }
    public User CreatedBy { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<Subtask> Subtasks { get; set; } = [];
    public List<TaskTag> Tags { get; set; } = [];
    public List<Comment> Comments { get; set; } = [];

    /// <summary>Bu görevin bağımlı olduğu görevler (TaskId -&gt; DependsOnTaskId).</summary>
    public List<TaskDependency> Dependencies { get; set; } = [];
}

/// <summary>Hafif alt görev checklist kalemi.</summary>
public class Subtask
{
    public int Id { get; set; }
    public int TaskItemId { get; set; }
    public TaskItem TaskItem { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Görev bağımlılığı: TaskId, DependsOnTaskId'ye bağımlıdır.</summary>
public class TaskDependency
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public TaskItem Task { get; set; } = null!;
    public int DependsOnTaskId { get; set; }
    public TaskItem DependsOnTask { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Workspace kapsamlı etiket.</summary>
public class Tag
{
    public int Id { get; set; }
    public int WorkspaceId { get; set; }
    public Workspace Workspace { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = "#8c8c8c";

    public List<TaskTag> Tasks { get; set; } = [];
}

public class TaskTag
{
    public int TaskItemId { get; set; }
    public TaskItem TaskItem { get; set; } = null!;
    public int TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}