using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.IntegrationTests;

public class LoggingTests
{
    /// <summary>Accepts events like Seq does, and remembers them.</summary>
    private sealed class FakeSeq : IAsyncDisposable
    {
        private readonly WebApplication _server;

        private FakeSeq(WebApplication server) => _server = server;

        public ConcurrentQueue<string> Lines { get; } = new();
        public ConcurrentQueue<string?> ApiKeys { get; } = new();

        public string Url => _server.Urls.Single();

        public static async Task<FakeSeq> StartAsync()
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.Configuration.Sources.Clear(); // Otherwise it uses the port in the appsettings.json of the backend
            builder.Logging.ClearProviders();
            var seq = new FakeSeq(builder.Build());
            seq._server.Urls.Add("http://127.0.0.1:0");
            seq._server.MapFallback(async (HttpContext context) =>
            {
                seq.ApiKeys.Enqueue(context.Request.Headers["X-Seq-ApiKey"]);
                using var reader = new StreamReader(context.Request.Body);
                while (await reader.ReadLineAsync() is { } line)
                {
                    if (line.Length > 0) seq.Lines.Enqueue(line);
                }

                context.Response.StatusCode = StatusCodes.Status201Created;
                await context.Response.WriteAsync("{}");
            });
            await seq._server.StartAsync();
            return seq;
        }

        public async Task UntilAsync(string name)
        {
            for (var i = 0; i < 500 && !Named(name).Any(); i++) await Task.Delay(20);
            Named(name).ShouldNotBeEmpty();
        }

        /// <summary>The only event with this name, which is the name of the method that logs it.</summary>
        public JsonElement Single(string name) => Named(name).ShouldHaveSingleItem();

        private List<JsonElement> Named(string name) => Lines
            .Select(line => JsonElement.Parse(line))
            .Where(item => item.TryGetProperty("EventId", out var id) && id.TryGetProperty("Name", out var value) && value.GetString() == name)
            .ToList();

        public ValueTask DisposeAsync() => _server.DisposeAsync();
    }

    /// <summary>The frontend sends several requests at once, so this happens with every new user.</summary>
    [Test]
    public async Task Many_first_requests_at_once_are_not_an_error()
    {
        await using var seq = await FakeSeq.StartAsync();
        await using (var app = new TestApp(await TestEnvironment.CreateDatabaseAsync(), ("Seq:ServerUrl", seq.Url)))
        {
            var pioneer = app.NewPioneer();
            await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => pioneer.IdAsync()));
        }

        await seq.UntilAsync("Stopping");

        seq.Single("UserCreated");
        seq.Lines.Where(line => line.Contains("\"@l\":") && line.Contains("RequestPath")).ShouldBeEmpty();
    }

    [Test]
    public async Task Events_go_to_Seq_with_who_did_it_but_without_secrets()
    {
        await using var seq = await FakeSeq.StartAsync();
        Pioneer owner;
        Guid ownerId, directory, project;

        await using (var app = new TestApp(await TestEnvironment.CreateDatabaseAsync(), ("Seq:ServerUrl", seq.Url), ("Seq:ApiKey", "seq-key")))
        {
            owner = app.NewPioneer();
            ownerId = await owner.IdAsync();
            directory = await owner.CreateDirectoryAsync(name: "Secret directory");
            project = await owner.CreateProjectAsync(directory, "Secret project");

            await using (var editor = await (await owner.OpenEditorAsync(project)).SyncAsync())
            {
                await editor.SendRawAsync([1, 2, 3]);
                await editor.Closed;
            }

            app.Auth0.IsDown = true;
            await owner.DeleteAsync("/api/users/me").ShouldBeAsync(HttpStatusCode.InternalServerError);
        }

        await seq.UntilAsync("Stopping"); // Also the last events have to arrive

        seq.ApiKeys.ShouldAllBe(key => key == "seq-key");
        seq.Single("UserCreated").GetProperty("UserId").GetGuid().ShouldBe(ownerId);
        seq.Single("DirectoryCreated").GetProperty("DirectoryId").GetGuid().ShouldBe(directory);
        seq.Single("ProjectCreated").GetProperty("ProjectId").GetGuid().ShouldBe(project);
        seq.Single("EditorJoined").GetProperty("ProjectId").GetGuid().ShouldBe(project);
        seq.Single("EditorLeft").GetProperty("Editors").GetInt32().ShouldBe(0);
        seq.Single("InvalidMessage").GetProperty("UserId").GetGuid().ShouldBe(ownerId); // From the scope, it is not in the message

        var error = seq.Single("UnexpectedError");
        error.GetProperty("UserId").GetGuid().ShouldBe(ownerId);
        error.GetProperty("@x").GetString()!.ShouldContain("Auth0 is down");

        var everything = string.Join('\n', seq.Lines);
        string[] secrets = [owner.Token, owner.Username, "access_token", "Secret"];
        foreach (var secret in secrets) everything.ShouldNotContain(secret);
    }
}
