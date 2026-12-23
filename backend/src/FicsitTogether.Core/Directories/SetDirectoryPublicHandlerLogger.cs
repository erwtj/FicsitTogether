using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Directories;

internal static partial class SetDirectoryPublicHandlerLogger
{
    [LoggerMessage(LogLevel.Information, "User {UserId} changed the visibility of directory {DirectoryId}, public: {IsPublic}")]
    public static partial void DirectoryVisibilityChanged(this ILogger<SetDirectoryPublicHandler> logger, Guid userId, Guid directoryId, bool isPublic);
}
