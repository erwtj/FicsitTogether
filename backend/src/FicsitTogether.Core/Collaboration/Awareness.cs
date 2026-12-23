using FicsitTogether.Core.Collaboration.Yjs;

namespace FicsitTogether.Core.Collaboration;

/// <summary>
/// Who is connected and what they have selected, like <c>Awareness</c> of y-protocols. Every client chooses an id, and
/// raises its clock with every change, so an old message can't replace a newer one. States are JSON.
/// Clients that are silent stay in here: someone is online for as long as their connection exists.
/// </summary>
internal sealed class Awareness
{
    private readonly Dictionary<ulong, (ulong Clock, string? State)> _clients = [];

    /// <summary>Returns the update for the other clients, or null when there is nothing new.</summary>
    /// <param name="state">Null when the client goes offline.</param>
    public byte[]? Set(ulong id, ulong clock, string? state)
    {
        var (currentClock, currentState) = _clients.GetValueOrDefault(id);
        var isNewer = clock > currentClock || (clock == currentClock && state is null && currentState is not null);
        if (!isNewer) return null;

        _clients[id] = (clock, state);
        return state == currentState ? null : Encode([id]);
    }

    /// <summary>Returns the update for the other clients, or null when this client was not online.</summary>
    public byte[]? Remove(ulong id)
    {
        if (_clients.GetValueOrDefault(id) is not (var clock, not null)) return null;

        _clients[id] = (clock, null);
        return Encode([id]);
    }

    /// <summary>Everyone who is online, for a client that just connected.</summary>
    public byte[] EncodeAll() => Encode(_clients.Where(client => client.Value.State is not null).Select(client => client.Key).ToList());

    private byte[] Encode(IReadOnlyCollection<ulong> ids)
    {
        var writer = new YjsWriter();
        writer.WriteVarUint((ulong)ids.Count);
        foreach (var id in ids)
        {
            var (clock, state) = _clients[id];
            writer.WriteVarUint(id);
            writer.WriteVarUint(clock);
            writer.WriteString(state ?? "null");
        }

        return writer.ToArray();
    }
}
