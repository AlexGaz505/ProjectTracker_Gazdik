using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectTracker.Api.Data;
using ProjectTracker.Api.Models;

namespace ProjectTracker.Api.Controllers;

[ApiController]
[Route("api/reports")]
public class ReportsController(TrackerDbContext db) : ControllerBase
{
    // 1. Projects + users + tasks + users_projects.
    [HttpGet("projects-summary")]
    public async Task<IActionResult> ProjectSummary(CancellationToken ct) => Ok(await db.Projects.AsNoTracking()
        .OrderBy(project => project.Id)
        .Select(project => new
        {
            ProjectId = project.Id, ProjectName = project.Name,
            OwnerName = project.Owner.Name, MemberCount = project.Members.Count,
            TaskCount = project.Tasks.Count,
            CompletedTaskCount = project.Tasks.Count(task => task.Status == TaskStatuses.Completed),
            TotalWeight = project.Tasks.Sum(task => (long)task.Weight),
            project.PercentComplete, project.CompletedDate
        }).ToListAsync(ct));

    // 2. Tasks + projects + users (два разных назначения связи users).
    [HttpGet("tasks-details")]
    public async Task<IActionResult> TaskDetails([FromQuery] int? projectId, CancellationToken ct)
    {
        var query = db.Tasks.AsNoTracking();
        if (projectId.HasValue) query = query.Where(task => task.ProjectId == projectId.Value);
        return Ok(await query.OrderBy(task => task.Id).Select(task => new
        {
            TaskId = task.Id, TaskName = task.Name, ProjectName = task.Project.Name,
            OwnerName = task.Owner.Name, ExecutorName = task.Executor == null ? null : task.Executor.Name,
            task.Status, task.Weight, task.DeadlineDate,
            ParentName = task.Parent == null ? null : task.Parent.Name
        }).ToListAsync(ct));
    }

    // 3. Projects + users_projects + users + tasks, в том числе участники без задач.
    [HttpGet("project-members")]
    public async Task<IActionResult> ProjectMembers([FromQuery] int? projectId, CancellationToken ct)
    {
        var query = db.Projects.AsNoTracking();
        if (projectId.HasValue) query = query.Where(project => project.Id == projectId.Value);
        return Ok(await query.SelectMany(project => project.Members.Select(user => new
        {
            ProjectId = project.Id, ProjectName = project.Name,
            UserId = user.Id, UserName = user.Name, IsOwner = project.OwnerId == user.Id,
            AssignedTaskCount = project.Tasks.Count(task => task.ExecutorId == user.Id),
            OpenTaskCount = project.Tasks.Count(task => task.ExecutorId == user.Id && task.Status != TaskStatuses.Completed)
        })).OrderBy(item => item.ProjectId).ThenBy(item => item.UserId).ToListAsync(ct));
    }

    // 4. Tasks + projects + users, Where выбирает незавершённые просроченные задачи.
    [HttpGet("overdue-tasks")]
    public async Task<IActionResult> OverdueTasks([FromQuery] DateOnly? asOf, CancellationToken ct)
    {
        var today = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = await db.Tasks.AsNoTracking()
            .Where(task => task.Status != TaskStatuses.Completed && task.DeadlineDate < today)
            .OrderBy(task => task.DeadlineDate).ThenBy(task => task.Id)
            .Select(task => new
            {
                TaskId = task.Id, TaskName = task.Name, task.ProjectId, ProjectName = task.Project.Name,
                ExecutorName = task.Executor == null ? null : task.Executor.Name, task.DeadlineDate
            }).ToListAsync(ct);
        return Ok(rows.Select(row => new
        {
            row.TaskId, row.TaskName, row.ProjectId, row.ProjectName, row.ExecutorName, row.DeadlineDate,
            DaysOverdue = today.DayNumber - row.DeadlineDate.DayNumber
        }));
    }

    // 5. Явный self JOIN task с task и JOIN projects: родитель + подзадача + проект.
    [HttpGet("task-hierarchy")]
    public async Task<IActionResult> TaskHierarchy([FromQuery] int? projectId, CancellationToken ct)
    {
        var query = from child in db.Tasks.AsNoTracking()
                    join parent in db.Tasks.AsNoTracking() on child.ParentId equals (int?)parent.Id
                    join project in db.Projects.AsNoTracking() on child.ProjectId equals project.Id
                    select new
                    {
                        ProjectId = project.Id, ProjectName = project.Name,
                        ParentId = parent.Id, ParentName = parent.Name,
                        ChildId = child.Id, ChildName = child.Name, ChildStatus = child.Status
                    };
        if (projectId.HasValue) query = query.Where(row => row.ProjectId == projectId.Value);
        return Ok(await query.OrderBy(row => row.ProjectId).ThenBy(row => row.ParentId)
            .ThenBy(row => row.ChildId).ToListAsync(ct));
    }
}
