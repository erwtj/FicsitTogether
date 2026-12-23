namespace FicsitTogether.Api.Collaboration;

internal static partial class ProjectHubLogger
{
    [LoggerMessage(LogLevel.Warning, "Invalid message from connection {ConnectionId}, which will be closed")]
    public static partial void InvalidMessage(this ILogger<ProjectHub> logger, Exception exception, string connectionId);
}
