using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using FicsitTogether.UnitTests.Charts;

namespace FicsitTogether.IntegrationTests;

/// <summary>Someone who uses the API like the frontend does. The responses stay JSON, so a renamed property fails a test.</summary>
internal sealed class Pioneer
{
    private readonly TestApp _app;

    public Pioneer(TestApp app, string username, string token)
    {
        _app = app;
        Username = username;
        Token = token;
        Http = app.CreateClient();
        Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public string Username { get; }

    public string Token { get; }

    public HttpClient Http { get; }

    public Task<HttpResponseMessage> GetAsync(string url) => Http.GetAsync(url);

    public Task<HttpResponseMessage> PostAsync(string url, object? body = null) => Http.PostAsync(url, body is null ? null : JsonContent.Create(body));

    public Task<HttpResponseMessage> PutAsync(string url, object body) => Http.PutAsJsonAsync(url, body);

    public Task<HttpResponseMessage> DeleteAsync(string url) => Http.DeleteAsync(url);

    public Task<JsonElement> GetJsonAsync(string url) => GetAsync(url).JsonAsync(HttpStatusCode.OK);

    public async Task<Guid> IdAsync() => (await GetJsonAsync("/api/users/me")).Id();

    public async Task<Guid> RootAsync() => (await GetJsonAsync("/api/users/me")).GetProperty("root_directory").GetGuid();

    public async Task<Guid> CreateDirectoryAsync(Guid? parent = null, string name = "Directory")
    {
        var response = PostAsync("/api/directories", new { directoryId = parent ?? await RootAsync(), name });
        return (await response.JsonAsync(HttpStatusCode.Created)).Id();
    }

    public async Task<Guid> CreateProjectAsync(Guid directory, string name = "Project") =>
        (await PostAsync("/api/projects", new { directoryId = directory, name, description = "Text" }).JsonAsync(HttpStatusCode.Created)).Id();

    public Task<HttpResponseMessage> ShareAsync(Guid directory, Pioneer with) =>
        PostAsync($"/api/directories/{directory}/share", new { user = with.Username });

    public Task<HttpResponseMessage> UploadAsync(Guid directory, string json, string contentType = "application/json")
    {
        var file = new StringContent(json);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return Http.PostAsync($"/api/directories/{directory}/upload", new MultipartFormDataContent { { file, "file", "project.json" } });
    }

    public async Task<Guid> UploadChartAsync(Guid directory, JsonObject? chart = null) =>
        (await UploadAsync(directory, File(chart).ToJsonString()).JsonAsync(HttpStatusCode.Created)).Id();

    public static JsonObject File(JsonObject? chart = null) =>
        new() { ["name"] = "Uploaded", ["description"] = "From a file", ["chart"] = chart ?? TestChart.Small() };

    public Task<JsonElement> DownloadAsync(Guid project) => GetJsonAsync($"/api/projects/{project}/download");

    public Task<Editor> OpenEditorAsync(Guid project) => Editor.ConnectAsync(_app, project, Token);
}

internal static class ResponseExtensions
{
    public static Guid Id(this JsonElement json) => json.GetProperty("id").GetGuid();

    public static string? Text(this JsonElement json, string property) => json.GetProperty(property).GetString();

    public static async Task<JsonElement> JsonAsync(this Task<HttpResponseMessage> request, HttpStatusCode expected)
    {
        using var response = await request;
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(expected, body);
        return JsonElement.Parse(body);
    }

    public static async Task ShouldBeAsync(this Task<HttpResponseMessage> request, HttpStatusCode expected)
    {
        using var response = await request;
        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    public static async Task ShouldFailAsync(this Task<HttpResponseMessage> request, HttpStatusCode expected, string message) =>
        (await request.JsonAsync(expected)).Text("message").ShouldBe(message);
}
