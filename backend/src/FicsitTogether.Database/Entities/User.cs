namespace FicsitTogether.Database.Entities;

public sealed class User
{
    public required Guid Id { get; init; }
    public required string Username { get; init; }
    public required string Auth0Id { get; init; }
    public required Guid RootDirectoryId { get; init; }
    public DateTime CreatedAt { get; init; }
}
