using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Projects;

internal static partial class CreateProjectHandlerLogger
{
    [LoggerMessage(LogLevel.Information, "User {UserId} created project {ProjectId} in directory {DirectoryId}")]
    public static partial void ProjectCreated(this ILogger<CreateProjectHandler> logger, Guid userId, Guid projectId, Guid directoryId);
}
