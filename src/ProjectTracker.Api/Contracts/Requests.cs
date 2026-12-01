using System.ComponentModel.DataAnnotations;

namespace ProjectTracker.Api.Contracts;

public class UserInput
{
    [Required, StringLength(100)] public string Name { get; init; } = "";
    [Required, EmailAddress, StringLength(254)] public string Email { get; init; } = "";
    [Required, RegularExpression("^(User|Admin)$")] public string Role { get; init; } = "User";
}

public class ProjectInput
{
    [Required, StringLength(200)] public string Name { get; init; } = "";
    [StringLength(4000)] public string? Description { get; init; }
    [Range(1, int.MaxValue)] public int OwnerId { get; init; }
}

public class TaskInput
{
    [Required, StringLength(200)] public string Name { get; init; } = "";
    [Required, StringLength(4000)] public string Description { get; init; } = "";
    [Range(1, 100)] public int Weight { get; init; } = 1;
    [Range(1, int.MaxValue)] public int ProjectId { get; init; }
    [Range(1, int.MaxValue)] public int OwnerId { get; init; }
    [Range(1, int.MaxValue)] public int? ExecutorId { get; init; }
    [Range(1, int.MaxValue)] public int? ParentId { get; init; }
    public DateOnly DeadlineDate { get; init; }
}

public class TaskStatusInput
{
    [Required, RegularExpression("^(Planned|InProgress|Completed)$")]
    public string Status { get; init; } = "";
}
