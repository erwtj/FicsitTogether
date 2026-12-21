using System.Runtime.Serialization;
using FicsitTogether.Core.Collaboration;

namespace FicsitTogether.Api.Collaboration;

/// <summary>What the server can send to an editor. The names are also in <c>frontend/src/editor/utils/projectConnection.ts</c>.</summary>
public interface IProjectClient
{
    /// <summary>The name and color of this connection. The first message after connecting.</summary>
    Task ReceiveIdentity(IdentityMessage identity);

    /// <summary>A Yjs update with what someone else changed.</summary>
    Task ReceiveUpdate(byte[] update);

    /// <summary>A y-protocols awareness update: who came, left or selected something else.</summary>
    Task ReceiveAwareness(byte[] awareness);
}

// MessagePack uses the names in here, without them the frontend would get upper case ones

[DataContract]
public sealed record IdentityMessage(
    [property: DataMember(Name = "user")] IdentityUser User,
    [property: DataMember(Name = "color")] string Color)
{
    public static IdentityMessage From(AwarenessIdentity identity) =>
        new(new IdentityUser(identity.User.Id.ToString(), identity.User.Username), identity.Color);
}

[DataContract]
public sealed record IdentityUser(
    [property: DataMember(Name = "id")] string Id,
    [property: DataMember(Name = "username")] string Username);

/// <param name="Update">Everything that the client does not have yet.</param>
/// <param name="StateVector">What the server has, so the client can send what is missing here.</param>
[DataContract]
public sealed record SyncResponse(
    [property: DataMember(Name = "update")] byte[] Update,
    [property: DataMember(Name = "stateVector")] byte[] StateVector);
