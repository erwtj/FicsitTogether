using FicsitTogether.Api.Collaboration;
using FicsitTogether.Api.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace FicsitTogether.Api.Auth;

internal static class Auth0JwtBearer
{
    /// <summary>Accepts the tokens that Auth0 makes for our API.</summary>
    public static void UseAuth0(this JwtBearerOptions options, IConfigurationSection auth0)
    {
        var issuer = $"https://{auth0.GetRequiredSection("Domain").Value}/";

        options.Authority = issuer;
        options.MapInboundClaims = false; // Keep "sub" instead of a name from the time of SOAP
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidAudience = auth0.GetRequiredSection("Audience").Value,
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
    }
}
