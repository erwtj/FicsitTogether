using System.Text.Json.Serialization;

namespace FicsitTogether.Core.Users;

// These must stay the same as the types in dtolib/src/index.ts

/// <summary>Safe to give to other users.</summary>
public sealed record MinimalUserDto(Guid Id, string Username);

/// <summary>Everything about a user except the Auth0 id.</summary>
public sealed record FullUserDto(
    Guid Id,
    string Username,
    [property: JsonPropertyName("root_directory")] Guid RootDirectoryId,
    [property: JsonPropertyName("created_at")] DateTime CreatedAt);
