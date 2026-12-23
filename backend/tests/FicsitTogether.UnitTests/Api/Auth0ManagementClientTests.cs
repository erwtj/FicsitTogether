using System.Net;
using System.Text.Json;
using FicsitTogether.Api.Auth;
using Microsoft.Extensions.Configuration;

namespace FicsitTogether.UnitTests.Api;

public class Auth0ManagementClientTests
{
    private sealed class FakeAuth0(HttpStatusCode deleteStatus) : HttpMessageHandler
    {
        public List<(string Method, string Url, string? Token, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.Method.Method, request.RequestUri!.AbsoluteUri, request.Headers.Authorization?.ToString(), body));
            return request.Method == HttpMethod.Delete
                ? new HttpResponseMessage(deleteStatus)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"access_token": "management-token"}""") };
        }
    }

    private static Task DeleteAsync(FakeAuth0 auth0)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            [new("Auth0:ManagementClientId", "client"), new("Auth0:ManagementClientSecret", "secret")]).Build();
        var http = new HttpClient(auth0) { BaseAddress = new Uri("https://auth.test/") };
        return new Auth0ManagementClient(http, configuration).DeleteUserAsync("auth0|123", CancellationToken.None);
    }

    [Test]
    public async Task It_gets_a_token_and_deletes_the_user()
    {
        var auth0 = new FakeAuth0(HttpStatusCode.NoContent);

        await DeleteAsync(auth0);

        auth0.Requests.Count.ShouldBe(2);
        auth0.Requests[0].Url.ShouldBe("https://auth.test/oauth/token");
        var body = JsonElement.Parse(auth0.Requests[0].Body);
        body.GetProperty("grant_type").GetString().ShouldBe("client_credentials");
        body.GetProperty("client_id").GetString().ShouldBe("client");
        body.GetProperty("client_secret").GetString().ShouldBe("secret");
        body.GetProperty("audience").GetString().ShouldBe("https://auth.test/api/v2/");
        auth0.Requests[1].ShouldBe(("DELETE", "https://auth.test/api/v2/users/auth0%7C123", "Bearer management-token", ""));
    }

    [Test]
    public async Task A_failure_is_not_ignored() =>
        await Should.ThrowAsync<HttpRequestException>(() => DeleteAsync(new FakeAuth0(HttpStatusCode.Forbidden)));
}
