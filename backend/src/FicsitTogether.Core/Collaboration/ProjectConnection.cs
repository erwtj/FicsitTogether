using FicsitTogether.DtoLib;

namespace FicsitTogether.Core.Collaboration;

/// <summary>
/// One editor that is connected to a project. The same user can have several. Every method can throw
/// <see cref="Yjs.InvalidYjsMessageException"/>, after which the connection should be closed.
/// </summary>
public sealed class ProjectConnection
{
    private readonly ProjectSession _session;

    internal ProjectConnection(ProjectSession session, string connectionId, AwarenessIdentityDto identity)
    {
        _session = session;
        ConnectionId = connectionId;
        Identity = identity;
    }

    public string ConnectionId { get; }

    /// <summary>What the others in the project get to see.</summary>
    public AwarenessIdentityDto Identity { get; }

    /// <summary>The id of this client in the awareness, which it chooses itself.</summary>
    internal ulong? AwarenessId { get; set; }

    /// <summary>Everything that the client does not have yet, and the state vector of the server.</summary>
    public (byte[] Update, byte[] StateVector) GetMissing(byte[] stateVector) => _session.GetMissing(stateVector);

    public void Update(byte[] update) => _session.Update(this, update);

    public void UpdateAwareness(byte[] awareness) => _session.UpdateAwareness(this, awareness);

    public void Leave() => _session.Leave(this);
}
