using Microsoft.EntityFrameworkCore;
using TaskForge.Api.Data;
using TaskForge.Api.Models;

namespace TaskForge.Api.Services;

/// <summary>Kanban taşıma ve görev bağımlılığı iş kuralları.</summary>
public interface ITaskOperationsService
{
    /// <summary>Görevi yeni kolona/konumuna taşır; hedef ve eski kolonu yeniden numaralandırır.</summary>
    Task MoveAsync(TaskItem task, WorkflowStatus newStatus, int? targetIndex);

    /// <summary>Bağımlılık ekler. Self-reference, çapraz proje, duplicate ve circular bağımlılığı reddeder.</summary>
    Task<TaskDependency> AddDependencyAsync(int taskId, int dependsOnTaskId);

    /// <summary>Bir kolonu 0'dan itibaren boşluksuz yeniden numaralandırır; excludeTaskId (taşınan/silinen görev) hariç.</summary>
    Task RenumberColumnAsync(int projectId, WorkflowStatus status, int? excludeTaskId = null);
}

public class TaskOperationsService : ITaskOperationsService
{
    private readonly AppDbContext _db;

    public TaskOperationsService(AppDbContext db) => _db = db;

    public async Task MoveAsync(TaskItem task, WorkflowStatus newStatus, int? targetIndex)
    {
        var oldStatus = task.Status;

        // Hedef kolondaki görevler (taşınan hariç), mevcut sıraya göre
        var columnTasks = await _db.Tasks
            .Where(t => t.ProjectId == task.ProjectId && t.Status == newStatus && t.Id != task.Id)
            .OrderBy(t => t.OrderIndex)
            .ThenBy(t => t.Id)
            .ToListAsync();

        var insertAt = targetIndex is null || targetIndex.Value < 0
            ? columnTasks.Count
            : Math.Min(targetIndex.Value, columnTasks.Count);
        columnTasks.Insert(insertAt, task);

        for (var i = 0; i < columnTasks.Count; i++)
        {
            columnTasks[i].Status = newStatus;
            columnTasks[i].OrderIndex = i;
        }

        // Eski kolondaki boşlukları kapat (kolon değiştiyse). Taşınan görev hariç tutulmalı: veritabanında
        // hâlâ eski kolonda göründüğü için önceden bu döngü yeni konumunu eski sırasıyla eziyordu.
        if (oldStatus != newStatus)
            await RenumberColumnAsync(task.ProjectId, oldStatus, task.Id);

        task.UpdatedAt = DateTime.UtcNow;
    }

    public async Task RenumberColumnAsync(int projectId, WorkflowStatus status, int? excludeTaskId = null)
    {
        var remaining = await _db.Tasks
            .Where(t => t.ProjectId == projectId && t.Status == status && t.Id != excludeTaskId)
            .OrderBy(t => t.OrderIndex)
            .ThenBy(t => t.Id)
            .ToListAsync();

        for (var i = 0; i < remaining.Count; i++)
            remaining[i].OrderIndex = i;
    }

    public async Task<TaskDependency> AddDependencyAsync(int taskId, int dependsOnTaskId)
    {
        if (taskId == dependsOnTaskId)
            throw new BadRequestException("A task cannot depend on itself.");

        var tasks = await _db.Tasks
            .Where(t => t.Id == taskId || t.Id == dependsOnTaskId)
            .Select(t => new { t.Id, t.ProjectId })
            .ToListAsync();

        var source = tasks.FirstOrDefault(t => t.Id == taskId);
        var target = tasks.FirstOrDefault(t => t.Id == dependsOnTaskId);
        if (source is null || target is null)
            throw new NotFoundException("Task not found.");
        if (source.ProjectId != target.ProjectId)
            throw new BadRequestException("Dependencies must be within the same project.");

        if (await _db.TaskDependencies.AnyAsync(d => d.TaskId == taskId && d.DependsOnTaskId == dependsOnTaskId))
            throw new ConflictException("This dependency already exists.");

        // Circular kontrol: hedef görevden DFS ile "bağımlı olduğu" görevler izlenir;
        // kaynak göreve ulaşılırsa yeni kenar bir döngü oluşturur.
        var edges = await _db.TaskDependencies
            .Select(d => new { d.TaskId, d.DependsOnTaskId })
            .ToListAsync();

        var visited = new HashSet<int>();
        var stack = new Stack<int>();
        stack.Push(dependsOnTaskId);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (!visited.Add(current)) continue;

            foreach (var edge in edges.Where(e => e.TaskId == current))
            {
                if (edge.DependsOnTaskId == taskId)
                    throw new ConflictException("Adding this dependency would create a circular dependency.");
                stack.Push(edge.DependsOnTaskId);
            }
        }

        var dependency = new TaskDependency
        {
            TaskId = taskId,
            DependsOnTaskId = dependsOnTaskId,
            CreatedAt = DateTime.UtcNow,
        };
        _db.TaskDependencies.Add(dependency);
        return dependency;
    }
}