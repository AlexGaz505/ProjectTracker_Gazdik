using System.Linq.Expressions;
using ProjectTracker.Api.Models;

namespace ProjectTracker.Api.Contracts;

public record UserDto(int Id, string Name, string Email, string Role);
public record ProjectDto(int Id, string Name, string? Description, int OwnerId,
    DateOnly CreatedDate, decimal PercentComplete, DateOnly? CompletedDate);
public record TaskDto(int Id, string Name, string Description, string Status, int Weight,
    int ProjectId, int OwnerId, int? ExecutorId, int? ParentId, DateOnly CreatedDate,
    DateOnly DeadlineDate, DateOnly? CompletedDate);

// Select использует выражения, чтобы EF Core выбирал только нужные столбцы.
public static class Dto
{
    public static readonly Expression<Func<User, UserDto>> User =
        user => new(user.Id, user.Name, user.Email, user.Role);
    public static readonly Expression<Func<Project, ProjectDto>> Project =
        project => new(project.Id, project.Name, project.Description, project.OwnerId,
            project.CreatedDate, project.PercentComplete, project.CompletedDate);
    public static readonly Expression<Func<TodoItem, TaskDto>> Task =
        task => new(task.Id, task.Name, task.Description, task.Status, task.Weight,
            task.ProjectId, task.OwnerId, task.ExecutorId, task.ParentId,
            task.CreatedDate, task.DeadlineDate, task.CompletedDate);

    public static UserDto From(User user) => new(user.Id, user.Name, user.Email, user.Role);
    public static ProjectDto From(Project project) => new(project.Id, project.Name, project.Description,
        project.OwnerId, project.CreatedDate, project.PercentComplete, project.CompletedDate);
    public static TaskDto From(TodoItem task) => new(task.Id, task.Name, task.Description, task.Status,
        task.Weight, task.ProjectId, task.OwnerId, task.ExecutorId, task.ParentId,
        task.CreatedDate, task.DeadlineDate, task.CompletedDate);
}
