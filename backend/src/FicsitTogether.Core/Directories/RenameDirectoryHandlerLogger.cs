using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Directories;

internal static partial class RenameDirectoryHandlerLogger
{
    [LoggerMessage(LogLevel.Information, "User {UserId} renamed directory {DirectoryId}")]
    public static partial void DirectoryRenamed(this ILogger<RenameDirectoryHandler> logger, Guid userId, Guid directoryId);
}
