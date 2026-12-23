using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Directories;

internal static partial class CreateDirectoryHandlerLogger
{
    [LoggerMessage(LogLevel.Information, "User {UserId} created directory {DirectoryId} in directory {ParentDirectoryId}")]
    public static partial void DirectoryCreated(this ILogger<CreateDirectoryHandler> logger, Guid userId, Guid directoryId, Guid parentDirectoryId);
}
