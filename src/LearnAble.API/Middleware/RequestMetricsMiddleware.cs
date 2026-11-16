using System.Diagnostics;
using LearnAble.BE.Services.Monitoring;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace LearnAble.BE.API.Middleware;

public sealed class RequestMetricsMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, RequestMetrics metrics)
    {
        // Polling and health probes should not influence application traffic metrics.
        if (context.Request.Path.StartsWithSegments("/health") ||
            context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerName == "Monitoring")
        {
            await next(context);
            return;
        }
        var started = Stopwatch.GetTimestamp();
        var failed = false;
        try
        {
            await next(context);
        }
        catch
        {
            failed = true;
            throw;
        }
        finally
        {
            metrics.Record(failed ? 500 : context.Response.StatusCode, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }
}
