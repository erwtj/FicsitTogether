using System.Runtime.Serialization;

namespace FicsitTogether.DtoLib;

/// <summary>The answer of the hub to <c>Sync</c>. The frontend has the same type in <c>editor/utils/projectConnection.ts</c>.</summary>
/// <param name="Update">Everything that the client does not have yet.</param>
/// <param name="StateVector">What the server has, so the client can send what is missing here.</param>
[DataContract]
public sealed record SyncResponse(
    [property: DataMember(Name = "update")] byte[] Update,
    [property: DataMember(Name = "stateVector")] byte[] StateVector);
