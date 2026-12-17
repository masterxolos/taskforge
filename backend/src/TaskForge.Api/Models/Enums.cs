namespace TaskForge.Api.Models;

/// <summary>Workspace üye rolü.</summary>
public enum WorkspaceRole
{
    Admin = 0,
    Member = 1,
    Viewer = 2
}

/// <summary>Proje durumu.</summary>
public enum ProjectStatus
{
    Active = 0,
    Paused = 1,
    Completed = 2
}

/// <summary>Kanban kolonu / görev durumu.</summary>
public enum WorkflowStatus
{
    Backlog = 0,
    Todo = 1,
    InProgress = 2,
    Done = 3
}

/// <summary>Görev önceliği.</summary>
public enum TaskPriority
{
    Low = 0,
    Medium = 1,
    High = 2,
    Urgent = 3
}

/// <summary>Aktivite geçmişi eylem türleri (audit log).</summary>
public enum ActivityAction
{
    WorkspaceCreated = 0,
    WorkspaceUpdated = 1,
    WorkspaceDeleted = 2,
    MemberAdded = 3,
    MemberRemoved = 4,
    MemberRoleChanged = 5,
    ProjectCreated = 6,
    ProjectUpdated = 7,
    ProjectDeleted = 8,
    TaskCreated = 9,
    TaskUpdated = 10,
    TaskDeleted = 11,
    TaskMoved = 12,
    SubtaskAdded = 13,
    SubtaskUpdated = 14,
    SubtaskDeleted = 15,
    DependencyAdded = 16,
    DependencyRemoved = 17,
    CommentAdded = 18,
    CommentDeleted = 19,
    TagCreated = 20,
    TagDeleted = 21,
    TaskImported = 22
}