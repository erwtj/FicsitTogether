using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using FicsitTogether.Core.Charts;
using FicsitTogether.Core.Collaboration;
using FicsitTogether.Core.Collaboration.Yjs;
using FicsitTogether.Database.Entities;
using FicsitTogether.Database.Repositories;
using FicsitTogether.DtoLib;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using static FicsitTogether.UnitTests.Charts.TestChart;

namespace FicsitTogether.UnitTests.Collaboration;

public class ProjectSessionTests
{
    private sealed record Save(string Name, string Description, ChartDataDto Chart);

    /// <summary>Remembers what every connection got.</summary>
    private sealed class Broadcaster : IProjectBroadcaster
    {
        public ConcurrentDictionary<string, AwarenessIdentityDto> Identities { get; } = new();
        public ConcurrentQueue<(string ConnectionId, byte[] Update)> Updates { get; } = new();
        public ConcurrentQueue<(string ConnectionId, byte[] Awareness)> Awareness { get; } = new();

        public void SendIdentity(string connectionId, AwarenessIdentityDto identity) => Identities[connectionId] = identity;

        public void SendUpdate(IReadOnlyList<string> connectionIds, byte[] update)
        {
            foreach (var id in connectionIds) Updates.Enqueue((id, update));
        }

        public void SendAwareness(IReadOnlyList<string> connectionIds, byte[] awareness)
        {
            foreach (var id in connectionIds) Awareness.Enqueue((id, awareness));
        }
    }

    private readonly Guid _projectId = Guid.NewGuid();
    private readonly User _user = TestUser.Create();
    private readonly FakeTimeProvider _time = new();
    private readonly Broadcaster _broadcaster = new();
    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly ConcurrentQueue<Save> _saves = new();
    private Func<Task> _whileSaving = () => Task.CompletedTask;
    private ProjectSessionManager _sessions = null!;

    [SetUp]
    public void SetUp()
    {
        _projects.GetWithChartAsync(_projectId, Arg.Any<CancellationToken>()).Returns(_ => new Project
        {
            Id = _projectId, DirectoryId = Guid.NewGuid(), Name = "Iron", Description = "Plates", Chart = Small().ToElement(),
        });
        _projects.SaveContentAsync(default, default!, default!, default!, default).ReturnsForAnyArgs(async call =>
        {
            await _whileSaving();
            _saves.Enqueue(new Save(call.ArgAt<string>(1), call.ArgAt<string>(2), call.Arg<ChartDataDto>()));
        });

        _sessions = CreateManager(_time);
    }

    private ProjectSessionManager CreateManager(TimeProvider time)
    {
        var services = new ServiceCollection().AddScoped(_ => _projects).BuildServiceProvider();
        return new ProjectSessionManager(
            services.GetRequiredService<IServiceScopeFactory>(), _broadcaster, new ChartSanitizer(), time, NullLoggerFactory.Instance);
    }

    private Task<ProjectConnection> JoinAsync(string connectionId = "a") => _sessions.JoinAsync(_projectId, connectionId, _user);

    /// <summary>Someone who has the current document, so a change of them replaces what was there.</summary>
    private static YjsClient Editor(ProjectConnection connection)
    {
        var client = new YjsClient();
        client.Apply(connection.GetMissing([0]).Update);
        return client;
    }

    /// <summary>Saving happens in the background.</summary>
    private static async Task EventuallyAsync(Func<bool> condition)
    {
        for (var i = 0; i < 500 && !condition(); i++) await Task.Delay(10);
        condition().ShouldBeTrue();
    }

    private Task SavedAsync(int count) => EventuallyAsync(() => _saves.Count >= count);

    /// <summary>Long enough for a save that should not happen.</summary>
    private static Task GiveItAChanceAsync() => Task.Delay(50);

    private static JsonObject State(params int[] selected) =>
        new() { ["user"] = "fake", ["selectedNodes"] = new JsonArray([.. selected.Select(number => JsonValue.Create(NodeId(number)))]) };

    [Test]
    public async Task Everyone_who_joins_gets_the_same_document_and_an_own_color()
    {
        var connections = await Task.WhenAll(JoinAsync("a"), JoinAsync("b"), JoinAsync("c"));

        await _projects.Received(1).GetWithChartAsync(_projectId, Arg.Any<CancellationToken>());
        _sessions.OpenProjects.ShouldBe(1);
        connections.Select(connection => connection.Identity.Color).ShouldBeUnique();
        _broadcaster.Identities["b"].User.Username.ShouldBe(_user.Username);
    }

    [Test]
    public async Task A_change_goes_to_everyone_else()
    {
        var a = await JoinAsync("a");
        await JoinAsync("b");
        await JoinAsync("c");

        var update = new YjsClient().Set("nodes", NodeId(3), EndNode(3));
        a.Update(update);
        a.Update(update);

        _broadcaster.Updates.Select(sent => sent.ConnectionId).ShouldBe(["b", "c"], ignoreOrder: true);
        var client = new YjsClient();
        client.Apply(_broadcaster.Updates.First().Update);
        client.Keys("nodes").ShouldBe([NodeId(3)]);
    }

