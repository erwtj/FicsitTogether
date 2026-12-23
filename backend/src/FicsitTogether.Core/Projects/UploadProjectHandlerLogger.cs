using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Projects;

internal static partial class UploadProjectHandlerLogger
{
    [LoggerMessage(LogLevel.Information, "User {UserId} uploaded project {ProjectId} to directory {DirectoryId}, with {Nodes} nodes and {Edges} edges")]
    public static partial void ProjectUploaded(this ILogger<UploadProjectHandler> logger, Guid userId, Guid projectId, Guid directoryId, int nodes, int edges);
}
