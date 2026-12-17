namespace TaskForge.Api.Models;

/// <summary>Audit log / aktivite geçmişi kaydı.</summary>
public class ActivityLog
{
    public int Id { get; set; }
    public int WorkspaceId { get; set; }
    public Workspace Workspace { get; set; } = null!;
    public int? ProjectId { get; set; }
    public int? TaskItemId { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public ActivityAction Action { get; set; }
    /// <summary>Eyleme özel detaylar (JSON).</summary>
    public string? Details { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}