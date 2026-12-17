using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectTracker.Api.Contracts;
using ProjectTracker.Api.Data;
using ProjectTracker.Api.Models;

namespace ProjectTracker.Api.Controllers;

[ApiController]
[Route("api/tasks")]
public class TasksController(TrackerDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<TaskDto>>> GetAll([FromQuery] int? projectId,
        [FromQuery] int? executorId, [FromQuery] string? status, [FromQuery] string? search,
        [FromQuery] bool? overdue, CancellationToken ct)
    {
        if (status is not null && status is not (TaskStatuses.Planned or TaskStatuses.InProgress or TaskStatuses.Completed))
            return BadRequest(new ProblemDetails { Status = 400, Title = "Неизвестный статус." });
        var query = db.Tasks.AsNoTracking();
        if (projectId.HasValue) query = query.Where(task => task.ProjectId == projectId.Value);
        if (executorId.HasValue) query = query.Where(task => task.ExecutorId == executorId.Value);
        if (status is not null) query = query.Where(task => task.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var value = search.Trim().ToLower();
            query = query.Where(task => task.Name.ToLower().Contains(value));
        }
        if (overdue.HasValue)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            query = overdue.Value
                ? query.Where(task => task.Status != TaskStatuses.Completed && task.DeadlineDate < today)
                : query.Where(task => task.Status == TaskStatuses.Completed || task.DeadlineDate >= today);
        }
        return await query.OrderBy(task => task.Id).Select(Dto.Task).ToListAsync(ct);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TaskDto>> Get(int id, CancellationToken ct)
    {
        var result = await db.Tasks.AsNoTracking().Where(task => task.Id == id).Select(Dto.Task).SingleOrDefaultAsync(ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<TaskDto>> Create(TaskInput input, CancellationToken ct)
    {
        var project = await db.LoadProjectAsync(input.ProjectId, ct);
        if (project is null) return Missing("Проект не найден.");
        if (!db.Manages(project)) return Forbid();
        var owner = await db.Users.FindAsync([input.OwnerId], ct);
        var executor = input.ExecutorId.HasValue ? await db.Users.FindAsync([input.ExecutorId.Value], ct) : null;
        var parent = input.ParentId.HasValue ? await db.Tasks.FindAsync([input.ParentId.Value], ct) : null;
        if (owner is null || (input.ExecutorId.HasValue && executor is null)) return Missing("Пользователь не найден.");
        if (input.ParentId.HasValue && parent is null) return Missing("Родительская задача не найдена.");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var task = new TodoItem(project, input.Name, input.Description, input.Weight, owner,
            executor, input.DeadlineDate, parent, today);
        project.Tasks.Add(task);
        db.Tasks.Add(task);
        project.RefreshProgress(today);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = task.Id }, Dto.From(task));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TaskDto>> Update(int id, TaskInput input, CancellationToken ct)
    {
        var task = await db.Tasks.FindAsync([id], ct);
        if (task is null) return NotFound();
        if (task.ProjectId != input.ProjectId)
            return BadRequest(new ProblemDetails { Status = 400, Title = "Перенос задачи в другой проект не поддерживается.",
                Detail = "Создайте задачу в нужном проекте; это сохраняет корректность участников и иерархии." });
        var project = (await db.LoadProjectAsync(task.ProjectId, ct))!;
        if (!db.Manages(project)) return Forbid();
        var owner = await db.Users.FindAsync([input.OwnerId], ct);
        var executor = input.ExecutorId.HasValue ? await db.Users.FindAsync([input.ExecutorId.Value], ct) : null;
        var parent = input.ParentId.HasValue ? await db.Tasks.FindAsync([input.ParentId.Value], ct) : null;
        if (owner is null || (input.ExecutorId.HasValue && executor is null)) return Missing("Пользователь не найден.");
        if (input.ParentId.HasValue && parent is null) return Missing("Родительская задача не найдена.");
        task.Update(input.Name, input.Description, input.Weight, owner, executor, input.DeadlineDate, parent);
        project.RefreshProgress(DateOnly.FromDateTime(DateTime.UtcNow));
        await db.SaveChangesAsync(ct);
        return Ok(Dto.From(task));
    }

    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<TaskDto>> ChangeStatus(int id, TaskStatusInput input, CancellationToken ct)
    {
        var task = await db.Tasks.FindAsync([id], ct);
        if (task is null) return NotFound();
        var project = (await db.LoadProjectAsync(task.ProjectId, ct))!;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (!db.Manages(project) && task.ExecutorId != db.Actor) return Forbid();
        if (input.Status != task.Status)
        {
            if (input.Status == TaskStatuses.InProgress && task.Status == TaskStatuses.Planned) task.Start();
            else if (input.Status == TaskStatuses.Completed) task.Complete(today);
            else if (input.Status == TaskStatuses.InProgress && task.Status == TaskStatuses.Completed) task.Reopen();
            else throw new DomainException("Разрешено: Planned -> InProgress -> Completed; Completed -> InProgress.");
        }
        project.RefreshProgress(today);
        await db.SaveChangesAsync(ct);
        return Ok(Dto.From(task));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var task = await db.Tasks.FindAsync([id], ct);
        if (task is null) return NotFound();
        var project = (await db.LoadProjectAsync(task.ProjectId, ct))!;
        if (!db.Manages(project)) return Forbid();
        if (project.Tasks.Any(child => child.ParentId == id))
            return Conflict(new ProblemDetails { Status = 409, Title = "Сначала удалите или отвяжите подзадачи." });
        project.Tasks.Remove(task);
        db.Tasks.Remove(task);
        project.RefreshProgress(DateOnly.FromDateTime(DateTime.UtcNow));
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private NotFoundObjectResult Missing(string message) => NotFound(new ProblemDetails { Status = 404, Title = message });
}
