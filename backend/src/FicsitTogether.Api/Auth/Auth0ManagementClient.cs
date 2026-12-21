using System.Net.Http.Headers;
using System.Text.Json.Serialization;
using FicsitTogether.Api.Infrastructure;
using FicsitTogether.Core.Abstractions;

namespace FicsitTogether.Api.Auth;

/// <summary>Uses the Management API of Auth0, which needs its own token.</summary>
internal sealed class Auth0ManagementClient(HttpClient http, AppSettings settings) : IIdentityProvider
{
    public async Task DeleteUserAsync(string auth0Id, CancellationToken cancellationToken)
    {
        // Deleting an account is rare, so it is not worth it to keep the token
        var token = await GetTokenAsync(cancellationToken);

        using var request = new HttpRequestMessage(HttpMethod.Delete, $"api/v2/users/{Uri.EscapeDataString(auth0Id)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync("oauth/token", new TokenRequest(
            "client_credentials",
            settings.Auth0ManagementClientId,
            settings.Auth0ManagementClientSecret,
            $"{settings.Auth0Issuer}api/v2/"), cancellationToken);
        response.EnsureSuccessStatusCode();

        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
        return token?.AccessToken ?? throw new InvalidOperationException("Auth0 did not return a token.");
    }

    private sealed record TokenRequest(
        [property: JsonPropertyName("grant_type")] string GrantType,
        [property: JsonPropertyName("client_id")] string ClientId,
        [property: JsonPropertyName("client_secret")] string ClientSecret,
        [property: JsonPropertyName("audience")] string Audience);

    private sealed record TokenResponse([property: JsonPropertyName("access_token")] string AccessToken);
}
