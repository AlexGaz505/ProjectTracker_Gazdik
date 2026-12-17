using Microsoft.EntityFrameworkCore;
using ProjectTracker.Api.Data;
using ProjectTracker.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("TrackerDb")
    ?? throw new InvalidOperationException("Не задана ConnectionStrings:TrackerDb.");

builder.Services.AddDbContext<TrackerDbContext>(options => options.UseNpgsql(connection));
builder.Services.AddScoped<WriteTransactionFilter>();
builder.Services.AddControllers(options => options.Filters.AddService<WriteTransactionFilter>());
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddOperator();
var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapOpenApi();
app.MapOperator();
app.MapControllers().RequireAuthorization();
app.MapGet("/", () => Results.Ok(new
{
    application = "ProjectTracker API", version = "2.0",
    openApi = "/openapi/v1.json", users = "/api/users", projects = "/api/projects",
    tasks = "/api/tasks", reports = "/api/reports/projects-summary"
}));

// Приложение не создаёт, не удаляет и не мигрирует существующую БД при запуске.
app.Run();

public partial class Program { }
