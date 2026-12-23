using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Users;

internal static partial class GetOrCreateUserHandlerLogger
{
    [LoggerMessage(LogLevel.Information, "User {UserId} logged in for the first time")]
    public static partial void UserCreated(this ILogger<GetOrCreateUserHandler> logger, Guid userId);
}
