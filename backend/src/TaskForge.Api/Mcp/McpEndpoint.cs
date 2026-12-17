using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using TaskForge.Api.Auth;
using TaskForge.Api.Data;
using TaskForge.Api.Models;
using TaskForge.Api.Services;

namespace TaskForge.Api.Mcp;

/// <summary>
/// Minimal MCP (Model Context Protocol) sunucusu — Streamable HTTP transport, JSON-RPC 2.0.
/// Stateless çalışır: her POST /mcp isteği bağımsız işlenir (session id gerekmez).
/// Yetkilendirme REST API ile aynıdır: JWT bearer; araçlar workspace rol kurallarına saygı duyar.
/// </summary>
public static class McpEndpoint
{
    public const string ServerName = "taskforge-mcp";
    public const string ServerVersion = "1.0.0";
    private const string ProtocolVersion = "2025-06-18";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    public static void MapMcpEndpoint(this WebApplication app)
    {
        app.MapPost("/mcp", HandleAsync).RequireAuthorization();
        // SSE stream (GET) desteklenmiyor: stateless JSON-RPC yanıtı application/json döner.
        app.MapMethods("/mcp", new[] { "GET" }, () => Results.StatusCode(StatusCodes.Status405MethodNotAllowed));
    }

    private static async Task<IResult> HandleAsync(HttpContext http, CancellationToken ct)
    {
        JsonNode? body;
        try
        {
            body = await JsonNode.ParseAsync(http.Request.Body, cancellationToken: ct);
        }
        catch (JsonException)
        {
            return Error(null, -32700, "Parse error");
        }

        if (body is null)
            return Error(null, -32600, "Invalid Request");

        // Batch desteklenir: dizi gelirse her öğe için yanıt üretilir.
        if (body is JsonArray batch)
        {
            var responses = new List<JsonNode?>();
            foreach (var item in batch)
            {
                if (item is null) continue;
                // Nesne olmayan öğe 500 yerine JSON-RPC "Invalid Request" almalı.
                if (item is not JsonObject)
                {
                    responses.Add(ErrorNode(null, -32600, "Invalid Request"));
                    continue;
                }
                var response = await HandleSingleAsync(item, http, ct);
                if (response is not null) responses.Add(response);
            }
            return responses.Count == 0 ? Results.Accepted() : Results.Json(responses, JsonOptions);
        }

        if (body is not JsonObject)
            return Error(null, -32600, "Invalid Request");

        var single = await HandleSingleAsync(body, http, ct);
        return single is null ? Results.Accepted() : Results.Json(single, JsonOptions);
    }

