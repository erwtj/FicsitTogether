using FicsitTogether.Api.Infrastructure;
using FicsitTogether.Core.Users;
using FicsitTogether.Database.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Memory;

namespace FicsitTogether.Api.Auth;

/// <summary>Finds the user that belongs to the token, and creates it the first time someone logs in.</summary>
internal sealed class CurrentUserMiddleware(
    RequestDelegate next,
    IMemoryCache cache,
    IConfiguration configuration,
    ILogger<CurrentUserMiddleware> logger)
{
    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(1);

    /// <summary>Auth0 only allows custom claims with a URL in front of them, for which we use the audience.</summary>
    private readonly string _usernameClaim = configuration["Auth0:Audience"]!.TrimEnd('/') + "/username";

    public async Task InvokeAsync(HttpContext context, ISender sender)
    {
        var needsUser = context.GetEndpoint() is { } endpoint && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null;
        if (needsUser && context.User.FindFirst("sub")?.Value is { } auth0Id)
        {
            try
            {
                context.SetUser(await GetUserAsync(context, sender, auth0Id));
            }
            catch (Exception exception) when (!context.RequestAborted.IsCancellationRequested)
            {
                logger.UserLookupFailed(exception);
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                await context.Response.WriteAsJsonAsync(new ErrorResponse("Failed to attach user"));
                return;
            }
        }

        using var scope = context.GetUser() is { } user ? logger.BeginUserScope(user.Id) : null;
        await next(context);
    }

    private async Task<User> GetUserAsync(HttpContext context, ISender sender, string auth0Id)
    {
        var key = (nameof(CurrentUserMiddleware), auth0Id);
        if (cache.TryGetValue(key, out User? cached)) return cached!;

        var username = context.User.FindFirst(_usernameClaim)?.Value;
        var user = await sender.Send(new GetOrCreateUserCommand(auth0Id, username), context.RequestAborted);
        return cache.Set(key, user, CacheTime);
    }
}
