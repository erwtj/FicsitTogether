using System.Text.Json;
using FicsitTogether.DtoLib;

namespace FicsitTogether.Database.Entities;

public sealed class Project
{
    public required Guid Id { get; init; }
    public required Guid DirectoryId { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }

    /// <summary>
    /// Everything we write comes from a <see cref="ChartDataDto"/>, but charts are returned exactly as they are stored.
    /// Old ones can have a different shape, and those must not make a project unreadable.
    /// </summary>
    public required JsonElement Chart { get; init; }
    public bool Public { get; init; }
    public DateTime CreatedAt { get; init; }
}
