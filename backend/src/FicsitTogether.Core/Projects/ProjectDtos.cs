using System.Text.Json;

namespace FicsitTogether.Core.Projects;

// These must stay the same as the types in dtolib/src/index.ts

public sealed record ProjectDto(Guid Id, Guid DirectoryId, string Name, string Description, bool Public);

public sealed record PublicProjectDto(Guid Id, Guid DirectoryId, string Name, string Description, JsonElement Chart);
