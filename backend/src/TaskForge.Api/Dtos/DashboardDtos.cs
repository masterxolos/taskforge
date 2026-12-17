using TaskForge.Api.Models;

namespace TaskForge.Api.Dtos;

public record ActivityLogDto(
    int Id,
    ActivityAction Action,
    string? Details,
    int UserId,
    string UserDisplayName,
    int? ProjectId,
    int? TaskItemId,
    string? TaskTitle,
    DateTime CreatedAt);

public record ProjectProgressDto(int Id, string Name, string Color, int TotalTasks, int DoneTasks, double ProgressPercent);

/// <summary>Dashboard istatistikleri.</summary>
public record DashboardStatsDto(
    int TotalTasks,
    int DoneTasks,
    int OverdueCount,
    int DueSoonCount,
    int CompletedLast7Days,
    int MyOpenTaskCount,
    IReadOnlyDictionary<string, int> TasksByStatus,
    IReadOnlyDictionary<string, int> TasksByPriority,
    IReadOnlyList<ProjectProgressDto> Projects,
    IReadOnlyList<ActivityLogDto> RecentActivity);