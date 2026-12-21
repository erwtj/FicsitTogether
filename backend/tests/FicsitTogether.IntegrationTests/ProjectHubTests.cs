using System.Text.Json;
using System.Text.Json.Nodes;
using FicsitTogether.UnitTests.Charts;
using static FicsitTogether.UnitTests.Charts.TestChart;

namespace FicsitTogether.IntegrationTests;

public class ProjectHubTests
{
    private readonly Pioneer _owner = TestEnvironment.App.NewPioneer();
    private Guid _directory;
    private Guid _project;

    [SetUp]
    public async Task SetUp()
    {
        _directory = await _owner.CreateDirectoryAsync();
        _project = await _owner.UploadChartAsync(_directory);
    }

    /// <summary>Saving happens in the background.</summary>
    private static async Task<JsonElement> SavedAsync(Pioneer pioneer, Guid project, Func<JsonElement, bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (true)
        {
            var file = await pioneer.DownloadAsync(project);
            if (condition(file)) return file;
            DateTime.UtcNow.ShouldBeLessThan(deadline, file.GetRawText());
            await Task.Delay(50);
        }
    }

    [Test]
    public async Task An_editor_gets_the_whole_project()
    {
        await using var editor = await _owner.OpenEditorAsync(_project);
        await editor.SyncAsync();

        var identity = await editor.Identity;
        identity.User.Username.ShouldBe(_owner.Username);
        identity.User.Id.ShouldBe((await _owner.IdAsync()).ToString());
        identity.Color.ShouldNotBeEmpty();
        editor.Document.Keys("nodes").ShouldBe([NodeId(1), NodeId(2)]);
        JsonElement.DeepEquals(editor.Document.Get("edges", EdgeId(1))!.Value, Edge(1, 1, 2).ToElement()).ShouldBeTrue();
        editor.Document.Get("metadata", "name")!.Value.GetString().ShouldBe("Uploaded");
    }

    [Test]
    public async Task Changes_go_to_the_other_editors_and_the_database()
    {
        await using var a = await (await _owner.OpenEditorAsync(_project)).SyncAsync();
        await using var b = await (await _owner.OpenEditorAsync(_project)).SyncAsync();

        await a.SetAsync("nodes", NodeId(3), EndNode(3));
        await b.SetAsync("metadata", "name", "Renamed 🏭");
        await b.UntilAsync(editor => editor.Document.Keys("nodes").Contains(NodeId(3)));
        await a.UntilAsync(editor => editor.Document.Get("metadata", "name")!.Value.GetString() == "Renamed 🏭");

        // While they are still connected
        var file = await SavedAsync(_owner, _project, file => file.Text("name") == "Renamed 🏭");
        file.GetProperty("chart").GetProperty("nodes").GetArrayLength().ShouldBe(3);
    }

    [Test]
    public async Task Leaving_saves_right_away_and_the_next_editor_sees_it()
    {
        await using (var editor = await (await _owner.OpenEditorAsync(_project)).SyncAsync())
        {
            await editor.DeleteAsync("nodes", NodeId(2));
            await editor.UntilAsync(self => self.Document.Keys("edges").Count == 0); // The server removes the edge
        }

        await SavedAsync(_owner, _project, file => file.GetProperty("chart").GetProperty("nodes").GetArrayLength() == 1);
        await using var next = await (await _owner.OpenEditorAsync(_project)).SyncAsync();
        next.Document.Keys("nodes").ShouldBe([NodeId(1)]);
        next.Document.Keys("edges").ShouldBeEmpty();
    }

    [Test]
    public async Task Editors_see_each_other()
    {
        var friend = TestEnvironment.App.NewPioneer();
        await friend.IdAsync();
        await _owner.ShareAsync(_directory, friend);
        await using var a = await (await _owner.OpenEditorAsync(_project)).SyncAsync();
        var b = await (await friend.OpenEditorAsync(_project)).SyncAsync();

        await b.SelectAsync(5, 1, NodeId(1));
        await a.UntilAsync(editor => editor.Awareness.ContainsKey(5));
        a.Awareness[5].GetProperty("user").Text("username").ShouldBe(friend.Username);
        a.Awareness[5].Text("color").ShouldBe((await b.Identity).Color);
        (await a.Identity).Color.ShouldNotBe((await b.Identity).Color);

        await b.DisposeAsync();
        await a.UntilAsync(editor => editor.Awareness[5].ValueKind == JsonValueKind.Null);
    }

    [Test]
    public async Task Only_people_with_access_can_connect()
    {
        var stranger = TestEnvironment.App.NewPioneer();

        await Should.ThrowAsync<Exception>(() => stranger.OpenEditorAsync(_project));
        await Should.ThrowAsync<Exception>(() => _owner.OpenEditorAsync(Guid.NewGuid()));
        await Should.ThrowAsync<Exception>(() => Editor.ConnectAsync(TestEnvironment.App, _project, null));
        await Should.ThrowAsync<Exception>(() => Editor.ConnectAsync(TestEnvironment.App, _project, "nonsense"));

        // Not even when everyone can see it
        await _owner.PutAsync($"/api/projects/{_project}/public", new { isPublic = true });
        await Should.ThrowAsync<Exception>(() => stranger.OpenEditorAsync(_project));
    }

    [Test]
    public async Task An_invalid_message_closes_only_that_connection()
    {
        await using var good = await (await _owner.OpenEditorAsync(_project)).SyncAsync();
        await using var bad = await _owner.OpenEditorAsync(_project);

        await bad.SendRawAsync([1, 2, 3]);
        await bad.Closed;

        await good.SyncAsync();
        good.Document.Keys("nodes").Count.ShouldBe(2);
    }

    [Test]
    public async Task A_large_chart_fits_in_a_message()
    {
        await using var editor = await (await _owner.OpenEditorAsync(await _owner.CreateProjectAsync(_directory))).SyncAsync();
        await using var other = await (await _owner.OpenEditorAsync(_project)).SyncAsync();

        var client = new UnitTests.Collaboration.YjsClient();
        for (var i = 0; i < 2000; i++) client.Set("nodes", NodeId(i), RecipeNode(i));
        var update = client.MissingFor([0]);
        update.Length.ShouldBeGreaterThan(200_000);
        await editor.SendRawAsync(update);
        await editor.SyncAsync();

        editor.Document.Keys("nodes").Count.ShouldBe(2000);
        other.Document.Keys("nodes").Count.ShouldBe(2);
    }

    [Test]
    public async Task Stopping_the_backend_saves_open_projects()
    {
        var database = await TestEnvironment.CreateDatabaseAsync();
        Guid project;
        await using (var app = new TestApp(database))
        {
            var pioneer = app.NewPioneer("owner");
            project = await pioneer.UploadChartAsync(await pioneer.CreateDirectoryAsync());
            var editor = await (await pioneer.OpenEditorAsync(project)).SyncAsync();
            await editor.SetAsync("metadata", "name", "Just in time");
            await editor.SyncAsync(); // So the change has arrived
        }

        (await TestEnvironment.QueryAsync<string>(database, $"SELECT name FROM projects WHERE id = '{project}'")).ShouldBe("Just in time");
    }
}
