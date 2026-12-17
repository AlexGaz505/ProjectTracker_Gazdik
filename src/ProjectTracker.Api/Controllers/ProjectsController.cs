using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectTracker.Api.Contracts;
using ProjectTracker.Api.Data;
using ProjectTracker.Api.Models;

namespace ProjectTracker.Api.Controllers;

[ApiController]
[Route("api/projects")]
public class ProjectsController(TrackerDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ProjectDto>>> GetAll([FromQuery] string? search,
        [FromQuery] int? memberId, CancellationToken ct)
    {
        var query = db.Projects.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var value = search.Trim().ToLower();
            query = query.Where(project => project.Name.ToLower().Contains(value));
        }
        if (memberId.HasValue) query = query.Where(project => project.Members.Any(user => user.Id == memberId.Value));
        return await query.OrderBy(project => project.Id).Select(Dto.Project).ToListAsync(ct);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProjectDto>> Get(int id, CancellationToken ct)
    {
        var result = await db.Projects.AsNoTracking().Where(project => project.Id == id)
            .Select(Dto.Project).SingleOrDefaultAsync(ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<ProjectDto>> Create(ProjectInput input, CancellationToken ct)
    {
        if (!db.Admin && input.OwnerId != db.Actor) return Forbid();
        var owner = await db.Users.FindAsync([input.OwnerId], ct);
        if (owner is null) return NotFound(new ProblemDetails { Status = 404, Title = "Владелец не найден." });
        var project = new Project(input.Name, input.Description, owner, DateOnly.FromDateTime(DateTime.UtcNow));
        db.Projects.Add(project);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = project.Id }, Dto.From(project));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ProjectDto>> Update(int id, ProjectInput input, CancellationToken ct)
    {
        var project = await db.LoadProjectAsync(id, ct);
        if (project is null) return NotFound();
        if (!db.Manages(project)) return Forbid();
        if (!db.Admin && input.OwnerId != db.Actor) return Forbid();
        var owner = await db.Users.FindAsync([input.OwnerId], ct);
        if (owner is null) return NotFound(new ProblemDetails { Status = 404, Title = "Владелец не найден." });
        project.Update(input.Name, input.Description, owner);
        await db.SaveChangesAsync(ct);
        return Ok(Dto.From(project));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var project = await db.Projects.FindAsync([id], ct);
        if (project is null) return NotFound();
        if (!db.Manages(project)) return Forbid();
        if (await db.Tasks.AnyAsync(task => task.ProjectId == id, ct))
            return Conflict(new ProblemDetails { Status = 409, Title = "Сначала удалите задачи проекта." });
        db.Projects.Remove(project);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("{id:int}/members")]
    public async Task<ActionResult<List<UserDto>>> Members(int id, CancellationToken ct)
    {
        if (!await db.Projects.AnyAsync(project => project.Id == id, ct)) return NotFound();
        return await db.Projects.Where(project => project.Id == id).SelectMany(project => project.Members)
            .OrderBy(user => user.Id).Select(Dto.User).ToListAsync(ct);
    }

    [HttpPost("{id:int}/members/{userId:int}")]
    public async Task<IActionResult> AddMember(int id, int userId, CancellationToken ct)
    {
        var project = await db.LoadProjectAsync(id, ct);
        var user = await db.Users.FindAsync([userId], ct);
        if (project is null || user is null) return NotFound();
        if (!db.Manages(project)) return Forbid();
        project.AddMember(user);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}/members/{userId:int}")]
    public async Task<IActionResult> RemoveMember(int id, int userId, CancellationToken ct)
    {
        var project = await db.LoadProjectAsync(id, ct);
        if (project is null) return NotFound();
        if (!db.Manages(project)) return Forbid();
        var user = project.Members.SingleOrDefault(member => member.Id == userId);
        if (user is null) return NotFound();
        project.RemoveMember(user);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
