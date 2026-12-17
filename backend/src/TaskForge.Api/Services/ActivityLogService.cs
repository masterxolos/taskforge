using System.Text.Json;
using TaskForge.Api.Data;
using TaskForge.Api.Models;

namespace TaskForge.Api.Services;

/// <summary>Aktivite geçmişi / audit log yazma servisi. Kayıt ekler; SaveChanges çağrısı sorumluluğu çağıranındadır.</summary>
public interface IActivityLogService
{
    void Log(int workspaceId, ActivityAction action, int userId,
        int? projectId = null, int? taskItemId = null, object? details = null);
}

public class ActivityLogService : IActivityLogService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly AppDbContext _db;

    public ActivityLogService(AppDbContext db) => _db = db;

    public void Log(int workspaceId, ActivityAction action, int userId,
        int? projectId = null, int? taskItemId = null, object? details = null)
    {
        _db.ActivityLogs.Add(new ActivityLog
        {
            WorkspaceId = workspaceId,
            ProjectId = projectId,
            TaskItemId = taskItemId,
            UserId = userId,
            Action = action,
            Details = details is null ? null : JsonSerializer.Serialize(details, JsonOptions),
            CreatedAt = DateTime.UtcNow,
        });
    }
}