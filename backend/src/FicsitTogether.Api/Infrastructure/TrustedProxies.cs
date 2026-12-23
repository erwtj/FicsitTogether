using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace FicsitTogether.Api.Infrastructure;

internal static class TrustedProxies
{
    /// <summary>
    /// Behind a proxy, every request seems to come from that proxy. This takes the real address from the X-Forwarded-For
    /// header, which the rate limit needs. Anyone can send that header, so only trust it when there really is a proxy.
    /// </summary>
    /// <param name="trustProxy">
    /// The same values as in Express: <c>true</c> for every proxy, the number of proxies, or a list of addresses and
    /// subnets that can also contain <c>loopback</c>, <c>linklocal</c> and <c>uniquelocal</c>. Nothing is trusted without a value.
    /// </param>
    public static ForwardedHeadersOptions? Parse(string? trustProxy)
    {
        if (string.IsNullOrWhiteSpace(trustProxy) || trustProxy == "false") return null;

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = null,
        };
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear(); // Without any known proxies, all of them are trusted

        if (trustProxy == "true") return options;

        if (int.TryParse(trustProxy, out var count))
        {
            if (count <= 0) return null;
            options.ForwardLimit = count;
            return options;
        }

        foreach (var entry in trustProxy.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] networks = entry switch
            {
                "loopback" => ["127.0.0.0/8", "::1/128"],
                "linklocal" => ["169.254.0.0/16", "fe80::/10"],
                "uniquelocal" => ["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fc00::/7"],
                _ => [entry],
            };

            foreach (var network in networks)
            {
                if (network.Contains('/')) options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
                else options.KnownProxies.Add(IPAddress.Parse(network));
            }
        }

        return options;
    }
}
