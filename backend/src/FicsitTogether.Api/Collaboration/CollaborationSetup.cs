using FicsitTogether.Core.Collaboration;
using Microsoft.AspNetCore.Http.Connections;

namespace FicsitTogether.Api.Collaboration;

internal static class CollaborationSetup
{
    /// <summary>A full chart is a few megabytes at most, but Yjs also remembers what was deleted.</summary>
    private const long MaxMessageSize = 32 * 1024 * 1024;

    /// <summary>Cloudflare closes connections that are silent for 100 seconds.</summary>
    private static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(30);

    public static IServiceCollection AddCollaboration(this IServiceCollection services)
    {
        services.AddSignalR(options =>
            {
                options.MaximumReceiveMessageSize = MaxMessageSize;
                // These pings come from a timer in the page, and browsers pause those in background tabs. The WebSocket pings
                // below are answered by the browser itself, so they decide whether someone is still there
                options.ClientTimeoutInterval = TimeSpan.FromDays(1);
            })
            .AddMessagePackProtocol();

        services.Configure<Microsoft.AspNetCore.Builder.WebSocketOptions>(options =>
        {
            options.KeepAliveInterval = PingInterval;
            options.KeepAliveTimeout = PingInterval;
        });

        services.AddSingleton<IProjectBroadcaster, SignalRBroadcaster>();
        services.AddHostedService<SaveOnShutdown>();
        services.Configure<HostOptions>(options => options.ShutdownTimeout = SaveOnShutdown.Timeout);
        return services;
    }

    public static void MapCollaboration(this IEndpointRouteBuilder routes) =>
        routes.MapHub<ProjectHub>(ProjectHub.Path, options => options.Transports = HttpTransportType.WebSockets);
}
