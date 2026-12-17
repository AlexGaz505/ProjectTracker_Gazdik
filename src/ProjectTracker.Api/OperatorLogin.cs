using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using ProjectTracker.Api.Data;
using System.Security.Claims;
using System.Security.Cryptography;

public record LoginInput(string Email, string? Password);

public static class OperatorLogin
{
    private const string OperatorEmail = "admin@tracker.test";

    public static void AddOperator(this IServiceCollection services)
    {
        services.AddAuthorization();
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.Cookie.Name = "TrackerSession";
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.ExpireTimeSpan = TimeSpan.FromHours(4);
            options.Events.OnRedirectToLogin = ctx =>
            {
                ctx.Response.StatusCode = 401;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = ctx =>
            {
                ctx.Response.StatusCode = 403;
                return Task.CompletedTask;
            };
            options.Events.OnValidatePrincipal = async ctx =>
            {
                var principal = ctx.Principal!;
                if (principal.IsInRole("Admin") && principal.Identity?.Name == OperatorEmail) return;
                var services = ctx.HttpContext.RequestServices;
                if (!services.GetRequiredService<IHostEnvironment>().IsDevelopment() ||
                    !principal.IsInRole("User") ||
                    !int.TryParse(principal.FindFirst("id")?.Value, out var id) ||
                    !await services.GetRequiredService<TrackerDbContext>().Users
                        .AnyAsync(u => u.Id == id && u.Email == principal.Identity!.Name))
                    ctx.RejectPrincipal();
            };
        });
    }

    private static object Profile(ClaimsPrincipal user) => new
    {
        email = user.Identity!.Name,
        id = int.Parse(user.FindFirst("id")!.Value),
        role = user.FindFirst(ClaimTypes.Role)!.Value
    };

    public static void MapOperator(this WebApplication app)
    {
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapPost("/api/auth/login", Login);
        app.MapGet("/api/auth/me", (HttpContext ctx) => Profile(ctx.User)).RequireAuthorization();
        app.MapPost("/api/auth/logout", async (HttpContext ctx, LoginExit input) =>
        {
            await ctx.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization();
    }

    public record LoginExit(bool Exit);
    private static async Task<IResult> Login(LoginInput input, HttpContext ctx,
        IConfiguration config, TrackerDbContext db, IHostEnvironment env)
    {
        var email = input.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(email)) return Results.Unauthorized();
        var id = 0;
        var role = "User";
        if (email == OperatorEmail)
        {
            if (string.IsNullOrEmpty(input.Password)) return Results.Unauthorized();
            if (config["Operator:Hash"] is not string secret)
                return Results.Problem("Выполните node setup.cjs в корне проекта.", statusCode: 503);
            var data = Convert.FromBase64String(secret);
            var hash = Rfc2898DeriveBytes.Pbkdf2(input.Password, data[..16], 600000, HashAlgorithmName.SHA256, 32);
            if (!CryptographicOperations.FixedTimeEquals(hash, data[16..])) return Results.Unauthorized();
            role = "Admin";
        }
        else
        {
            // Учебный вход никогда не наследует административную роль из справочника.
            if (!env.IsDevelopment() || !string.IsNullOrEmpty(input.Password)) return Results.Unauthorized();
            var account = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email.ToLower() == email);
            if (account is null) return Results.Unauthorized();
            id = account.Id;
            email = account.Email;
        }
        var identity = new ClaimsIdentity(new[] {
            new Claim(ClaimTypes.Name, email), new Claim("id", id.ToString()), new Claim(ClaimTypes.Role, role)
        }, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        await ctx.SignInAsync(principal);
        return Results.Ok(Profile(principal));
    }
}
