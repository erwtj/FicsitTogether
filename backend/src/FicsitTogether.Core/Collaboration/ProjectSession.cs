using System.Text.Json;
using FicsitTogether.Core.Charts;
using FicsitTogether.Database.Entities;
using FicsitTogether.DtoLib;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Collaboration;

/// <summary>
/// A project that is open in at least one editor, or that still has changes to save. There is only one session per
/// project, so there is one copy of the document and at most one running save.
/// </summary>
internal sealed class ProjectSession
{
    /// <summary>Save once nobody has changed anything for this long.</summary>
    internal static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(2);

    /// <summary>But don't wait longer than this when people keep editing.</summary>
    internal static readonly TimeSpan MaxSaveDelay = TimeSpan.FromSeconds(10);

    /// <summary>Doubles with every failed attempt.</summary>
    internal static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);
    internal static readonly TimeSpan MaxRetryDelay = TimeSpan.FromMinutes(1);

    /// <summary>The next save waits for the running one, so it must not hang on a dead connection.</summary>
    private static readonly TimeSpan SaveTimeout = TimeSpan.FromSeconds(30);

    private readonly Lock _lock = new();
    private readonly Guid _projectId;
    private readonly ProjectDocument _document;
    private readonly Awareness _awareness = new();
    private readonly List<ProjectConnection> _connections = [];
    private readonly IProjectBroadcaster _broadcaster;
    private readonly SaveProject _save;
    private readonly Action<ProjectSession> _onClosed;
    private readonly ChartSanitizer _sanitizer;
    private readonly TimeProvider _time;
    private readonly ILogger<ProjectSession> _logger;
    private readonly ITimer _saveTimer;

    private DateTimeOffset? _dirtySince; // Time of the first change that is not saved yet, null when everything is saved
    private Task? _saving;
    private int _failedSaves; // In a row
    private bool _closed;

    public delegate Task SaveProject(Guid projectId, string name, string description, ChartDataDto chart, CancellationToken cancellationToken);

    /// <param name="onClosed">Called when everyone has left and everything is saved. The session can't be used anymore.</param>
    public ProjectSession(
        Guid projectId,
        Project? project,
        IProjectBroadcaster broadcaster,
        SaveProject save,
        Action<ProjectSession> onClosed,
        ChartSanitizer sanitizer,
        TimeProvider time,
        ILogger<ProjectSession> logger)
    {
        _projectId = projectId;
        _broadcaster = broadcaster;
        _save = save;
        _onClosed = onClosed;
        _sanitizer = sanitizer;
        _time = time;
        _logger = logger;
        _document = new ProjectDocument(project);

        // Otherwise the timer remembers who opened the project first, and every save would be logged as part of their request
        using var _ = ExecutionContext.SuppressFlow();
        _saveTimer = time.CreateTimer(_ => _ = SaveAsync(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <returns>Null when the session was closed in the meantime, so the project has to be loaded again.</returns>
    public ProjectConnection? Join(string connectionId, User user)
    {
        lock (_lock)
        {
            if (_closed) return null;

            var color = ConnectionColor.Pick(_connections.Select(other => other.Identity.Color).ToHashSet());
            var connection = new ProjectConnection(this, connectionId, new AwarenessIdentityDto(new MinimalUserInfoDto(user.Id, user.Username), color));
            _connections.Add(connection);
            _logger.EditorJoined(user.Id, _projectId, _connections.Count);

            _broadcaster.SendIdentity(connectionId, connection.Identity);
            _broadcaster.SendAwareness([connectionId], _awareness.EncodeAll());
            return connection;
        }
    }

    public void Leave(ProjectConnection connection)
    {
        lock (_lock)
        {
            if (!_connections.Remove(connection)) return;
            _logger.EditorLeft(connection.Identity.User.Id, _projectId, _connections.Count);

            if (connection.AwarenessId is { } id && _awareness.Remove(id) is { } update)
                _broadcaster.SendAwareness(ConnectionIds(), update);

            if (_connections.Count > 0) return;

            ScheduleSave(); // Right away, there is nobody left to wait for
            CloseIfUnused();
        }
    }

    public (byte[] Update, byte[] StateVector) GetMissing(byte[] stateVector)
    {
        lock (_lock)
        {
            return _document.GetMissing(stateVector);
        }
    }

    public void Update(ProjectConnection connection, byte[] update)
    {
        lock (_lock)
        {
            if (!_connections.Contains(connection)) return;

            if (_document.Apply(update) is not { } change) return;
            OnChanged(change, ConnectionIds(except: connection));

            if (_document.RemoveDanglingEdges() is { } removal) OnChanged(removal, ConnectionIds());
        }
    }

    /// <summary>A client can only change its own state, so it can't remove others or pretend to be them.</summary>
    public void UpdateAwareness(ProjectConnection connection, byte[] message)
    {
        if (AwarenessMessage.Parse(message) is not { } parsed) return;

        lock (_lock)
        {
            if (!_connections.Contains(connection)) return;

            if (connection.AwarenessId is null)
            {
                if (_connections.Any(other => other.AwarenessId == parsed.AwarenessId)) return;
                connection.AwarenessId = parsed.AwarenessId;
            }
            if (connection.AwarenessId != parsed.AwarenessId) return;

            var state = parsed.SelectedNodes is null
                ? null
                : JsonSerializer.Serialize(new AwarenessStateDto(connection.Identity.User, connection.Identity.Color, parsed.SelectedNodes), JsonSerializerOptions.Web);

            if (_awareness.Set(parsed.AwarenessId, parsed.Clock, state) is { } update)
                _broadcaster.SendAwareness(ConnectionIds(except: connection), update);
        }
    }

    /// <summary>Saves until there is nothing left to save.</summary>
    public async Task FlushAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Task saving;
            lock (_lock)
            {
                if (_closed || (_saving is null && _dirtySince is null)) return;
                saving = SaveAsync();
            }

            await saving.WaitAsync(cancellationToken);
            if (Volatile.Read(ref _failedSaves) > 0) await Task.Delay(TimeSpan.FromMilliseconds(500), _time, cancellationToken);
        }
    }

    private void OnChanged(byte[] change, List<string> receivers)
    {
        _broadcaster.SendUpdate(receivers, change);
        _dirtySince ??= _time.GetUtcNow();
        ScheduleSave();
    }

    private List<string> ConnectionIds(ProjectConnection? except = null) =>
        _connections.Where(connection => connection != except).Select(connection => connection.ConnectionId).ToList();

    private void ScheduleSave()
    {
        if (_dirtySince is not { } dirtySince || _saving is not null) return; // A running save schedules the next one when it is done

        TimeSpan delay;
        if (_failedSaves > 0)
            delay = TimeSpan.FromTicks(Math.Min(RetryDelay.Ticks << Math.Min(_failedSaves - 1, 10), MaxRetryDelay.Ticks));
        else if (_connections.Count == 0)
            delay = TimeSpan.Zero;
        else
            delay = TimeSpan.FromTicks(Math.Clamp((dirtySince + MaxSaveDelay - _time.GetUtcNow()).Ticks, 0, SaveDelay.Ticks));

        _saveTimer.Change(delay, Timeout.InfiniteTimeSpan);
    }

    private Task SaveAsync()
    {
        lock (_lock)
        {
            if (_closed) return Task.CompletedTask;
            _saveTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return _saving ??= Task.Run(WriteAsync);
        }
    }

    private async Task WriteAsync()
    {
        try
        {
            DocumentContent content;
            lock (_lock)
            {
                // Changes from here on are for the next save
                _dirtySince = null;
                content = _document.Read();
            }

            var chart = _sanitizer.Sanitize(content.Nodes, content.Edges);
            if (chart.Nodes.Count != content.Nodes.Count || chart.Edges.Count != content.Edges.Count)
            {
                _logger.InvalidContentSkipped(_projectId, content.Nodes.Count - chart.Nodes.Count, content.Edges.Count - chart.Edges.Count);
            }

            using var timeout = new CancellationTokenSource(SaveTimeout, _time);
            await _save(
                _projectId,
                CleanText(content.Name, Limits.MaxNameLength),
                CleanText(content.Description, Limits.MaxDescriptionLength),
                chart,
                timeout.Token);

            Volatile.Write(ref _failedSaves, 0);
            _logger.ProjectSaved(_projectId, chart.Nodes.Count, chart.Edges.Count);
        }
        catch (Exception exception)
        {
            lock (_lock)
            {
                _dirtySince ??= _time.GetUtcNow();
                _failedSaves++;
            }
            _logger.SaveFailed(exception, _projectId, _failedSaves);
        }

        lock (_lock)
        {
            _saving = null;
            ScheduleSave();
            CloseIfUnused();
        }
    }

    /// <summary>PostgreSQL can't store null characters or half of an emoji, they would make every save fail.</summary>
    private static string CleanText(string text, int maxLength)
    {
        text = text.Replace("\0", "");
        if (text.Length <= maxLength) return text;
        return text[..(char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength)];
    }

    private void CloseIfUnused()
    {
        if (_closed || _connections.Count > 0 || _saving is not null || _dirtySince is not null) return;

        _closed = true;
        _saveTimer.Dispose();
        _document.Dispose();
        _onClosed(this);
    }
}
