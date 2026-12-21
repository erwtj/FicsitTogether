namespace FicsitTogether.Core.Entities;

public sealed class DirectoryShare
{
    public required Guid UserId { get; init; }
    public required Guid DirectoryId { get; init; }
}
