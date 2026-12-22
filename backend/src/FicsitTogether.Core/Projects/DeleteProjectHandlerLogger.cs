using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Projects;

internal static partial class DeleteProjectHandlerLogger
{
    [LoggerMessage(LogLevel.Information, "User {UserId} deleted project {ProjectId}")]
    public static partial void ProjectDeleted(this ILogger<DeleteProjectHandler> logger, Guid userId, Guid projectId);
}
