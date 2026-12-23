namespace FicsitTogether.Api.Collaboration;

internal static partial class SaveOnShutdownLogger
{
    [LoggerMessage(LogLevel.Information, "Stopping, saving open projects")]
    public static partial void Stopping(this ILogger<SaveOnShutdown> logger);
}
