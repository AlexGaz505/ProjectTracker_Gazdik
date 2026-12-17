using Microsoft.EntityFrameworkCore;
using ProjectTracker.Api.Models;

namespace ProjectTracker.Api.Data;

public class TrackerDbContext(DbContextOptions<TrackerDbContext> options, IHttpContextAccessor accessor) : DbContext(options)
{
    public bool Admin => accessor.HttpContext?.User.IsInRole("Admin") == true;
    public int Actor => int.TryParse(accessor.HttpContext?.User.FindFirst("id")?.Value, out var id) ? id : 0;
    public bool Manages(Project project) => Admin || project.OwnerId == Actor;

    public DbSet<User> Users => Set<User>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<TodoItem> Tasks => Set<TodoItem>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var users = model.Entity<User>();
        users.ToTable("users");
        users.HasKey(user => user.Id);
        users.Property(user => user.Id).HasColumnName("user_id");
        users.Property(user => user.Name).HasColumnName("name");
        users.Property(user => user.Email).HasColumnName("email");
        users.Property(user => user.Role).HasColumnName("role");
        users.HasIndex(user => user.Email).IsUnique();

        var projects = model.Entity<Project>();
        projects.HasQueryFilter(p => Admin || p.Members.Any(m => m.Id == Actor));
        projects.ToTable("projects");
        projects.HasKey(project => project.Id);
        projects.Property(project => project.Id).HasColumnName("project_id");
        projects.Property(project => project.Name).HasColumnName("name");
        projects.Property(project => project.Description).HasColumnName("description");
        projects.Property(project => project.OwnerId).HasColumnName("owner_id");
        projects.Property(project => project.CreatedDate).HasColumnName("created_date");
        projects.Property(project => project.PercentComplete).HasColumnName("percent_complete").HasPrecision(5, 2);
        projects.Property(project => project.CompletedDate).HasColumnName("completed_date");
        projects.HasOne(project => project.Owner).WithMany().HasForeignKey(project => project.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);
        projects.HasMany(project => project.Members).WithMany(user => user.Projects)
            .UsingEntity<Dictionary<string, object>>("users_projects",
                right => right.HasOne<User>().WithMany().HasForeignKey("user_id").OnDelete(DeleteBehavior.Cascade),
                left => left.HasOne<Project>().WithMany().HasForeignKey("project_id").OnDelete(DeleteBehavior.Cascade),
                join => { join.ToTable("users_projects"); join.HasKey("user_id", "project_id"); });

        var tasks = model.Entity<TodoItem>();
        tasks.HasQueryFilter(t => Admin || t.Project.Members.Any(m => m.Id == Actor));
        tasks.ToTable("task");
        tasks.HasKey(task => task.Id);
        tasks.Property(task => task.Id).HasColumnName("task_id");
        tasks.Property(task => task.Name).HasColumnName("name");
        tasks.Property(task => task.Description).HasColumnName("description");
        tasks.Property(task => task.Status).HasColumnName("status");
        tasks.Property(task => task.Weight).HasColumnName("weight");
        tasks.Property(task => task.ParentId).HasColumnName("parent_id");
        tasks.Property(task => task.ProjectId).HasColumnName("project_id");
        tasks.Property(task => task.OwnerId).HasColumnName("owner_id");
        tasks.Property(task => task.ExecutorId).HasColumnName("executor_id");
        tasks.Property(task => task.CreatedDate).HasColumnName("created_date");
        tasks.Property(task => task.DeadlineDate).HasColumnName("deadline_date");
        tasks.Property(task => task.CompletedDate).HasColumnName("completed_date");
        tasks.HasOne(task => task.Project).WithMany(project => project.Tasks).HasForeignKey(task => task.ProjectId)
            .OnDelete(DeleteBehavior.Restrict);
        tasks.HasOne(task => task.Owner).WithMany().HasForeignKey(task => task.OwnerId).OnDelete(DeleteBehavior.Restrict);
        tasks.HasOne(task => task.Executor).WithMany().HasForeignKey(task => task.ExecutorId).OnDelete(DeleteBehavior.Restrict);
        tasks.HasOne(task => task.Parent).WithMany(task => task.Children).HasForeignKey(task => task.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    // Полный граф нужен бизнес-методам для проверки участников и цепочки родителей.
    public Task<Project?> LoadProjectAsync(int id, CancellationToken ct) => Projects
        .Include(project => project.Members).Include(project => project.Owner)
        .Include(project => project.Tasks).AsSplitQuery().SingleOrDefaultAsync(project => project.Id == id, ct);
}
