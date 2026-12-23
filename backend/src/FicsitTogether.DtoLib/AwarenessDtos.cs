using System.Runtime.Serialization;

namespace FicsitTogether.DtoLib;

// These must stay the same as the types in dtolib/src/index.ts. An identity is also sent with MessagePack, which uses the
// names in the attributes. Without them the frontend would get upper case ones

/// <summary>
/// Who a connection belongs to. Someone with two tabs open has two of these, each with its own color. Everyone in the
/// project can see this, so never add more of a user than the id and username.
/// </summary>
[DataContract]
public sealed record AwarenessIdentityDto(
    [property: DataMember(Name = "user")] MinimalUserInfoDto User,
    [property: DataMember(Name = "color")] string Color);

/// <summary>What everyone in a project knows about each other.</summary>
public sealed record AwarenessStateDto(MinimalUserInfoDto User, string Color, IReadOnlyList<string> SelectedNodes);
