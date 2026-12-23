namespace FicsitTogether.Database.Entities;

public sealed class ProjectDirectory
{
    public required Guid Id { get; init; }

    /// <summary>A root directory is its own parent.</summary>
    public required Guid ParentDirectoryId { get; init; }
    public required Guid OwnerId { get; init; }
    public required string Name { get; init; }
    public bool Public { get; init; }
    public DateTime CreatedAt { get; init; }

    public bool IsRoot => ParentDirectoryId == Id;
}
