namespace FicsitTogether.Api.Infrastructure;

internal static partial class TimingMiddlewareLogger
{
    [LoggerMessage(LogLevel.Information, "{Method} {Path} → {Status} in {Time:F1}ms")]
    public static partial void RequestHandled(this ILogger<TimingMiddleware> logger, string method, string? path, int status, double time);
}
