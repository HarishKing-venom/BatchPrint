using BatchPrint.Web.Worker;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BatchPrint.Web.Controllers;

/// <summary>
/// Runs before every action. The first request after an app start does restart recovery and loads
/// the open run into memory; later requests return immediately.
/// </summary>
public sealed class EnsureActiveRunLoadedFilter(ActiveRunState state) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        await state.EnsureLoadedAsync(context.HttpContext.RequestAborted);
        await next();
    }
}
