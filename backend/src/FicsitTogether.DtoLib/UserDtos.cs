using System.Runtime.Serialization;
using System.Text.Json.Serialization;

namespace FicsitTogether.DtoLib;

// These must stay the same as the types in dtolib/src/index.ts

/// <summary>Safe to give to other users. The names are for MessagePack, see <see cref="AwarenessIdentityDto"/>.</summary>
[DataContract]
public sealed record MinimalUserInfoDto(
    [property: DataMember(Name = "id")] Guid Id,
    [property: DataMember(Name = "username")] string Username);

/// <summary>Everything about a user except the Auth0 id.</summary>
public sealed record FullUserInfoDto(
    Guid Id,
    string Username,
    [property: JsonPropertyName("root_directory")] Guid RootDirectoryId,
    [property: JsonPropertyName("created_at")] DateTime CreatedAt);
