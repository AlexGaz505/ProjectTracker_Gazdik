using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using System.Security.Cryptography;

public record LoginInput(string Email, string Password);

public static class OperatorLogin
{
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
        });
    }

    public static void MapOperator(this WebApplication app)
    {
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapPost("/api/auth/login", Login);
        app.MapGet("/api/auth/me", (HttpContext ctx) => new { email = ctx.User.Identity!.Name }).RequireAuthorization();
        app.MapPost("/api/auth/logout", async (HttpContext ctx, LoginExit input) =>
        {
            await ctx.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization();
    }

    public record LoginExit(bool Exit);
    private static async Task<IResult> Login(LoginInput input, HttpContext ctx, IConfiguration config)
    {
        const string email = "admin@tracker.test";
        if (config["Operator:Hash"] is not string secret)
            return Results.Problem("Выполните node setup.cjs в корне проекта.", statusCode: 503);
        if (!email.Equals(input.Email, StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(input.Password))
            return Results.Unauthorized();
        var data = Convert.FromBase64String(secret);
        var hash = Rfc2898DeriveBytes.Pbkdf2(input.Password, data[..16], 600000, HashAlgorithmName.SHA256, 32);
        if (!CryptographicOperations.FixedTimeEquals(hash, data[16..])) return Results.Unauthorized();
        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, email) },
            CookieAuthenticationDefaults.AuthenticationScheme);
        await ctx.SignInAsync(new ClaimsPrincipal(identity));
        return Results.Ok(new { email });
    }
}
