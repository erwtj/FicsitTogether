using System.Text.Json;
using FicsitTogether.Core.Collaboration.Yjs;
using FicsitTogether.Database.Entities;
using YDotNet.Document;
using YDotNet.Document.Cells;
using YDotNet.Document.Options;
using YDotNet.Document.Transactions;
using YDotNet.Document.Types.Events;
using YDotNet.Document.Types.Maps;

namespace FicsitTogether.Core.Collaboration;

/// <summary>What has to be saved. The chart is whatever the clients made of it, so it still has to be sanitized.</summary>
internal sealed record DocumentContent(string Name, string Description, IReadOnlyList<JsonElement> Nodes, IReadOnlyList<JsonElement> Edges);

/// <summary>
/// The Yjs document of a project: a map of nodes, a map of edges and the metadata. It is not thread safe, and only one
/// transaction can exist at a time.
/// </summary>
internal sealed class ProjectDocument : IDisposable
{
    private readonly Doc _doc;
    private readonly Map _nodes;
    private readonly Map _edges;
    private readonly Map _metadata;
    private readonly IDisposable[] _subscriptions;
    private byte[]? _lastChange;

    // What RemoveDanglingEdges has to look at. Checking 5000 edges after every change would take too long
    private bool _checkAllEdges = true;
    private readonly HashSet<string> _edgesToCheck = [];

    public ProjectDocument(Project? project)
    {
        _doc = new Doc(new DocOptions { Guid = project?.Id.ToString() });
        _nodes = _doc.Map("nodes");
        _edges = _doc.Map("edges");
        _metadata = _doc.Map("metadata");

        using (var transaction = _doc.WriteTransaction())
        {
            Load(transaction, project);
        }

        // Called by native code, where an exception takes down the process. So these only remember what changed
        _subscriptions =
        [
            _doc.ObserveUpdatesV1(change => _lastChange = change.Update),
            _nodes.Observe(change => _checkAllEdges |= change.Keys.Any(key => key.Tag == EventKeyChangeTag.Remove)),
            _edges.Observe(change => _edgesToCheck.UnionWith(change.Keys.Where(key => key.Tag != EventKeyChangeTag.Remove).Select(key => key.Key))),
        ];
    }

    /// <returns>What changed, or null when there was nothing new. For example when a client repeats what is already known.</returns>
    /// <exception cref="InvalidYjsMessageException">The update is not valid.</exception>
    public byte[]? Apply(byte[] update)
    {
        YjsValidator.ValidateUpdate(update);

        return Change(transaction =>
        {
            var result = transaction.ApplyV1(update);
            if (result != TransactionUpdateResult.Ok) throw new InvalidYjsMessageException($"The update can't be applied: {result}.");
        });
    }

    /// <summary>Everything that someone with this state vector does not have yet, and our own state vector.</summary>
    /// <exception cref="InvalidYjsMessageException">The state vector is not valid.</exception>
    public (byte[] Update, byte[] StateVector) GetMissing(byte[] stateVector)
    {
        YjsValidator.ValidateStateVector(stateVector);

        using var transaction = _doc.ReadTransaction();
        return (transaction.StateDiffV1(stateVector), transaction.StateVectorV1());
    }

    /// <summary>
    /// Removes edges of which a node is gone. This happens when someone deletes a node while someone else connects or
    /// edits one of its edges. Nobody can see such an edge, but it does count in the calculations, and it is never saved.
    /// </summary>
    /// <returns>What changed, or null when there were no such edges.</returns>
    public byte[]? RemoveDanglingEdges() => Change(transaction =>
    {
        // An earlier message is missing. Deletions are already applied but not the new values that go with them, so nodes
        // can seem to be gone until the client sends it again
        if (transaction.HasPendingUpdates()) return;

        var nodeIds = new Dictionary<string, bool>();
        bool Exists(string nodeId) =>
            nodeIds.TryGetValue(nodeId, out var exists) ? exists : nodeIds[nodeId] = _nodes.Get(transaction, nodeId) is not null;

        var edges = _checkAllEdges
            ? _edges.Iterate(transaction).Select(edge => (edge.Key, Value: (Output?)edge.Value))
            : _edgesToCheck.Select(id => (Key: id, Value: _edges.Get(transaction, id)));
        var dangling = edges
            .Where(edge => edge.Value is { } value && (!IsConnected(value, "source", Exists) || !IsConnected(value, "target", Exists)))
            .Select(edge => edge.Key)
            .ToList();

        _checkAllEdges = false;
        _edgesToCheck.Clear();
        foreach (var id in dangling) _edges.Remove(transaction, id);
    });

    public DocumentContent Read()
    {
        using var transaction = _doc.ReadTransaction();
        return new DocumentContent(
            ReadText(transaction, "name"),
            ReadText(transaction, "description"),
            ReadValues(transaction, _nodes),
            ReadValues(transaction, _edges));
    }

    public void Dispose()
    {
        foreach (var subscription in _subscriptions) subscription.Dispose();
        _doc.Dispose();
    }

    private byte[]? Change(Action<Transaction> change)
    {
        _lastChange = null;
        using (var transaction = _doc.WriteTransaction())
        {
            change(transaction);
        } // The change is reported here, when the transaction ends

        return _lastChange;
    }

    private void Load(Transaction transaction, Project? project)
    {
        if (project?.Chart.ValueKind == JsonValueKind.Object)
        {
            LoadValues(transaction, _nodes, project.Chart, "nodes");
            LoadValues(transaction, _edges, project.Chart, "edges");
        }

        _metadata.Insert(transaction, "name", Input.String(project?.Name ?? ""));
        _metadata.Insert(transaction, "description", Input.String(project?.Description ?? ""));
        _metadata.Insert(transaction, "directoryId", Input.String(project?.DirectoryId.ToString() ?? ""));
    }

    private static void LoadValues(Transaction transaction, Map map, JsonElement chart, string name)
    {
        if (!chart.TryGetProperty(name, out var values) || values.ValueKind != JsonValueKind.Array) return;

        foreach (var value in values.EnumerateArray())
        {
            if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                map.Insert(transaction, id.GetString()!, YjsJson.ToInput(value));
        }
    }

    private static bool IsConnected(Output edge, string end, Func<string, bool> nodeExists) =>
        edge.Tag == OutputTag.JsonObject
        && edge.JsonObject.TryGetValue(end, out var nodeId)
        && nodeId.Tag == OutputTag.String
        && nodeExists(nodeId.String);

    private string ReadText(Transaction transaction, string key) =>
        _metadata.Get(transaction, key) is { Tag: OutputTag.String } text ? text.String : "";

    private static List<JsonElement> ReadValues(Transaction transaction, Map map) =>
        map.Iterate(transaction).Select(entry => YjsJson.ToJson(entry.Value)).ToList();
}
