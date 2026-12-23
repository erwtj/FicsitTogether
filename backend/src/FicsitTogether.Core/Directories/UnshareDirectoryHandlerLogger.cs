using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Directories;

internal static partial class UnshareDirectoryHandlerLogger
{
    [LoggerMessage(LogLevel.Information, "User {UserId} stopped sharing directory {DirectoryId} with user {OtherUserId}")]
    public static partial void DirectoryUnshared(this ILogger<UnshareDirectoryHandler> logger, Guid userId, Guid directoryId, Guid otherUserId);

    [LoggerMessage(LogLevel.Information, "User {UserId} left directory {DirectoryId}")]
    public static partial void DirectoryLeft(this ILogger<UnshareDirectoryHandler> logger, Guid userId, Guid directoryId);
}
