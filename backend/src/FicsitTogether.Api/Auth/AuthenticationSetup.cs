using FicsitTogether.Api.Collaboration;
using FicsitTogether.Api.Infrastructure;
using FicsitTogether.Core.Abstractions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace FicsitTogether.Api.Auth;

internal static class AuthenticationSetup
{
    public static IServiceCollection AddAuth0(this IServiceCollection services, AppSettings settings)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.Authority = settings.Auth0Issuer;
            options.MapInboundClaims = false; // Keep "sub" instead of a name from the time of SOAP
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = settings.Auth0Issuer,
                ValidAudience = settings.Auth0Audience,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                ClockSkew = TimeSpan.FromSeconds(5),
            };
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    // A browser can't add headers to a WebSocket, so SignalR has to put the token in the URL
                    if (context.HttpContext.Request.Path.StartsWithSegments(ProjectHub.Path))
                        context.Token = context.Request.Query["access_token"];
                    return Task.CompletedTask;
                },
                OnChallenge = async context =>
                {
                    context.HandleResponse(); // Only to add a body, like all other errors have
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.Headers.WWWAuthenticate = JwtBearerDefaults.AuthenticationScheme;
                    await context.Response.WriteAsJsonAsync(new MessageResponse("Unauthorized"));
                },
            };
        });

        services.AddAuthorizationBuilder()
            // For everything that does not say something else, also routes that don't exist
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(ProjectAccessRequirement.Policy, policy => policy
                .RequireAuthenticatedUser()
                .AddRequirements(new ProjectAccessRequirement()));
        services.AddScoped<IAuthorizationHandler, ProjectAccessHandler>();

        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddHttpClient<IIdentityProvider, Auth0ManagementClient>(client => client.BaseAddress = new Uri(settings.Auth0Issuer));
        return services;
    }
}
