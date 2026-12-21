using FicsitTogether.Core.Projects;

namespace FicsitTogether.Core.Directories;

// These must stay the same as the types in dtolib/src/index.ts

/// <param name="Owner">Id of the owner, or an empty string in public requests.</param>
public sealed record DirectoryDto(Guid Id, string Name, string Owner, Guid ParentDirectoryId, bool Public);

public sealed record DirectoryTreeDto(Guid Id, string Name);

public sealed record DirectoryContentDto(
    Guid Id,
    string Name,
    string Owner,
    Guid ParentDirectoryId,
    bool Public,
    IReadOnlyList<DirectoryDto> SubDirectories,
    IReadOnlyList<ProjectDto> Projects,
    IReadOnlyList<DirectoryTreeDto> DirectoryTree);

public sealed record SharedDirectoryDto(
    Guid Id,
    string Name,
    Guid ParentDirectoryId,
    bool Public,
    string OwnerUsername,
    Guid OwnerId);

public sealed record TotalCountsDto(int TotalProjects, int TotalDirectories);
