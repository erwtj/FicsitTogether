using System.Text.Json;
using System.Text.Json.Nodes;
using FicsitTogether.Core.Collaboration.Yjs;
using YDotNet.Document;
using YDotNet.Document.Types.Maps;

namespace FicsitTogether.UnitTests.Collaboration;

/// <summary>The document of someone with the editor open. It does the same as the frontend, but with YDotNet.</summary>
internal sealed class YjsClient
{
    private readonly Doc _doc = new();
    private readonly Dictionary<string, Map> _maps;
    private byte[]? _lastChange;

    public YjsClient()
    {
        _maps = new[] { "nodes", "edges", "metadata" }.ToDictionary(name => name, name => _doc.Map(name));
        _doc.ObserveUpdatesV1(change => _lastChange = change.Update);
    }

    /// <returns>The update to send to the server.</returns>
    public byte[] Set(string map, string key, JsonNode value) =>
        Change(transaction => _maps[map].Insert(transaction, key, YjsJson.ToInput(JsonSerializer.SerializeToElement(value))));

    /// <returns>The update to send to the server.</returns>
    public byte[] Delete(string map, string key) => Change(transaction => _maps[map].Remove(transaction, key));

    public void Apply(byte[] update) => Change(transaction => transaction.ApplyV1(update));

    public byte[] StateVector()
    {
        using var transaction = _doc.ReadTransaction();
        return transaction.StateVectorV1();
    }

    /// <summary>Everything that someone with this state vector is missing.</summary>
    public byte[] MissingFor(byte[] stateVector)
    {
        using var transaction = _doc.ReadTransaction();
        return transaction.StateDiffV1(stateVector);
    }

    public IReadOnlyList<string> Keys(string map)
    {
        using var transaction = _doc.ReadTransaction();
        return _maps[map].Iterate(transaction).Select(entry => entry.Key).Order().ToList();
    }

    public JsonElement? Get(string map, string key)
    {
        using var transaction = _doc.ReadTransaction();
        return _maps[map].Get(transaction, key) is { } value ? YjsJson.ToJson(value) : null;
    }

    /// <summary>What the editor sends when someone selects something else.</summary>
    public static byte[] Awareness(ulong id, ulong clock, JsonNode? state)
    {
        var writer = new YjsWriter();
        writer.WriteVarUint(1);
        writer.WriteVarUint(id);
        writer.WriteVarUint(clock);
        writer.WriteString(state?.ToJsonString() ?? "null");
        return writer.ToArray();
    }

    public static Dictionary<ulong, (ulong Clock, JsonElement State)> ReadAwareness(byte[] message)
    {
        var reader = new YjsReader(message);
        var clients = new Dictionary<ulong, (ulong, JsonElement)>();
        for (var count = reader.ReadVarUint(); count > 0; count--)
        {
            clients[reader.ReadVarUint()] = (reader.ReadVarUint(), JsonElement.Parse(reader.ReadString()));
        }

        return clients;
    }

    private byte[] Change(Action<YDotNet.Document.Transactions.Transaction> change)
    {
        _lastChange = null;
        using (var transaction = _doc.WriteTransaction()) change(transaction);
        return _lastChange ?? [];
    }
}
