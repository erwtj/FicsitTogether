namespace FicsitTogether.Api.Infrastructure;

internal static partial class ExceptionHandlerLogger
{
    [LoggerMessage(LogLevel.Error, "{Method} {Path} failed for user {UserId}")]
    public static partial void UnexpectedError(this ILogger<ExceptionHandler> logger, Exception exception, string method, string? path, Guid? userId);
}
