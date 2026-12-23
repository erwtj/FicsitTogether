using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace FicsitTogether.Api.Infrastructure;

/// <summary>Limits how often someone without an account can ask for something, per address.</summary>
internal static class PublicRateLimit
{
    public const string Policy = "public";

    public static void AddPublicPolicy(this RateLimiterOptions options, IConfigurationSection limits)
    {
        var maxRequests = limits.GetValue<int>("MaxRequests");
        var window = limits.GetValue<TimeSpan>("Window");

        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy(Policy, context => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = maxRequests,
                Window = window,
            }));
        options.OnRejected = async (rejected, cancellationToken) =>
        {
            var response = rejected.HttpContext.Response;
            if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);

            await response.WriteAsJsonAsync(new MessageResponse("Too many requests. Please try again shortly."), cancellationToken);
        };
    }
}
