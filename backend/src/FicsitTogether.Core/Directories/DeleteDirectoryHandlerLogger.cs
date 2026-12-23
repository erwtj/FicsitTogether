using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Directories;

internal static partial class DeleteDirectoryHandlerLogger
{
    [LoggerMessage(LogLevel.Information, "User {UserId} deleted directory {DirectoryId} and everything in it")]
    public static partial void DirectoryDeleted(this ILogger<DeleteDirectoryHandler> logger, Guid userId, Guid directoryId);
}
