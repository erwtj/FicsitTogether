namespace FicsitTogether.Api.Infrastructure;

/// <summary>The settings from the environment variables, or from the <c>.env</c> file.</summary>
public sealed record AppSettings
{
    public required int ApiPort { get; init; }
    public required string CorsOrigin { get; init; }

    /// <summary>Uses cert.pem and cert.key from the working directory.</summary>
    public required bool Https { get; init; }
    public required string DatabaseUrl { get; init; }

    public required string Auth0Audience { get; init; }
    public required string Auth0Domain { get; init; }

    // Only used to delete accounts
    public required string Auth0ManagementClientId { get; init; }
    public required string Auth0ManagementClientSecret { get; init; }

    /// <summary>Which proxies may tell us the address of a client, see <see cref="TrustedProxies"/>.</summary>
    public required string? TrustProxy { get; init; }
    public required TimeSpan PublicRateLimitWindow { get; init; }
    public required int PublicRateLimitMaxRequests { get; init; }

    /// <summary>The Seq server that gets the logs. Without it they only go to the console.</summary>
    public required string? SeqUrl { get; init; }
    public required string? SeqApiKey { get; init; }

    public string Auth0Issuer => $"https://{Auth0Domain}/";

    public static AppSettings Read(IConfiguration configuration)
    {
        string Text(string key, string fallback) => configuration[key] is { Length: > 0 } value ? value : fallback;
        int Positive(string key, int fallback) => int.TryParse(configuration[key], out var value) && value > 0 ? value : fallback;

        return new AppSettings
        {
            ApiPort = Positive("API_PORT", 3000),
            CorsOrigin = Text("CORS_ORIGIN", "http://localhost:5173"),
            Https = configuration["HTTPS"] == "true",
            DatabaseUrl = Text("DATABASE_URL", "postgresql://postgres:postgres@localhost:5432/ficsittogether"),
            Auth0Audience = Text("AUTH0_AUDIENCE", "AUTH0-AUDIENCE"),
            Auth0Domain = Text("AUTH0_DOMAIN", "AUTH0-DOMAIN"),
            Auth0ManagementClientId = Text("AUTH0_MGMT_CLIENT_ID", "AUTH0-MGMT-CLIENT-ID"),
            Auth0ManagementClientSecret = Text("AUTH0_MGMT_CLIENT_SECRET", "AUTH0-MGMT-CLIENT-SECRET"),
            TrustProxy = configuration["TRUST_PROXY"],
            PublicRateLimitWindow = TimeSpan.FromMilliseconds(Positive("PUBLIC_RATE_LIMIT_WINDOW_MS", 60_000)),
            PublicRateLimitMaxRequests = Positive("PUBLIC_RATE_LIMIT_MAX_REQUESTS", 100),
            SeqUrl = configuration["SEQ_URL"],
            SeqApiKey = configuration["SEQ_API_KEY"],
        };
    }
}
