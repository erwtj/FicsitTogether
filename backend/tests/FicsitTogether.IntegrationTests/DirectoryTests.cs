using System.Net;
using System.Text.Json;
using FicsitTogether.DtoLib;

namespace FicsitTogether.IntegrationTests;

public class DirectoryTests
{
    private readonly Pioneer _owner = TestEnvironment.App.NewPioneer();
    private readonly Pioneer _friend = TestEnvironment.App.NewPioneer();
    private readonly Pioneer _stranger = TestEnvironment.App.NewPioneer();

    [SetUp]
    public Task SetUp() => _friend.IdAsync();

    private static IEnumerable<string?> Names(JsonElement json, string property) =>
        json.GetProperty(property).EnumerateArray().Select(item => item.Text("name"));

    [Test]
    public async Task The_content_of_a_directory()
    {
        var parent = await _owner.CreateDirectoryAsync(name: "Parent");
        var directory = await _owner.CreateDirectoryAsync(parent, "Child");
        await _owner.CreateDirectoryAsync(directory, "First");
        await _owner.CreateDirectoryAsync(directory, "Second");
        var project = await _owner.CreateProjectAsync(directory, "Iron");

        var content = await _owner.GetJsonAsync($"/api/directories/{directory}");

        Names(content, "subDirectories").ShouldBe(["First", "Second"]);
        content.EnumerateObject().Select(property => property.Name).ShouldBe(
            ["id", "name", "owner", "parentDirectoryId", "public", "subDirectories", "projects", "directoryTree"], ignoreOrder: true);
        content.GetProperty("projects")[0].Id().ShouldBe(project);
        Names(content, "directoryTree").ShouldBe(["Parent", "Child"]);
    }

    [Test]
    public async Task The_root_contains_its_directories_but_not_itself()
    {
        await _owner.CreateDirectoryAsync(name: "A");

        Names(await _owner.GetJsonAsync("/api/directories/root"), "subDirectories").ShouldBe(["A"]);
    }

    [Test]
    public async Task A_stranger_can_not_do_anything()
    {
        var directory = await _owner.CreateDirectoryAsync();
        var id = await _stranger.IdAsync();

        Task<HttpResponseMessage>[] requests =
        [
            _stranger.GetAsync($"/api/directories/{directory}"),
            _stranger.GetAsync($"/api/directories/{directory}/charts"),
            _stranger.GetAsync($"/api/directories/{directory}/share"),
            _stranger.GetAsync($"/api/directories/{directory}/owner/count"),
            _stranger.PostAsync("/api/directories", new { directoryId = directory, name = "a" }),
            _stranger.PostAsync("/api/projects", new { directoryId = directory, name = "a", description = "b" }),
            _stranger.PostAsync($"/api/directories/{directory}/share", new { user = _stranger.Username }),
            _stranger.PostAsync($"/api/directories/{directory}/unshare", new { userId = id }),
            _stranger.PostAsync($"/api/directories/{directory}/leave"),
            _stranger.PutAsync($"/api/directories/{directory}/name", new { name = "a" }),
            _stranger.PutAsync($"/api/directories/{directory}/public", new { isPublic = true }),
            _stranger.UploadAsync(directory, Pioneer.File().ToJsonString()),
            _stranger.DeleteAsync($"/api/directories/{directory}"),
            _stranger.GetAsync($"/api/directories/{Guid.NewGuid()}"),
        ];

        foreach (var request in requests)
        {
            (await request.JsonAsync(HttpStatusCode.Forbidden)).TryGetProperty("error", out _).ShouldBeTrue();
        }

        (await _owner.GetJsonAsync($"/api/directories/{directory}")).Text("name").ShouldBe("Directory");
    }

