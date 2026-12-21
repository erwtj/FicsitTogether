using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using FicsitTogether.UnitTests.Charts;

namespace FicsitTogether.IntegrationTests;

public class ProjectTests
{
    private readonly Pioneer _owner = TestEnvironment.App.NewPioneer();
    private readonly Pioneer _stranger = TestEnvironment.App.NewPioneer();
    private Guid _directory;

    [SetUp]
    public async Task SetUp() => _directory = await _owner.CreateDirectoryAsync();

    [Test]
    public async Task A_project_can_be_made_and_deleted()
    {
        var project = await _owner.CreateProjectAsync(_directory, "Iron");

        var json = await _owner.GetJsonAsync($"/api/projects/{project}");
        json.Text("name").ShouldBe("Iron");
        json.GetProperty("directoryId").GetGuid().ShouldBe(_directory);
        json.GetProperty("public").GetBoolean().ShouldBeFalse();

        await _owner.DeleteAsync($"/api/projects/{project}").ShouldBeAsync(HttpStatusCode.OK);
        await _owner.GetAsync($"/api/projects/{project}").ShouldBeAsync(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_stranger_can_not_do_anything()
    {
        var project = await _owner.CreateProjectAsync(_directory);

        await _stranger.GetAsync($"/api/projects/{project}").ShouldBeAsync(HttpStatusCode.Forbidden);
        await _stranger.GetAsync($"/api/projects/{project}/download").ShouldBeAsync(HttpStatusCode.Forbidden);
        await _stranger.PutAsync($"/api/projects/{project}/public", new { isPublic = true }).ShouldBeAsync(HttpStatusCode.Forbidden);
        await _stranger.DeleteAsync($"/api/projects/{project}").ShouldBeAsync(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Projects_can_not_be_in_the_root_directory() =>
        await _owner.PostAsync("/api/projects", new { directoryId = await _owner.RootAsync(), name = "a", description = "" })
            .ShouldBeAsync(HttpStatusCode.BadRequest);

    [Test]
    public async Task A_download_can_be_uploaded_again()
    {
        var chart = TestChart.Small();
        chart["edges"]![0]!["data"]!["movablePoints"] = new JsonArray(new JsonObject { ["id"] = "p", ["t"] = 0.5, ["dx"] = 1, ["dy"] = 1 });
        var first = await _owner.DownloadAsync(await _owner.UploadChartAsync(_directory, chart));

        var again = (await _owner.UploadAsync(_directory, first.GetRawText()).JsonAsync(HttpStatusCode.Created)).Id();

        first.EnumerateObject().Select(property => property.Name).ShouldBe(["name", "description", "chart"]);
        JsonElement.DeepEquals(first.GetProperty("chart"), chart.ToElement()).ShouldBeTrue(first.GetRawText());
        JsonElement.DeepEquals(await _owner.DownloadAsync(again), first).ShouldBeTrue();
    }

    [Test]
    public async Task A_download_has_the_name_of_the_project()
    {
        var project = await _owner.CreateProjectAsync(_directory, "IJzer ⚙ \"1\"");

        using var response = await _owner.GetAsync($"/api/projects/{project}/download");

        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        response.Content.Headers.ContentDisposition.FileNameStar.ShouldBe("IJzer ⚙ \"1\".json");
    }

    [Test]
    public async Task An_invalid_file_is_refused()
    {
        await _owner.UploadAsync(_directory, "{").ShouldFailAsync(HttpStatusCode.BadRequest, "Invalid JSON file.");
        await _owner.UploadAsync(_directory, "{}").ShouldFailAsync(HttpStatusCode.BadRequest, "This file is not a valid project.");
        await _owner.UploadAsync(_directory, "{}", "text/plain").ShouldFailAsync(HttpStatusCode.UnsupportedMediaType, "Only JSON files are allowed.");
        await _owner.Http.PostAsync($"/api/directories/{_directory}/upload", new MultipartFormDataContent { { new StringContent("a"), "other" } })
            .ShouldFailAsync(HttpStatusCode.BadRequest, "No file uploaded.");
        await _owner.UploadAsync(_directory, new string(' ', 11 * 1024 * 1024)).ShouldBeAsync(HttpStatusCode.BadRequest);
        (await _owner.GetJsonAsync($"/api/directories/{_directory}")).GetProperty("projects").GetArrayLength().ShouldBe(0);
    }
}

public class PublicTests
{
    private readonly Pioneer _owner = TestEnvironment.App.NewPioneer();
    private readonly HttpClient _visitor = TestEnvironment.App.CreateClient();

    private Task<HttpResponseMessage> VisitAsync(string type, Guid id) => _visitor.GetAsync($"/api/public/{type}/{id}");

    [Test]
    public async Task A_public_directory_shows_what_is_inside()
    {
        var hidden = await _owner.CreateDirectoryAsync(name: "Hidden");
        var directory = await _owner.CreateDirectoryAsync(hidden, "Public");
        var inside = await _owner.CreateDirectoryAsync(directory, "Inside");
        var project = await _owner.UploadChartAsync(inside);
        await VisitAsync("directories", inside).ShouldBeAsync(HttpStatusCode.Forbidden);
        await VisitAsync("projects", project).ShouldBeAsync(HttpStatusCode.Forbidden);

        await _owner.PutAsync($"/api/directories/{directory}/public", new { isPublic = true }).ShouldBeAsync(HttpStatusCode.OK);

        var content = await VisitAsync("directories", inside).JsonAsync(HttpStatusCode.OK);
        content.GetProperty("directoryTree").EnumerateArray().Select(parent => parent.Text("name")).ShouldBe(["Public", "Inside"]);
        content.GetProperty("projects")[0].Id().ShouldBe(project);
        (await VisitAsync("projects", project).JsonAsync(HttpStatusCode.OK)).GetProperty("chart").GetProperty("nodes").GetArrayLength().ShouldBe(2);
        await VisitAsync("directories", hidden).ShouldBeAsync(HttpStatusCode.Forbidden);

        await _owner.PutAsync($"/api/directories/{directory}/public", new { isPublic = false }).ShouldBeAsync(HttpStatusCode.OK);
        await VisitAsync("projects", project).ShouldBeAsync(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_public_project_does_not_show_its_directory()
    {
        var directory = await _owner.CreateDirectoryAsync();
        var project = await _owner.CreateProjectAsync(directory);

        await _owner.PutAsync($"/api/projects/{project}/public", new { isPublic = true }).ShouldBeAsync(HttpStatusCode.OK);

        await VisitAsync("projects", project).ShouldBeAsync(HttpStatusCode.OK);
        await VisitAsync("directories", directory).ShouldBeAsync(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Someone_with_an_expired_token_can_still_visit()
    {
        var directory = await _owner.CreateDirectoryAsync();
        await _owner.PutAsync($"/api/directories/{directory}/public", new { isPublic = true }).ShouldBeAsync(HttpStatusCode.OK);

        _visitor.DefaultRequestHeaders.Add("Authorization", "Bearer nonsense");

        await VisitAsync("directories", directory).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Test]
    public async Task Visitors_can_not_ask_too_much()
    {
        await using var app = new TestApp(await TestEnvironment.CreateDatabaseAsync(), ("PUBLIC_RATE_LIMIT_MAX_REQUESTS", "3"));
        var visitor = app.CreateClient();
        for (var i = 0; i < 3; i++) await visitor.GetAsync($"/api/public/projects/{Guid.NewGuid()}").ShouldBeAsync(HttpStatusCode.Forbidden);

        using var response = await visitor.GetAsync($"/api/public/projects/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter!.Delta!.Value.TotalSeconds.ShouldBeInRange(1, 60);
        for (var i = 0; i < 5; i++) await app.NewPioneer().GetAsync("/api/users/me").ShouldBeAsync(HttpStatusCode.OK);
    }
}
