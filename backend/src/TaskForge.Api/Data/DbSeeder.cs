using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskForge.Api.Models;

namespace TaskForge.Api.Data;

/// <summary>Veritabanı boşsa demo verisi oluşturur (SeedOnStartup=true iken çalışır).</summary>
public static class DbSeeder
{
    public const string DemoPassword = "Demo1234!";

    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Users.AnyAsync()) return;

        var now = DateTime.UtcNow;
        var hasher = new PasswordHasher<User>();

        User MakeUser(string email, string displayName) => new()
        {
            Email = email,
            DisplayName = displayName,
            PasswordHash = hasher.HashPassword(null!, DemoPassword),
            CreatedAt = now.AddDays(-30),
        };

        var demo = MakeUser("demo@taskforge.dev", "Demo User");
        var alice = MakeUser("alice@taskforge.dev", "Alice Martin");
        var bob = MakeUser("bob@taskforge.dev", "Bob Chen");
        db.Users.AddRange(demo, alice, bob);
        // Kullanıcıları hemen kaydet: aşağıdaki Workspaces.OwnerId gerçek Id'leri referans almalı.
        await db.SaveChangesAsync();

        // --- Workspace 1: Acme Inc (tam demo verisi) ---
        var acme = new Workspace
        {
            Name = "Acme Inc",
            Description = "Ürün ekibi için ana çalışma alanı.",
            OwnerId = demo.Id,
            CreatedAt = now.AddDays(-30),
        };
        db.Workspaces.Add(acme);

        var sideProjects = new Workspace
        {
            Name = "Side Projects",
            Description = "Kişisel projeler.",
            OwnerId = alice.Id,
            CreatedAt = now.AddDays(-14),
        };
        db.Workspaces.Add(sideProjects);
        await db.SaveChangesAsync();

        db.WorkspaceMembers.AddRange(
            new WorkspaceMember { WorkspaceId = acme.Id, UserId = demo.Id, Role = WorkspaceRole.Admin, JoinedAt = now.AddDays(-30) },
            new WorkspaceMember { WorkspaceId = acme.Id, UserId = alice.Id, Role = WorkspaceRole.Member, JoinedAt = now.AddDays(-28) },
            new WorkspaceMember { WorkspaceId = acme.Id, UserId = bob.Id, Role = WorkspaceRole.Viewer, JoinedAt = now.AddDays(-20) },
            new WorkspaceMember { WorkspaceId = sideProjects.Id, UserId = alice.Id, Role = WorkspaceRole.Admin, JoinedAt = now.AddDays(-14) },
            new WorkspaceMember { WorkspaceId = sideProjects.Id, UserId = demo.Id, Role = WorkspaceRole.Member, JoinedAt = now.AddDays(-13) });

        // --- Etiketler (Acme) ---
        var bug = new Tag { WorkspaceId = acme.Id, Name = "Bug", Color = "#f5222d" };
        var feature = new Tag { WorkspaceId = acme.Id, Name = "Feature", Color = "#52c41a" };
        var design = new Tag { WorkspaceId = acme.Id, Name = "Design", Color = "#1677ff" };
        var docs = new Tag { WorkspaceId = acme.Id, Name = "Docs", Color = "#faad14" };
        db.Tags.AddRange(bug, feature, design, docs);

        // --- Projeler (Acme) ---
        var webRedesign = new Project
        {
            WorkspaceId = acme.Id, Name = "Website Redesign",
            Description = "Kurumsal sitenin yeni tasarım diliyle yeniden inşası.",
            Color = "#1677ff", CreatedById = demo.Id, CreatedAt = now.AddDays(-25), UpdatedAt = now.AddDays(-1),
        };
        var mobileApp = new Project
        {
            WorkspaceId = acme.Id, Name = "Mobile App",
            Description = "iOS/Android müşteri uygulaması.",
            Color = "#722ed1", CreatedById = demo.Id, CreatedAt = now.AddDays(-20), UpdatedAt = now.AddDays(-2),
        };
        var marketingSite = new Project
        {
            WorkspaceId = acme.Id, Name = "Marketing Site",
            Description = "Kampanya ve içerik sitesi.",
            Color = "#13c2c2", CreatedById = alice.Id, CreatedAt = now.AddDays(-10), UpdatedAt = now.AddDays(-1),
        };
        var homeLab = new Project
        {
            WorkspaceId = sideProjects.Id, Name = "Home Lab",
            Description = "Kendi sunucum ve ağ düzeni.",
            Color = "#fa541c", CreatedById = alice.Id, CreatedAt = now.AddDays(-12), UpdatedAt = now.AddDays(-3),
        };
        db.Projects.AddRange(webRedesign, mobileApp, marketingSite, homeLab);
        await db.SaveChangesAsync();

        // --- Görevler: Website Redesign ---
        var t1 = NewTask("Collect customer feedback", WorkflowStatus.Backlog, 0, TaskPriority.Low, webRedesign.Id, demo.Id, now.AddDays(-24));
        var t2 = NewTask("Competitor analysis", WorkflowStatus.Backlog, 1, TaskPriority.Medium, webRedesign.Id, alice.Id, now.AddDays(-23));
        var t3 = NewTask("Design new landing page", WorkflowStatus.Todo, 0, TaskPriority.High, webRedesign.Id, demo.Id, now.AddDays(-22), assigneeId: alice.Id, dueDate: now.Date.AddDays(5));
        var t4 = NewTask("Update brand guidelines", WorkflowStatus.Todo, 1, TaskPriority.Medium, webRedesign.Id, demo.Id, now.AddDays(-21));
        var t5 = NewTask("Implement responsive navigation", WorkflowStatus.InProgress, 0, TaskPriority.Urgent, webRedesign.Id, demo.Id, now.AddDays(-15), assigneeId: demo.Id, dueDate: now.Date.AddDays(2));
        var t6 = NewTask("Fix mobile menu overlap", WorkflowStatus.InProgress, 1, TaskPriority.High, webRedesign.Id, alice.Id, now.AddDays(-8), assigneeId: alice.Id, dueDate: now.Date.AddDays(-1));
        var t7 = NewTask("Set up CI/CD pipeline", WorkflowStatus.Done, 0, TaskPriority.Medium, webRedesign.Id, demo.Id, now.AddDays(-24));
        var t8 = NewTask("Audit existing pages", WorkflowStatus.Done, 1, TaskPriority.Low, webRedesign.Id, alice.Id, now.AddDays(-23), dueDate: now.Date.AddDays(-3));

        // --- Görevler: Mobile App ---
        var t9 = NewTask("Create app wireframes", WorkflowStatus.Todo, 0, TaskPriority.High, mobileApp.Id, demo.Id, now.AddDays(-18), assigneeId: alice.Id, dueDate: now.Date.AddDays(7));
        var t10 = NewTask("Set up React Native project", WorkflowStatus.Todo, 1, TaskPriority.Medium, mobileApp.Id, demo.Id, now.AddDays(-17));
        var t11 = NewTask("Implement login screen", WorkflowStatus.InProgress, 0, TaskPriority.Urgent, mobileApp.Id, demo.Id, now.AddDays(-6), assigneeId: demo.Id, dueDate: now.Date.AddDays(3));
        var t12 = NewTask("Push notifications", WorkflowStatus.Backlog, 0, TaskPriority.Low, mobileApp.Id, alice.Id, now.AddDays(-5));
        var t13 = NewTask("Define app architecture", WorkflowStatus.Done, 0, TaskPriority.High, mobileApp.Id, demo.Id, now.AddDays(-19));

        // --- Görevler: Marketing Site ---
        var t14 = NewTask("Write blog posts", WorkflowStatus.Todo, 0, TaskPriority.Medium, marketingSite.Id, alice.Id, now.AddDays(-9));
        var t15 = NewTask("SEO audit", WorkflowStatus.Todo, 1, TaskPriority.High, marketingSite.Id, demo.Id, now.AddDays(-8), dueDate: now.Date.AddDays(10));
        var t16 = NewTask("Social media calendar", WorkflowStatus.Backlog, 0, TaskPriority.Low, marketingSite.Id, alice.Id, now.AddDays(-7));

        // --- Görevler: Home Lab (Side Projects) ---
        var t17 = NewTask("Set up NAS backup", WorkflowStatus.Todo, 0, TaskPriority.Medium, homeLab.Id, alice.Id, now.AddDays(-4));
        var t18 = NewTask("Cable management cleanup", WorkflowStatus.Done, 0, TaskPriority.Low, homeLab.Id, alice.Id, now.AddDays(-6));

        db.Tasks.AddRange(t1, t2, t3, t4, t5, t6, t7, t8, t9, t10, t11, t12, t13, t14, t15, t16, t17, t18);
        // Görevleri kaydet: aşağıdaki TaskTag/Subtask/Dependency/Comment bağlantıları gerçek Id'leri kullanmalı.
        await db.SaveChangesAsync();

        // --- Etiket bağlantıları ---
        db.TaskTags.AddRange(
            new TaskTag { TaskItemId = t3.Id, TagId = design.Id },
            new TaskTag { TaskItemId = t4.Id, TagId = docs.Id },
            new TaskTag { TaskItemId = t5.Id, TagId = feature.Id },
            new TaskTag { TaskItemId = t6.Id, TagId = bug.Id });

        // --- Alt görevler ---
        db.Subtasks.AddRange(
            new Subtask { TaskItemId = t3.Id, Title = "Wireframes", IsCompleted = true, CreatedAt = now.AddDays(-20) },
            new Subtask { TaskItemId = t3.Id, Title = "High-fidelity mockups", IsCompleted = false, CreatedAt = now.AddDays(-19) },
            new Subtask { TaskItemId = t3.Id, Title = "Stakeholder review", IsCompleted = false, CreatedAt = now.AddDays(-18) },
            new Subtask { TaskItemId = t5.Id, Title = "Header component", IsCompleted = true, CreatedAt = now.AddDays(-10) },
            new Subtask { TaskItemId = t5.Id, Title = "Mobile drawer", IsCompleted = false, CreatedAt = now.AddDays(-9) },
            new Subtask { TaskItemId = t11.Id, Title = "Form validation", IsCompleted = true, CreatedAt = now.AddDays(-4) },
            new Subtask { TaskItemId = t11.Id, Title = "Biometric auth", IsCompleted = false, CreatedAt = now.AddDays(-3) });

        // --- Bağımlılıklar (t5, t3'ü bekler; t12, t11'i bekler) ---
        db.TaskDependencies.AddRange(
            new TaskDependency { TaskId = t5.Id, DependsOnTaskId = t3.Id, CreatedAt = now.AddDays(-14) },
            new TaskDependency { TaskId = t12.Id, DependsOnTaskId = t11.Id, CreatedAt = now.AddDays(-4) });

        // --- Yorumlar ---
        db.Comments.AddRange(
            new Comment { TaskItemId = t3.Id, AuthorId = demo.Id, Content = "Client prefers a darker hero section — reference links are in the shared doc.", CreatedAt = now.AddDays(-1) },
            new Comment { TaskItemId = t5.Id, AuthorId = alice.Id, Content = "Let's use the new breakpoint system from the design tokens.", CreatedAt = now.AddHours(-30) },
            new Comment { TaskItemId = t6.Id, AuthorId = alice.Id, Content = "Reproduced on iOS Safari 17. Working on a fix now.", CreatedAt = now.AddHours(-5) });

        // --- Aktivite geçmişi (örnek kayıtlar) ---
        db.ActivityLogs.AddRange(
            new ActivityLog { WorkspaceId = acme.Id, UserId = demo.Id, Action = ActivityAction.WorkspaceCreated, Details = "{\"name\":\"Acme Inc\"}", CreatedAt = now.AddDays(-30) },
            new ActivityLog { WorkspaceId = acme.Id, ProjectId = webRedesign.Id, UserId = demo.Id, Action = ActivityAction.ProjectCreated, Details = "{\"name\":\"Website Redesign\"}", CreatedAt = now.AddDays(-25) },
            new ActivityLog { WorkspaceId = acme.Id, ProjectId = mobileApp.Id, UserId = demo.Id, Action = ActivityAction.ProjectCreated, Details = "{\"name\":\"Mobile App\"}", CreatedAt = now.AddDays(-20) },
            new ActivityLog { WorkspaceId = acme.Id, ProjectId = marketingSite.Id, UserId = alice.Id, Action = ActivityAction.ProjectCreated, Details = "{\"name\":\"Marketing Site\"}", CreatedAt = now.AddDays(-10) },
            new ActivityLog { WorkspaceId = acme.Id, ProjectId = webRedesign.Id, TaskItemId = t5.Id, UserId = demo.Id, Action = ActivityAction.TaskCreated, Details = "{\"title\":\"Implement responsive navigation\"}", CreatedAt = now.AddDays(-15) },
            new ActivityLog { WorkspaceId = acme.Id, ProjectId = webRedesign.Id, TaskItemId = t6.Id, UserId = alice.Id, Action = ActivityAction.TaskMoved, Details = "{\"from\":\"Todo\",\"to\":\"InProgress\"}", CreatedAt = now.AddDays(-8) },
            new ActivityLog { WorkspaceId = acme.Id, ProjectId = mobileApp.Id, TaskItemId = t13.Id, UserId = demo.Id, Action = ActivityAction.TaskMoved, Details = "{\"from\":\"InProgress\",\"to\":\"Done\"}", CreatedAt = now.AddDays(-7) },
            new ActivityLog { WorkspaceId = acme.Id, ProjectId = webRedesign.Id, TaskItemId = t5.Id, UserId = alice.Id, Action = ActivityAction.CommentAdded, Details = null, CreatedAt = now.AddHours(-30) });

        await db.SaveChangesAsync();
    }

    private static TaskItem NewTask(string title, WorkflowStatus status, int orderIndex, TaskPriority priority,
        int projectId, int createdById, DateTime createdAt, int? assigneeId = null, DateTime? dueDate = null) => new()
        {
            Title = title,
            Status = status,
            OrderIndex = orderIndex,
            Priority = priority,
            ProjectId = projectId,
            CreatedById = createdById,
            AssigneeId = assigneeId,
            DueDate = dueDate,
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
        };
}