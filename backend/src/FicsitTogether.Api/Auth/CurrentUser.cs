using FicsitTogether.Core.Abstractions;
using FicsitTogether.Database.Entities;

namespace FicsitTogether.Api.Auth;

internal sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public User User => accessor.HttpContext?.GetUser() ?? throw new InvalidOperationException("This request has no user.");
}

internal static class HttpContextUserExtensions
{
    private static readonly object Key = new();

    public static User? GetUser(this HttpContext context) => context.Items[Key] as User;

    public static void SetUser(this HttpContext context, User user) => context.Items[Key] = user;
}