    [Test]
    public async Task Removed_edges_are_sent_to_everyone()
    {
        var a = await JoinAsync("a");
        await JoinAsync("b");

        a.Update(new YjsClient().Set("edges", EdgeId(5), Edge(5, 8, 9)));

        // First the edge itself, which goes to the others, and then that it is gone
        _broadcaster.Updates.Select(sent => sent.ConnectionId).ShouldBe(["b", "a", "b"]);
    }

    [Test]
    public async Task It_saves_when_nobody_changes_anything_for_a_while()
    {
        var a = await JoinAsync();
        a.Update(Editor(a).Set("metadata", "name", "Copper"));

        _time.Advance(ProjectSession.SaveDelay - TimeSpan.FromMilliseconds(1));
        await GiveItAChanceAsync();
        _saves.ShouldBeEmpty();

        _time.Advance(TimeSpan.FromMilliseconds(1));
        await SavedAsync(1);

        var save = _saves.Single();
        save.Name.ShouldBe("Copper");
        save.Chart.Nodes.Count.ShouldBe(2);
        save.Chart.Edges.Count.ShouldBe(1);
    }

    [Test]
    public async Task Saving_is_not_part_of_the_request_of_whoever_opened_the_project()
    {
        _sessions = CreateManager(TimeProvider.System); // Timers of the fake one never remember where they were made
        var request = new AsyncLocal<string?> { Value = "a" };
        string? whileSaving = "never saved";
        _whileSaving = () => { whileSaving = request.Value; return Task.CompletedTask; };
        var connection = await JoinAsync();

        connection.Update(Editor(connection).Set("metadata", "name", "Copper"));
        connection.Leave();

        await SavedAsync(1);
        whileSaving.ShouldBeNull();
    }

