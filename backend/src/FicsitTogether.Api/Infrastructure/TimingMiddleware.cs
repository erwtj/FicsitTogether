using System.Diagnostics;

namespace FicsitTogether.Api.Infrastructure;

/// <summary>Logs how long every request takes. Without the query, which contains the token of a WebSocket.</summary>
internal sealed class TimingMiddleware(RequestDelegate next, ILogger<TimingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var start = Stopwatch.GetTimestamp();
        context.Response.OnCompleted(() =>
        {
            logger.LogInformation("{Method} {Path} → {Status} in {Time:F1}ms",
                context.Request.Method, context.Request.Path, context.Response.StatusCode, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            return Task.CompletedTask;
        });
        await next(context);
    }
}
