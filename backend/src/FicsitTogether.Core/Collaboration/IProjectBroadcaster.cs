using FicsitTogether.DtoLib;

namespace FicsitTogether.Core.Collaboration;

/// <summary>
/// Sends messages to connections. These methods must not wait until a message has arrived, but have to keep the order:
/// they are called while the project is locked.
/// </summary>
public interface IProjectBroadcaster
{
    void SendIdentity(string connectionId, AwarenessIdentityDto identity);
    void SendUpdate(IReadOnlyList<string> connectionIds, byte[] update);
    void SendAwareness(IReadOnlyList<string> connectionIds, byte[] awareness);
}
