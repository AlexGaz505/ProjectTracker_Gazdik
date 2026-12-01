using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using ProjectTracker.Api.Data;

namespace ProjectTracker.Api.Infrastructure;

// Фиксация до отправки ответа: задача и процент проекта изменяются атомарно.
public sealed class WriteTransactionFilter(TrackerDbContext db) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (HttpMethods.IsGet(context.HttpContext.Request.Method)) { await next(); return; }
        var ct = context.HttpContext.RequestAborted;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var executed = await next();
        var status = (executed.Result as IStatusCodeActionResult)?.StatusCode ?? 200;
        if (executed.Exception is null && status < 400)
            await transaction.CommitAsync(ct);
        else
            await transaction.RollbackAsync(ct);
    }
}
