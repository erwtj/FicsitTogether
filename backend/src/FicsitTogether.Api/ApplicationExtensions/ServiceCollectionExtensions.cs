using FicsitTogether.Api.Auth;
using FicsitTogether.Api.Collaboration;
using FicsitTogether.Api.Endpoints;
using FicsitTogether.Api.Infrastructure;
using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.ApplicationExtensions;
using FicsitTogether.Core.Collaboration;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace FicsitTogether.Api.ApplicationExtensions;

public static class ServiceCollectionExtensions
{
    /// <summary>A full chart is a few megabytes at most, but Yjs also remembers what was deleted.</summary>
    private const long MaxMessageSize = 32 * 1024 * 1024;

    /// <summary>Cloudflare closes connections that are silent for 100 seconds.</summary>
    private static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(30);

    /// <summary>Adds everything of the API: the web server, logging, authentication, the endpoints and the hub.</summary>
    public static IServiceCollection AddFicsitTogetherApi(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = AppSettings.Read(configuration);

        return services
            .AddSingleton(settings)
            .Configure<KestrelServerOptions>(options => options.Listen(settings))
            .AddSeq(settings)
            .AddAuth0(settings)
            .AddHttp(settings)
            .AddCollaboration()
            .AddDependencies(configuration);
    }

    private static IServiceCollection AddSeq(this IServiceCollection services, AppSettings settings) =>
        string.IsNullOrEmpty(settings.SeqUrl)
            ? services
            : services.AddLogging(logging => logging.AddSeq(settings.SeqUrl, settings.SeqApiKey));

    private static IServiceCollection AddAuth0(this IServiceCollection services, AppSettings settings)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options => options.UseAuth0(settings));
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

    private static IServiceCollection AddHttp(this IServiceCollection services, AppSettings settings)
    {
        services.AddEndpoints();
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true); // So ExceptionHandler can add a body
        services.AddExceptionHandler<ExceptionHandler>();
        services.AddRateLimiter(options => options.AddPublicPolicy(settings));
        services.AddCors(options => options.AddDefaultPolicy(policy => policy
            .WithOrigins(settings.CorsOrigin)
            .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")
            .WithHeaders("Content-Type", "Authorization")
            .AllowCredentials()));
        return services;
    }

    private static IServiceCollection AddCollaboration(this IServiceCollection services)
    {
        services.AddSignalR(options =>
            {
                options.MaximumReceiveMessageSize = MaxMessageSize;
                // These pings come from a timer in the page, and browsers pause those in background tabs. The WebSocket pings
                // below are answered by the browser itself, so they decide whether someone is still there
                options.ClientTimeoutInterval = TimeSpan.FromDays(1);
            })
            .AddMessagePackProtocol();

        services.Configure<WebSocketOptions>(options =>
        {
            options.KeepAliveInterval = PingInterval;
            options.KeepAliveTimeout = PingInterval;
        });

        services.AddSingleton<IProjectBroadcaster, SignalRBroadcaster>();
        services.AddHostedService<SaveOnShutdown>();
        services.Configure<HostOptions>(options => options.ShutdownTimeout = SaveOnShutdown.Timeout);
        return services;
    }

    /// <summary>The other projects of this solution that the API uses. Those add their own dependencies.</summary>
    private static IServiceCollection AddDependencies(this IServiceCollection services, IConfiguration configuration) =>
        services.AddFicsitTogetherCore(configuration);
}
