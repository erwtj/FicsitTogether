using System.Collections.Concurrent;
using System.Security.Claims;
using System.Security.Cryptography;
using FicsitTogether.Core.Abstractions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace FicsitTogether.IntegrationTests;

/// <summary>The whole backend, with a real database. Only Auth0 is replaced.</summary>
internal sealed class TestApp(string database, params (string Key, string Value)[] settings) : WebApplicationFactory<Program>
{
    public const string Issuer = "https://auth.test/";
    public const string Audience = "https://api.test";

    private static readonly RsaSecurityKey SigningKey = new(RSA.Create(2048)) { KeyId = "test" };

    public string Database => database;

    public FakeIdentityProvider Auth0 { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing"); // Development would read the user secrets
        builder.UseSetting("ConnectionStrings:Database", database);
        builder.UseSetting("Auth0:Domain", "auth.test");
        builder.UseSetting("Auth0:Audience", Audience);
        builder.UseSetting("Cors:Origin", "https://frontend.test");
        builder.UseSetting("PublicRateLimit:MaxRequests", "100000");
        foreach (var (key, value) in settings) builder.UseSetting(key, value);

        if (settings.All(setting => setting.Key != "Seq:ServerUrl")) builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IIdentityProvider>(Auth0));
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                configuration.SigningKeys.Add(SigningKey);
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            });
        });
    }

    /// <summary>Someone who is logged in. The account is made with the first request.</summary>
    public Pioneer NewPioneer(string? username = null)
    {
        username ??= $"pioneer-{Guid.NewGuid():N}";
        return new Pioneer(this, username, Token($"auth0|{username}", username));
    }

    public static string Token(
        string subject, string? username = null, string issuer = Issuer, string audience = Audience, DateTime? expires = null, SecurityKey? key = null)
    {
        var claims = new List<Claim> { new("sub", subject) };
        if (username is not null) claims.Add(new Claim($"{Audience}/username", username));

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(claims),
            NotBefore = DateTime.UtcNow.AddHours(-2),
            Expires = expires ?? DateTime.UtcNow.AddHours(1),
            SigningCredentials = new SigningCredentials(key ?? SigningKey, SecurityAlgorithms.RsaSha256),
        });
    }
}

internal sealed class FakeIdentityProvider : IIdentityProvider
{
    public ConcurrentBag<string> Deleted { get; } = [];

    public bool IsDown { get; set; }

    public Task DeleteUserAsync(string auth0Id, CancellationToken cancellationToken)
    {
        if (IsDown) throw new HttpRequestException("Auth0 is down");
        Deleted.Add(auth0Id);
        return Task.CompletedTask;
    }
}
