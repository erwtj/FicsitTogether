using FicsitTogether.DtoLib;

namespace FicsitTogether.Api.Collaboration;

/// <summary>What the server can send to an editor. The names are also in <c>frontend/src/editor/utils/projectConnection.ts</c>.</summary>
public interface IProjectClient
{
    /// <summary>The name and color of this connection. The first message after connecting.</summary>
    Task ReceiveIdentity(AwarenessIdentityDto identity);

    /// <summary>A Yjs update with what someone else changed.</summary>
    Task ReceiveUpdate(byte[] update);

    /// <summary>A y-protocols awareness update: who came, left or selected something else.</summary>
    Task ReceiveAwareness(byte[] awareness);
}
