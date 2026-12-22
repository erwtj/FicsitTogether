using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Projects;

internal static partial class SetProjectPublicHandlerLogger
{
    [LoggerMessage(LogLevel.Information, "User {UserId} changed the visibility of project {ProjectId}, public: {IsPublic}")]
    public static partial void ProjectVisibilityChanged(this ILogger<SetProjectPublicHandler> logger, Guid userId, Guid projectId, bool isPublic);
}