    [Test]
    public async Task A_directory_can_be_renamed_and_deleted()
    {
        var directory = await _owner.CreateDirectoryAsync();
        var child = await _owner.CreateDirectoryAsync(directory);

        await _owner.PutAsync($"/api/directories/{directory}/name", new { name = "New name" }).ShouldBeAsync(HttpStatusCode.OK);
        (await _owner.GetJsonAsync($"/api/directories/{directory}")).Text("name").ShouldBe("New name");

        await _owner.DeleteAsync($"/api/directories/{directory}").ShouldBeAsync(HttpStatusCode.OK);
        await _owner.GetAsync($"/api/directories/{child}").ShouldBeAsync(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task The_root_directory_can_not_be_deleted()
    {
        await _owner.DeleteAsync($"/api/directories/{await _owner.RootAsync()}").ShouldBeAsync(HttpStatusCode.BadRequest);
        await _owner.GetJsonAsync("/api/directories/root");
    }

    [Test]
    public async Task Someone_it_is_shared_with_can_edit_everything_inside()
    {
        var top = await _owner.CreateDirectoryAsync(name: "Private");
        var shared = await _owner.CreateDirectoryAsync(top, "Shared");
        var inside = await _owner.CreateDirectoryAsync(shared, "Inside");

        await _owner.ShareAsync(shared, _friend).ShouldBeAsync(HttpStatusCode.OK);

        Names(await _friend.GetJsonAsync($"/api/directories/{inside}"), "directoryTree").ShouldBe(["Shared", "Inside"]);
        await _friend.GetAsync($"/api/directories/{top}").ShouldBeAsync(HttpStatusCode.Forbidden);

        var entry = (await _friend.GetJsonAsync("/api/directories/shared")).EnumerateArray().ShouldHaveSingleItem();
        entry.Id().ShouldBe(shared);

        // What the friend makes belongs to the owner
        var created = await _friend.CreateDirectoryAsync(inside, "By friend");
        (await _owner.GetJsonAsync($"/api/directories/{created}")).Text("owner").ShouldBe((await _owner.IdAsync()).ToString());

        // But not everything is allowed
        await _friend.PutAsync($"/api/directories/{shared}/name", new { name = "Mine" }).ShouldBeAsync(HttpStatusCode.Forbidden);
        await _friend.GetAsync($"/api/directories/{shared}/share").ShouldBeAsync(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Sharing_can_be_undone_by_both()
    {
        var directory = await _owner.CreateDirectoryAsync();

        await _owner.ShareAsync(directory, _friend).ShouldBeAsync(HttpStatusCode.OK);
        var users = await _owner.GetJsonAsync($"/api/directories/{directory}/share");
        users.EnumerateArray().ShouldHaveSingleItem().Text("username").ShouldBe(_friend.Username);
        await _owner.ShareAsync(directory, _friend).ShouldFailAsync(HttpStatusCode.BadRequest, "Directory is already shared with this user.");

        await _friend.PostAsync($"/api/directories/{directory}/leave").ShouldBeAsync(HttpStatusCode.OK);
        await _friend.GetAsync($"/api/directories/{directory}").ShouldBeAsync(HttpStatusCode.Forbidden);

        await _owner.ShareAsync(directory, _friend).ShouldBeAsync(HttpStatusCode.OK);
        await _owner.PostAsync($"/api/directories/{directory}/unshare", new { userId = await _friend.IdAsync() }).ShouldBeAsync(HttpStatusCode.OK);
        await _friend.GetAsync($"/api/directories/{directory}").ShouldBeAsync(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Everything_of_the_owner_is_counted_and_also_the_root()
    {
        var a = await _owner.CreateDirectoryAsync();
        var b = await _owner.CreateDirectoryAsync(a);
        await _owner.CreateProjectAsync(a);
        await _owner.CreateProjectAsync(b);
        await _owner.ShareAsync(b, _friend).ShouldBeAsync(HttpStatusCode.OK);

        foreach (var counts in new[]
        {
            await _owner.GetJsonAsync("/api/directories/root/owner/count"),
            await _friend.GetJsonAsync($"/api/directories/{b}/owner/count"),
        })
        {
            counts.GetProperty("totalProjects").GetInt32().ShouldBe(2);
            counts.GetProperty("totalDirectories").GetInt32().ShouldBe(3);
        }
    }

    [Test]
    public async Task The_charts_of_all_projects_in_a_directory()
    {
        var directory = await _owner.CreateDirectoryAsync();
        await _owner.UploadChartAsync(directory);
        await _owner.CreateProjectAsync(directory);
        await _owner.UploadChartAsync(await _owner.CreateDirectoryAsync(directory));

        var charts = await _owner.GetJsonAsync($"/api/directories/{directory}/charts");

        charts.EnumerateArray().Select(chart => chart.GetProperty("nodes").GetArrayLength()).Order().ShouldBe([0, 2, 2]);
    }

    [Test]
    public async Task Directories_can_only_be_a_few_levels_deep()
    {
        var directory = await _owner.CreateDirectoryAsync();
        for (var depth = 0; depth < Limits.MaxDirectoryDepth; depth++) directory = await _owner.CreateDirectoryAsync(directory);

        await _owner.PostAsync("/api/directories", new { directoryId = directory, name = "Too deep" })
            .ShouldFailAsync(HttpStatusCode.BadRequest, "Maximum directory depth of 8 reached.");
    }

    [Test]
    public async Task Invalid_input_is_explained()
    {
        var root = await _owner.RootAsync();

        var error = await _owner.PostAsync("/api/directories", new { directoryId = root, name = new string('a', 36) }).JsonAsync(HttpStatusCode.BadRequest);
        error.Text("error").ShouldBe("Validation failed");
        error.GetProperty("details")[0].Text("field").ShouldBe("name");
        error.GetProperty("details")[0].Text("message").ShouldBe("Directory name must be at most 35 characters");

        await _owner.PostAsync("/api/directories", new { directoryId = "x", name = "a" }).ShouldBeAsync(HttpStatusCode.BadRequest);
        await _owner.PostAsync("/api/directories").ShouldBeAsync(HttpStatusCode.BadRequest);
        await _owner.PutAsync($"/api/directories/{root}/public", new { isPublic = "yes" }).ShouldBeAsync(HttpStatusCode.BadRequest);
        (await _owner.GetAsync("/api/directories/not-a-uuid").JsonAsync(HttpStatusCode.BadRequest)).Text("error").ShouldBe("Validation failed");
    }
}
