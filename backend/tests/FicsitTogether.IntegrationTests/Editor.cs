using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using FicsitTogether.Api.Collaboration;
using FicsitTogether.DtoLib;
using FicsitTogether.UnitTests.Collaboration;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace FicsitTogether.IntegrationTests;

/// <summary>Does what the editor in the frontend does: connect, synchronize, and send what changes.</summary>
internal sealed class Editor : IAsyncDisposable
{
    private readonly HubConnection _connection;
    private readonly TaskCompletionSource<AwarenessIdentityDto> _identity = new();
    private readonly TaskCompletionSource _closed = new();
    private readonly Channel<byte[]> _changed = Channel.CreateUnbounded<byte[]>();
    private readonly Lock _lock = new();

    private Editor(HubConnection connection)
    {
        _connection = connection;
        connection.On<AwarenessIdentityDto>(nameof(IProjectClient.ReceiveIdentity), identity => _identity.TrySetResult(identity));
        connection.On<byte[]>(nameof(IProjectClient.ReceiveUpdate), update =>
        {
            lock (_lock) Document.Apply(update);
            _changed.Writer.TryWrite(update);
        });
        connection.On<byte[]>(nameof(IProjectClient.ReceiveAwareness), awareness =>
        {
            foreach (var (id, (_, state)) in YjsClient.ReadAwareness(awareness)) Awareness[id] = state;
            _changed.Writer.TryWrite(awareness);
        });
        connection.Closed += _ =>
        {
            _closed.TrySetResult();
            return Task.CompletedTask;
        };
    }

    public YjsClient Document { get; } = new();

    public ConcurrentDictionary<ulong, JsonElement> Awareness { get; } = new();

    public Task<AwarenessIdentityDto> Identity => _identity.Task.WaitAsync(Timeout);

    public Task Closed => _closed.Task.WaitAsync(Timeout);

    private static TimeSpan Timeout => TimeSpan.FromSeconds(10);

    public static async Task<Editor> ConnectAsync(TestApp app, Guid project, string? token)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(app.Server.BaseAddress, $"{ProjectHub.Path}?projectId={project}"), options =>
            {
                options.SkipNegotiation = true;
                options.Transports = HttpTransportType.WebSockets;
                options.WebSocketFactory = async (context, cancellationToken) =>
                {
                    // Like a browser, which can't send headers
                    var url = token is null ? context.Uri : new Uri($"{context.Uri}&access_token={token}");
                    return await app.Server.CreateWebSocketClient().ConnectAsync(url, cancellationToken);
                };
            })
            .AddMessagePackProtocol()
            .Build();

        var editor = new Editor(connection);
        try
        {
            await connection.StartAsync();
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }

        return editor;
    }

    public async Task<Editor> SyncAsync()
    {
        var response = await _connection.InvokeAsync<SyncResponse>(nameof(ProjectHub.Sync), Document.StateVector()).WaitAsync(Timeout);
        byte[] missing;
        lock (_lock)
        {
            Document.Apply(response.Update);
            missing = Document.MissingFor(response.StateVector);
        }

        await SendRawAsync(missing);
        return this;
    }

    public Task SetAsync(string map, string key, JsonNode value)
    {
        byte[] update;
        lock (_lock) update = Document.Set(map, key, value);
        return SendRawAsync(update);
    }

    public Task DeleteAsync(string map, string key)
    {
        byte[] update;
        lock (_lock) update = Document.Delete(map, key);
        return SendRawAsync(update);
    }

    public Task SendRawAsync(byte[] update) => _connection.SendAsync(nameof(ProjectHub.SendUpdate), update);

    public Task SelectAsync(ulong id, ulong clock, params string[] nodes) => _connection.SendAsync(
        nameof(ProjectHub.SendAwareness),
        YjsClient.Awareness(id, clock, new JsonObject { ["selectedNodes"] = new JsonArray([.. nodes.Select(node => JsonValue.Create(node))]) }));

    /// <summary>Waits for messages until this is true.</summary>
    public async Task UntilAsync(Func<Editor, bool> condition)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (true)
        {
            lock (_lock)
            {
                if (condition(this)) return;
            }

            await _changed.Reader.ReadAsync(timeout.Token);
        }
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
