using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectTracker.Api.Contracts;
using ProjectTracker.Api.Data;
using ProjectTracker.Api.Models;

namespace ProjectTracker.Api.Controllers;

[ApiController]
[Route("api/users")]
public class UsersController(TrackerDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<UserDto>>> GetAll([FromQuery] string? search, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking();
        if (!db.Admin) return Ok(await query.OrderBy(u => u.Name).Select(u => new { u.Id, u.Name }).ToListAsync(ct));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var value = search.Trim().ToLower();
            query = query.Where(user => user.Name.ToLower().Contains(value) || user.Email.Contains(value));
        }
        return await query.OrderBy(user => user.Id).Select(Dto.User).ToListAsync(ct);
    }

    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserDto>> Get(int id, CancellationToken ct)
    {
        var result = await db.Users.AsNoTracking().Where(user => user.Id == id).Select(Dto.User).SingleOrDefaultAsync(ct);
        return result is null ? NotFound() : Ok(result);
    }

    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(UserInput input, CancellationToken ct)
    {
        var user = new User(input.Name, input.Email, input.Role);
        if (await db.Users.AnyAsync(existing => existing.Email == user.Email, ct))
            return Conflict(new ProblemDetails { Status = 409, Title = "Email уже используется." });
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = user.Id }, Dto.From(user));
    }

    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserDto>> Update(int id, UserInput input, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([id], ct);
        if (user is null) return NotFound();
        user.Update(input.Name, input.Email, input.Role);
        if (await db.Users.AnyAsync(existing => existing.Id != id && existing.Email == user.Email, ct))
            return Conflict(new ProblemDetails { Status = 409, Title = "Email уже используется." });
        await db.SaveChangesAsync(ct);
        return Ok(Dto.From(user));
    }

    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([id], ct);
        if (user is null) return NotFound();
        if (await db.Projects.AnyAsync(project => project.OwnerId == id, ct) ||
            await db.Tasks.AnyAsync(task => task.OwnerId == id || task.ExecutorId == id, ct))
            return Conflict(new ProblemDetails { Status = 409, Title = "Пользователь связан с проектами или задачами.",
                Detail = "Сначала измените владельца проектов, создателя и исполнителя задач." });
        if (id == db.Actor) return BadRequest(new ProblemDetails {Title = "Нельзя удалить свою учётную запись."});
        db.Users.Remove(user);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
