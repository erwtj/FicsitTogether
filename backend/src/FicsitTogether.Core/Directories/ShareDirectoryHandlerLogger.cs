using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Directories;

internal static partial class ShareDirectoryHandlerLogger
{
    [LoggerMessage(LogLevel.Information, "User {UserId} shared directory {DirectoryId} with user {OtherUserId}")]
    public static partial void DirectoryShared(this ILogger<ShareDirectoryHandler> logger, Guid userId, Guid directoryId, Guid otherUserId);
}
