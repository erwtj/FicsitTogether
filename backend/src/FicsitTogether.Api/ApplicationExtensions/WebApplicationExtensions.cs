using FicsitTogether.Api.Auth;
using FicsitTogether.Api.Collaboration;
using FicsitTogether.Api.Endpoints;
using FicsitTogether.Api.Infrastructure;
using FicsitTogether.Core.ApplicationExtensions;
using Microsoft.AspNetCore.Http.Connections;

namespace FicsitTogether.Api.ApplicationExtensions;

public static class WebApplicationExtensions
{
    /// <summary>Adds the middleware and the routes, and prepares the projects that the API uses, like the database.</summary>
    public static async Task UseFicsitTogetherApiAsync(this WebApplication app)
    {
        var settings = app.Services.GetRequiredService<AppSettings>();

        if (TrustedProxies.Parse(settings.TrustProxy) is { } forwardedHeaders) app.UseForwardedHeaders(forwardedHeaders);
        if (app.Environment.IsDevelopment()) app.UseMiddleware<TimingMiddleware>();
        app.UseCors();
        app.UseExceptionHandler(_ => { });
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseMiddleware<CurrentUserMiddleware>();
        app.UseAuthorization();

        app.MapEndpoints();
        app.MapHub<ProjectHub>(ProjectHub.Path, options => options.Transports = HttpTransportType.WebSockets);

        await app.UseDependenciesAsync();
    }

    private static Task UseDependenciesAsync(this WebApplication app) => app.Services.UseFicsitTogetherCoreAsync();
}
