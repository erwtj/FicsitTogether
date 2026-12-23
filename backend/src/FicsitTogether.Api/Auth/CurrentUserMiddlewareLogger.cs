namespace FicsitTogether.Api.Auth;

internal static partial class CurrentUserMiddlewareLogger
{
    private static readonly Func<ILogger, Guid, IDisposable?> UserScope = LoggerMessage.DefineScope<Guid>("User {UserId}");

    [LoggerMessage(LogLevel.Error, "Could not find or create the user")]
    public static partial void UserLookupFailed(this ILogger<CurrentUserMiddleware> logger, Exception exception);

    /// <summary>Adds the user to every event until the result is disposed, also to those of other classes.</summary>
    public static IDisposable? BeginUserScope(this ILogger<CurrentUserMiddleware> logger, Guid userId) => UserScope(logger, userId);
}