    [Test]
    public async Task It_also_saves_while_people_keep_editing()
    {
        var a = await JoinAsync();
        var client = Editor(a);

        for (var second = 0; second < 10; second++)
        {
            a.Update(client.Set("metadata", "name", $"{second}"));
            _saves.ShouldBeEmpty();
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        await SavedAsync(1);
    }

    [Test]
    public async Task Nothing_is_saved_without_changes()
    {
        var a = await JoinAsync();
        a.Leave();

        _sessions.OpenProjects.ShouldBe(0);
        _time.Advance(TimeSpan.FromMinutes(1));
        await GiveItAChanceAsync();
        _saves.ShouldBeEmpty();
    }

    [Test]
    public async Task It_saves_right_away_when_the_last_one_leaves()
    {
        var a = await JoinAsync("a");
        var b = await JoinAsync("b");
        a.Update(Editor(a).Set("metadata", "name", "Copper"));

        a.Leave();
        _time.Advance(TimeSpan.Zero);
        await GiveItAChanceAsync();
        _saves.ShouldBeEmpty();

        b.Leave();
        _time.Advance(TimeSpan.Zero);
        await SavedAsync(1);
        await EventuallyAsync(() => _sessions.OpenProjects == 0);
    }

    [Test]
    public async Task Someone_who_joins_during_the_last_save_gets_the_live_document()
    {
        var saving = new TaskCompletionSource();
        _whileSaving = () => saving.Task;
        var a = await JoinAsync("a");
        a.Update(new YjsClient().Set("nodes", NodeId(3), EndNode(3)));
        a.Leave();
        _time.Advance(TimeSpan.Zero);

        var b = await JoinAsync("b");
        saving.SetResult();
        await SavedAsync(1);
        await GiveItAChanceAsync();

        var client = new YjsClient();
        client.Apply(b.GetMissing([0]).Update);
        client.Keys("nodes").ShouldContain(NodeId(3));
        _sessions.OpenProjects.ShouldBe(1);
        await _projects.Received(1).GetWithChartAsync(_projectId, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_change_during_a_save_is_saved_after_it()
    {
        var saving = new TaskCompletionSource();
        var started = new TaskCompletionSource();
        _whileSaving = () => { started.TrySetResult(); return saving.Task; };
        var a = await JoinAsync();
        var client = Editor(a);

        a.Update(client.Set("metadata", "name", "First"));
        _time.Advance(ProjectSession.SaveDelay);
        await started.Task;

        a.Update(client.Set("metadata", "name", "Second"));
        _time.Advance(ProjectSession.MaxSaveDelay);
        await GiveItAChanceAsync();
        await _projects.ReceivedWithAnyArgs(1).SaveContentAsync(default, default!, default!, default!, default); // Never two at once

        saving.SetResult();
        await SavedAsync(1);
        await EventuallyAsync(() => { _time.Advance(ProjectSession.SaveDelay); return _saves.Count == 2; });
        _saves.Select(save => save.Name).ShouldBe(["First", "Second"]);
    }

    [Test]
    public async Task A_failed_save_is_tried_again_and_the_project_stays_open()
    {
        var attempts = 0;
        _whileSaving = () => Interlocked.Increment(ref attempts) < 3 ? throw new TimeoutException() : Task.CompletedTask;
        var a = await JoinAsync();
        a.Update(Editor(a).Set("metadata", "name", "Copper"));
        a.Leave();

        _time.Advance(TimeSpan.Zero);
        await EventuallyAsync(() => attempts == 1);
        await GiveItAChanceAsync();
        _sessions.OpenProjects.ShouldBe(1);

        await EventuallyAsync(() => { _time.Advance(ProjectSession.RetryDelay); return _saves.Count == 1; });
        attempts.ShouldBe(3);
        await EventuallyAsync(() => _sessions.OpenProjects == 0);
    }

    [Test]
    public async Task Texts_that_the_database_refuses_are_cleaned_up()
    {
        var a = await JoinAsync();
        // The last character that fits is the first half of the emoji
        a.Update(Editor(a).Set("metadata", "name", new string('a', Limits.MaxNameLength - 1) + "🏭"));
        _time.Advance(ProjectSession.SaveDelay);

        await SavedAsync(1);
        _saves.Single().Name.ShouldBe(new string('a', Limits.MaxNameLength - 1));
    }

    [Test]
    public async Task When_loading_fails_the_next_one_can_try_again()
    {
        _projects.GetWithChartAsync(_projectId, Arg.Any<CancellationToken>()).Returns(
            Task.FromException<Project?>(new TimeoutException()),
            Task.FromResult<Project?>(null));

        await Should.ThrowAsync<TimeoutException>(() => JoinAsync());
        await Should.NotThrowAsync(() => JoinAsync());
    }

    [Test]
    public async Task Stopping_saves_everything_and_lets_nobody_in()
    {
        var a = await JoinAsync();
        a.Update(Editor(a).Set("metadata", "name", "Copper"));

        await _sessions.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));

        _saves.Single().Name.ShouldBe("Copper");
        await Should.ThrowAsync<InvalidOperationException>(() => JoinAsync("b"));
    }

    [Test]
    public async Task Others_see_the_selection_with_the_real_name_and_color()
    {
        var a = await JoinAsync("a");
        await JoinAsync("b");
        _broadcaster.Awareness.Clear();

        a.UpdateAwareness(YjsClient.Awareness(7, 1, State(1)));

        var (connectionId, message) = _broadcaster.Awareness.ShouldHaveSingleItem();
        connectionId.ShouldBe("b");
        var state = YjsClient.ReadAwareness(message)[7].State;
        state.GetProperty("user").GetProperty("username").GetString().ShouldBe(_user.Username);
        state.GetProperty("user").GetProperty("id").GetString().ShouldBe(_user.Id.ToString());
        state.GetProperty("color").GetString().ShouldBe(a.Identity.Color);
        state.GetProperty("selectedNodes")[0].GetString().ShouldBe(NodeId(1));
        state.EnumerateObject().Count().ShouldBe(3);
    }

    [Test]
    public async Task Nobody_can_change_the_state_of_someone_else()
    {
        var a = await JoinAsync("a");
        var b = await JoinAsync("b");
        a.UpdateAwareness(YjsClient.Awareness(7, 1, State(1)));
        _broadcaster.Awareness.Clear();

        b.UpdateAwareness(YjsClient.Awareness(7, 9, null)); // The id of a
        b.UpdateAwareness(YjsClient.Awareness(8, 1, State(2)));
        b.UpdateAwareness(YjsClient.Awareness(9, 1, State(2))); // A second id

        _broadcaster.Awareness.Select(sent => YjsClient.ReadAwareness(sent.Awareness).Keys.Single()).ShouldBe([8UL]);
    }

    [Test]
    public async Task Someone_who_leaves_disappears_for_the_others()
    {
        var a = await JoinAsync("a");
        a.UpdateAwareness(YjsClient.Awareness(7, 1, State()));
        await JoinAsync("b");
        YjsClient.ReadAwareness(_broadcaster.Awareness.Last(sent => sent.ConnectionId == "b").Awareness).Keys.ShouldBe([7UL]);
        _broadcaster.Awareness.Clear();

        a.Leave();
        a.Leave();

        var (connectionId, message) = _broadcaster.Awareness.ShouldHaveSingleItem();
        connectionId.ShouldBe("b");
        YjsClient.ReadAwareness(message)[7].State.ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task An_invalid_update_does_not_break_the_document()
    {
        var a = await JoinAsync();

        Should.Throw<InvalidYjsMessageException>(() => a.Update([1, 2, 3]));

        a.Update(Editor(a).Set("metadata", "name", "Copper"));
        await _sessions.StopAsync(CancellationToken.None);
        _saves.Single().Name.ShouldBe("Copper");
    }
}