    /// <summary>Bir JSON-RPC isteğini işler; notification ise yanıt üretmez (null döner).</summary>
    private static async Task<JsonNode?> HandleSingleAsync(JsonNode request, HttpContext http, CancellationToken ct)
    {
        // id serbest biçimlidir (string/sayı); aynen yankılanır.
        var id = request["id"]?.DeepClone();
        // Yanlış tipli method alanı 500 yerine JSON-RPC "Invalid Request" döndürmeli.
        var method = request["method"] is JsonValue mv && mv.TryGetValue<string>(out var m) ? m : null;

        if (string.IsNullOrEmpty(method))
            return ErrorNode(id, -32600, "Invalid Request");

        // Bildirimler (notifications/*) yanıt gerektirmez.
        if (method.StartsWith("notifications/", StringComparison.Ordinal))
            return null;

        try
        {
            JsonNode result = method switch
            {
                "initialize" => new JsonObject
                {
                    ["protocolVersion"] = ProtocolVersion,
                    ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                    ["serverInfo"] = new JsonObject
                    {
                        ["name"] = ServerName,
                        ["version"] = ServerVersion,
                    },
                },
                "ping" => new JsonObject(),
                "tools/list" => ToolsListResult(),
                "tools/call" => await ToolCallAsync(request["params"], http, ct),
                _ => throw new McpMethodException(-32601, $"Method not found: {method}"),
            };

            return new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = result };
        }
        catch (McpMethodException e)
        {
            return ErrorNode(id, e.Code, e.Message);
        }
    }

    // ---------- tools/list ----------

    private static JsonNode ToolsListResult() => new JsonObject
    {
        ["tools"] = new JsonArray(
            Tool("list_workspaces", "Kullanıcının üye olduğu workspace'leri listeler.", new JsonObject()),
            Tool("list_projects", "Workspace'teki projeleri görev sayılarıyla listeler.",
                Schema(new[] { "workspaceId" }, ("workspaceId", "integer", "Workspace kimliği"))),
            Tool("list_tasks", "Projedeki görevleri durum/arama filtresiyle listeler (en fazla 50).",
                Schema(new[] { "projectId" }, ("projectId", "integer", "Proje kimliği"),
                    ("status", "string", "Backlog | Todo | InProgress | Done"),
                    ("search", "string", "Başlık/açıklamada arama (büyük/küçük harf duyarsız)"))),
            Tool("get_task", "Görev detayını etiketler, alt görevler, bağımlılıklar ve yorumlarla döner.",
                Schema(new[] { "taskId" }, ("taskId", "integer", "Görev kimliği"))),
            Tool("create_task", "Projeye yeni görev ekler (Todo kolonunun sonuna).",
                Schema(new[] { "projectId", "title" }, ("projectId", "integer", "Proje kimliği"),
                    ("title", "string", "Görev başlığı"),
                    ("description", "string", "Açıklama"),
                    ("priority", "string", "Low | Medium | High | Urgent"))),
            Tool("move_task", "Görevi kanban kolonuna/ikonumuna taşır (kolon yeniden numaralanır).",
                Schema(new[] { "taskId", "status" }, ("taskId", "integer", "Görev kimliği"),
                    ("status", "string", "Backlog | Todo | InProgress | Done"),
                    ("orderIndex", "integer", "Hedef konum (0-based; verilmezse sona eklenir)"))),
            Tool("add_comment", "Göreve yorum ekler.",
                Schema(new[] { "taskId", "content" }, ("taskId", "integer", "Görev kimliği"),
                    ("content", "string", "Yorum metni"))),
            Tool("dashboard_stats", "Workspace istatistikleri: durum/priorite dağılımı, gecikmiş ve yaklaşan görevler.",
                Schema(new[] { "workspaceId" }, ("workspaceId", "integer", "Workspace kimliği")))
        ),
    };

    private static JsonObject Tool(string name, string description, JsonObject inputSchema) => new()
    {
        ["name"] = name,
        ["description"] = description,
        ["inputSchema"] = inputSchema,
    };

    private static JsonObject Schema(string[] required, params (string Name, string Type, string Description)[] properties)
    {
        var props = new JsonObject();
        foreach (var (name, type, description) in properties)
            props[name] = new JsonObject { ["type"] = type, ["description"] = description };

        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = props,
            ["required"] = new JsonArray(required.Select(r => (JsonNode)r).ToArray()),
        };
    }

    // ---------- tools/call ----------

    private static async Task<JsonNode> ToolCallAsync(JsonNode? parameters, HttpContext http, CancellationToken ct)
    {
        if (parameters is not JsonObject)
            throw new McpMethodException(-32602, "Invalid params: 'params' must be an object");
        if (parameters["arguments"] is { } rawArgs && rawArgs is not JsonObject)
            throw new McpMethodException(-32602, "Invalid params: 'arguments' must be an object");

        var name = parameters?["name"] is JsonValue nv && nv.TryGetValue<string>(out var n) ? n : null;
        if (string.IsNullOrEmpty(name))
            throw new McpMethodException(-32602, "Invalid params: missing tool name");

        var args = parameters!["arguments"] as JsonObject ?? new JsonObject();
        var userId = CurrentUser.GetId(http.User);

        try
        {
            using var scope = http.RequestServices.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var access = scope.ServiceProvider.GetRequiredService<IWorkspaceAccessService>();
            var ops = scope.ServiceProvider.GetRequiredService<ITaskOperationsService>();
            var activity = scope.ServiceProvider.GetRequiredService<IActivityLogService>();

            JsonNode? payload = name switch
            {
                "list_workspaces" => await ListWorkspacesAsync(db, userId),
                "list_projects" => await ListProjectsAsync(db, access, userId, GetInt(args, "workspaceId")),
                "list_tasks" => await ListTasksAsync(db, access, userId, args),
                "get_task" => await GetTaskAsync(db, access, userId, GetInt(args, "taskId")),
                "create_task" => await CreateTaskAsync(db, access, activity, userId, args),
                "move_task" => await MoveTaskAsync(db, access, activity, ops, userId, args),
                "add_comment" => await AddCommentAsync(db, access, activity, userId, args),
                "dashboard_stats" => await DashboardStatsAsync(db, access, userId, GetInt(args, "workspaceId")),
                _ => throw new McpMethodException(-32601, $"Unknown tool: {name}"),
            };

            return new JsonObject
            {
                ["content"] = new JsonArray(new JsonObject
                {
                    ["type"] = "text",
                    ["text"] = JsonSerializer.Serialize(payload, JsonOptions),
                }),
                ["isError"] = false,
            };
        }
        catch (McpMethodException)
        {
            throw;
        }
        catch (NotFoundException e)
        {
            return ToolError(e.Message);
        }
        catch (ForbiddenAccessException e)
        {
            return ToolError(e.Message);
        }
        catch (ConflictException e)
        {
            return ToolError(e.Message);
        }
        catch (BadRequestException e)
        {
            return ToolError(e.Message);
        }
    }

    private static JsonObject ToolError(string message) => new()
    {
        ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = message }),
        ["isError"] = true,
    };

    // ---------- Araç uygulamaları (REST controller'larla aynı iş kuralları) ----------

    private static async Task<JsonNode?> ListWorkspacesAsync(AppDbContext db, int userId) =>
        JsonSerializer.SerializeToNode(await db.WorkspaceMembers.AsNoTracking()
            .Where(m => m.UserId == userId)
            .Join(db.Workspaces, m => m.WorkspaceId, w => w.Id, (m, w) => new { Role = m.Role, Workspace = w })
            .Join(db.Users, x => x.Workspace.OwnerId, u => u.Id, (x, owner) => new { x.Role, x.Workspace, OwnerName = owner.DisplayName })
            .OrderBy(x => x.Workspace.Name)
            .Select(x => new
            {
                id = x.Workspace.Id,
                name = x.Workspace.Name,
                description = x.Workspace.Description,
                ownerId = x.Workspace.OwnerId,
                ownerName = x.OwnerName,
                role = x.Role.ToString(),
                memberCount = db.WorkspaceMembers.Count(mm => mm.WorkspaceId == x.Workspace.Id),
            })
            .ToListAsync());

    private static async Task<JsonNode?> ListProjectsAsync(AppDbContext db, IWorkspaceAccessService access, int userId, int workspaceId)
    {
        await access.EnsureMemberAsync(userId, workspaceId);
        return JsonSerializer.SerializeToNode(await db.Projects.AsNoTracking()
            .Where(p => p.WorkspaceId == workspaceId)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new
            {
                id = p.Id,
                name = p.Name,
                description = p.Description,
                color = p.Color,
                status = p.Status.ToString(),
                totalTasks = db.Tasks.Count(t => t.ProjectId == p.Id),
                doneTasks = db.Tasks.Count(t => t.ProjectId == p.Id && t.Status == WorkflowStatus.Done),
            })
            .ToListAsync());
    }

    private static async Task<JsonNode?> ListTasksAsync(AppDbContext db, IWorkspaceAccessService access, int userId, JsonObject args)
    {
        var projectId = GetInt(args, "projectId");
        await EnsureProjectMemberAsync(db, access, userId, projectId);

        var query = db.Tasks.AsNoTracking().Where(t => t.ProjectId == projectId);

        if (args["status"] is JsonValue sv && sv.TryGetValue<string>(out var statusText)
            && Enum.TryParse<WorkflowStatus>(statusText, true, out var status))
            query = query.Where(t => t.Status == status);

        var search = GetString(args, "search");
        if (!string.IsNullOrEmpty(search))
        {
            var term = TextFold.Fold(search)!;
            query = query.Where(t => t.Title.ToLower().Contains(term)
                || (t.Description != null && t.Description.ToLower().Contains(term)));
        }

        return JsonSerializer.SerializeToNode(await query
            .OrderBy(t => t.OrderIndex).ThenBy(t => t.Id)
            .Take(50)
            .Select(t => new
            {
                id = t.Id,
                title = t.Title,
                status = t.Status.ToString(),
                priority = t.Priority.ToString(),
                assigneeId = t.AssigneeId,
                dueDate = t.DueDate,
                orderIndex = t.OrderIndex,
            })
            .ToListAsync());
    }

    private static async Task<JsonNode?> GetTaskAsync(AppDbContext db, IWorkspaceAccessService access, int userId, int taskId)
    {
        var task = await db.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null) throw new NotFoundException("Task not found.");
        await EnsureProjectMemberAsync(db, access, userId, task.ProjectId);

        var tags = await db.TaskTags.AsNoTracking()
            .Where(tt => tt.TaskItemId == taskId)
            .Select(tt => new { id = tt.Tag.Id, name = tt.Tag.Name, color = tt.Tag.Color })
            .ToListAsync();

        var subtasks = await db.Subtasks.AsNoTracking()
            .Where(s => s.TaskItemId == taskId)
            .OrderBy(s => s.Id)
            .Select(s => new { id = s.Id, title = s.Title, isCompleted = s.IsCompleted })
            .ToListAsync();

        var dependencies = await db.TaskDependencies.AsNoTracking()
            .Where(d => d.TaskId == taskId)
            .Select(d => new { dependsOnTaskId = d.DependsOnTaskId, title = d.DependsOnTask.Title })
            .ToListAsync();

        var comments = await db.Comments.AsNoTracking()
            .Where(c => c.TaskItemId == taskId)
            .OrderByDescending(c => c.CreatedAt)
            .Take(20)
            .Select(c => new { id = c.Id, author = c.Author.DisplayName, content = c.Content, createdAt = c.CreatedAt })
            .ToListAsync();

        return JsonSerializer.SerializeToNode(new
        {
            id = task.Id,
            title = task.Title,
            description = task.Description,
            status = task.Status.ToString(),
            priority = task.Priority.ToString(),
            assigneeId = task.AssigneeId,
            dueDate = task.DueDate,
            orderIndex = task.OrderIndex,
            tags, subtasks, dependencies, comments,
        });
    }

    private static async Task<JsonNode?> CreateTaskAsync(AppDbContext db, IWorkspaceAccessService access,
        IActivityLogService activity, int userId, JsonObject args)
    {
        var projectId = GetInt(args, "projectId");
        var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId);
        if (project is null) throw new NotFoundException("Project not found.");
        await access.EnsureMemberAsync(userId, project.WorkspaceId);
        await access.EnsureCanWriteAsync(userId, project.WorkspaceId);

        var title = GetString(args, "title");
        if (string.IsNullOrEmpty(title)) throw new BadRequestException("Title is required.");
        var description = GetString(args, "description");
        EnsureMaxLength(title, MaxTitleLength, "title");
        EnsureMaxLength(description, MaxDescriptionLength, "description");

        var priority = TaskPriority.Medium;
        if (args["priority"] is JsonValue pv)
        {
            if (!pv.TryGetValue<string>(out var priorityText) || !Enum.TryParse(priorityText, true, out priority))
                throw new BadRequestException("Invalid priority value.");
        }

        var orderIndex = await db.Tasks.CountAsync(t => t.ProjectId == projectId && t.Status == WorkflowStatus.Todo);
        var now = DateTime.UtcNow;

        var task = new TaskItem
        {
            ProjectId = projectId,
            Title = title,
            Description = description,
            Status = WorkflowStatus.Todo,
            Priority = priority,
            OrderIndex = orderIndex,
            CreatedById = userId,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync(); // task.Id burada dolar

        activity.Log(project.WorkspaceId, ActivityAction.TaskCreated, userId,
            projectId: projectId, taskItemId: task.Id, details: new { title });
        await db.SaveChangesAsync();

        return JsonSerializer.SerializeToNode(new { id = task.Id, title = task.Title, status = task.Status.ToString() });
    }

    private static async Task<JsonNode?> MoveTaskAsync(AppDbContext db, IWorkspaceAccessService access,
        IActivityLogService activity, ITaskOperationsService ops, int userId, JsonObject args)
    {
        var taskId = GetInt(args, "taskId");
        var task = await db.Tasks.FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null) throw new NotFoundException("Task not found.");

        var project = await db.Projects.AsNoTracking().FirstAsync(p => p.Id == task.ProjectId);
        await access.EnsureCanWriteAsync(userId, project.WorkspaceId);

        if (args["status"] is not JsonValue sv || !sv.TryGetValue<string>(out var statusText)
            || !Enum.TryParse<WorkflowStatus>(statusText, true, out var newStatus))
            throw new BadRequestException("Invalid or missing status value.");

        int? orderIndex = GetIntOrNull(args, "orderIndex");
        var oldStatus = task.Status;

        await ops.MoveAsync(task, newStatus, orderIndex);
        activity.Log(project.WorkspaceId, ActivityAction.TaskMoved, userId, projectId: project.Id, taskItemId: task.Id,
            details: new { from = oldStatus.ToString(), to = newStatus.ToString() });
        await db.SaveChangesAsync();

        return JsonSerializer.SerializeToNode(new { id = task.Id, status = task.Status.ToString(), orderIndex = task.OrderIndex });
    }

    private static async Task<JsonNode?> AddCommentAsync(AppDbContext db, IWorkspaceAccessService access,
        IActivityLogService activity, int userId, JsonObject args)
    {
        var taskId = GetInt(args, "taskId");
        var task = await db.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == taskId);
        if (task is null) throw new NotFoundException("Task not found.");

        var project = await db.Projects.AsNoTracking().FirstAsync(p => p.Id == task.ProjectId);
        await access.EnsureCanWriteAsync(userId, project.WorkspaceId);

        var content = GetString(args, "content");
        if (string.IsNullOrEmpty(content)) throw new BadRequestException("Content is required.");
        EnsureMaxLength(content, MaxCommentLength, "content");

        var comment = new Comment { TaskItemId = taskId, AuthorId = userId, Content = content, CreatedAt = DateTime.UtcNow };
        db.Comments.Add(comment);
        activity.Log(project.WorkspaceId, ActivityAction.CommentAdded, userId, projectId: project.Id, taskItemId: taskId);
        await db.SaveChangesAsync();

        return JsonSerializer.SerializeToNode(new { id = comment.Id, createdAt = comment.CreatedAt });
    }

    private static async Task<JsonNode?> DashboardStatsAsync(AppDbContext db, IWorkspaceAccessService access, int userId, int workspaceId)
    {
        await access.EnsureMemberAsync(userId, workspaceId);

        var projectIds = await db.Projects.AsNoTracking()
            .Where(p => p.WorkspaceId == workspaceId)
            .Select(p => p.Id)
            .ToListAsync();

        var now = DateTime.UtcNow;
        var byStatus = await db.Tasks.Where(t => projectIds.Contains(t.ProjectId))
            .GroupBy(t => t.Status).Select(g => new { status = g.Key.ToString(), count = g.Count() }).ToListAsync();
        var byPriority = await db.Tasks.Where(t => projectIds.Contains(t.ProjectId))
            .GroupBy(t => t.Priority).Select(g => new { priority = g.Key.ToString(), count = g.Count() }).ToListAsync();

        return JsonSerializer.SerializeToNode(new
        {
            workspaceId,
            totalTasks = projectIds.Count == 0 ? 0 : await db.Tasks.CountAsync(t => projectIds.Contains(t.ProjectId)),
            overdue = await db.Tasks.CountAsync(t => projectIds.Contains(t.ProjectId) && t.DueDate < now.Date && t.Status != WorkflowStatus.Done),
            dueSoon7Days = await db.Tasks.CountAsync(t => projectIds.Contains(t.ProjectId)
                && t.DueDate >= now.Date && t.DueDate < now.Date.AddDays(8) && t.Status != WorkflowStatus.Done),
            byStatus,
            byPriority,
        });
    }

    // ---------- yardımcılar ----------

    private static async Task EnsureProjectMemberAsync(AppDbContext db, IWorkspaceAccessService access, int userId, int projectId)
    {
        var workspaceId = await db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId)
            .Select(p => p.WorkspaceId)
            .FirstOrDefaultAsync();
        if (workspaceId == 0) throw new NotFoundException("Project not found.");
        await access.EnsureMemberAsync(userId, workspaceId);
    }

    private static int GetInt(JsonObject args, string key) =>
        args[key] is JsonValue v && v.TryGetValue<int>(out var i) ? i : throw new BadRequestException($"Missing or invalid '{key}'.");

    /// <summary>Zorunlu olmayan tamsayı argümanı; yanlış tip/eksik değer → null (hata fırlatmaz).</summary>
    private static int? GetIntOrNull(JsonObject args, string key) =>
        args[key] is JsonValue v && v.TryGetValue<int>(out var i) ? i : null;

    /// <summary>Başlık/açıklama/içerik gibi metin argümanları; yanlış tip → null (çağıran karar verir).</summary>
    private static string? GetString(JsonObject args, string key) =>
        args[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : null;

    // REST DTO'larındaki sınırlarla aynı.
    private const int MaxTitleLength = 300;
    private const int MaxDescriptionLength = 5000;
    private const int MaxCommentLength = 2000;

    private static void EnsureMaxLength(string? value, int max, string key)
    {
        if (value is not null && value.Length > max)
            throw new McpMethodException(-32602, $"Invalid params: '{key}' must be at most {max} characters");
    }

    /// <summary>tools/call içindeki yöntem hataları (bilinmeyen araç vb.) için.</summary>
    private sealed class McpMethodException(int code, string message) : Exception(message)
    {
        public int Code { get; } = code;
    }

    private static IResult Error(JsonNode? id, int code, string message) =>
        Results.Json(ErrorNode(id, code, message));

    private static JsonObject ErrorNode(JsonNode? id, int code, string message) => new()
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id,
        ["error"] = new JsonObject { ["code"] = code, ["message"] = message },
    };
}