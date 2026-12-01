using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ProjectTracker.Api.Models;

namespace ProjectTracker.Api.Infrastructure;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title, detail) = exception switch
        {
            DomainException domain => (400, "Нарушено правило предметной области", domain.Message),
            DbUpdateException { InnerException: PostgresException { SqlState: "23505" } } =>
                (409, "Конфликт данных", "Запись с таким уникальным значением уже существует."),
            DbUpdateException { InnerException: PostgresException { SqlState: "23503" } } =>
                (409, "Связанные данные", "Операция нарушает связь между записями."),
            DbUpdateException { InnerException: PostgresException { SqlState: "23514" or "23502" } } =>
                (400, "Неверные данные", "Нарушено ограничение базы данных."),
            PostgresException { SqlState: "40001" or "40P01" } =>
                (409, "Параллельное изменение", "Данные изменились одновременно. Повторите запрос."),
            DbUpdateException { InnerException: PostgresException { SqlState: "40001" or "40P01" } } =>
                (409, "Параллельное изменение", "Данные изменились одновременно. Повторите запрос."),
            NpgsqlException => (503, "База данных недоступна", "Проверьте PostgreSQL и строку подключения."),
            DbUpdateException { InnerException: NpgsqlException } =>
                (503, "База данных недоступна", "Проверьте PostgreSQL и строку подключения."),
            _ => (500, "Внутренняя ошибка", "Не удалось выполнить запрос. Подробности в журнале сервера.")
        };
        if (status >= 500) logger.LogError(exception, "Ошибка API: {Path}", context.Request.Path);
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status, Title = title, Detail = detail, Instance = context.Request.Path
        }, options: null, contentType: "application/problem+json", cancellationToken: ct);
        return true;
    }
}
