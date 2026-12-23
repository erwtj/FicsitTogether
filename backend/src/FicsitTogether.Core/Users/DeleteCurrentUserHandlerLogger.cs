using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Users;

internal static partial class DeleteCurrentUserHandlerLogger
{
    [LoggerMessage(LogLevel.Information, "User {UserId} deleted their account")]
    public static partial void UserDeleted(this ILogger<DeleteCurrentUserHandler> logger, Guid userId);
}
