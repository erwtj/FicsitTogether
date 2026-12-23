using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace FicsitTogether.IntegrationTests;

public class AuthenticationTests
{
    private static TestApp App => TestEnvironment.App;

    private static Task<HttpResponseMessage> GetAsync(string url, string? token)
    {
        var http = App.CreateClient();
        if (token is not null) http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http.GetAsync(url);
    }

    [TestCase("/api/users/me")]
    [TestCase("/api/directories/root")]
    [TestCase("/api/does-not-exist")]
    public Task Everything_needs_a_token(string url) => GetAsync(url, null).ShouldFailAsync(HttpStatusCode.Unauthorized, "Unauthorized");

    [Test]
    public async Task Tokens_that_are_not_for_us_are_refused()
    {
        string[] tokens =
        [
            "nonsense",
            TestApp.Token("auth0|a", issuer: "https://other.test/"),
            TestApp.Token("auth0|a", audience: "https://other.test"),
            TestApp.Token("auth0|a", expires: DateTime.UtcNow.AddMinutes(-1)),
            TestApp.Token("auth0|a", key: new RsaSecurityKey(RSA.Create(2048)) { KeyId = "test" }),
        ];

        foreach (var token in tokens) await GetAsync("/api/users/me", token).ShouldBeAsync(HttpStatusCode.Unauthorized);
    }

    [Test]
    public Task An_unknown_route_is_not_found() => App.NewPioneer().GetAsync("/api/does-not-exist").ShouldBeAsync(HttpStatusCode.NotFound);

    [Test]
    public async Task The_frontend_is_allowed_to_use_the_api()
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/projects");
        request.Headers.Add("Origin", "https://frontend.test");
        request.Headers.Add("Access-Control-Request-Method", "PUT");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        using var response = await App.CreateClient().SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        response.Headers.GetValues("Access-Control-Allow-Origin").ShouldBe(["https://frontend.test"]);
        response.Headers.GetValues("Access-Control-Allow-Methods").Single().ShouldContain("PUT");
    }

    [Test]
    public async Task Errors_can_be_read_by_the_frontend()
    {
        var http = App.CreateClient();
        http.DefaultRequestHeaders.Add("Origin", "https://frontend.test");

        using var response = await http.GetAsync("/api/users/me");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Access-Control-Allow-Origin").ShouldBeTrue();
    }
}
