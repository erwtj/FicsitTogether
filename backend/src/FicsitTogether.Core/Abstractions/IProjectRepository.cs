using System.Text.Json;
using FicsitTogether.Core.Charts;
using FicsitTogether.Core.Entities;
using FicsitTogether.Core.Projects;

namespace FicsitTogether.Core.Abstractions;

/// <summary>A chart can be megabytes, so it is only read by the methods that say so.</summary>
public interface IProjectRepository
{
    Task<ProjectDto?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<Project?> GetWithChartAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProjectDto>> GetInDirectoryAsync(Guid directoryId, CancellationToken cancellationToken);

    /// <summary>The charts of all projects in a directory and everything below it.</summary>
    Task<IReadOnlyList<JsonElement>> GetChartsRecursiveAsync(Guid directoryId, CancellationToken cancellationToken);

    Task<int> CountInDirectoryAsync(Guid directoryId, CancellationToken cancellationToken);

    /// <summary>All projects in directories of this user, also the ones that someone else made there.</summary>
    Task<int> CountOwnedByAsync(Guid ownerId, CancellationToken cancellationToken);

    Task CreateAsync(Project project, CancellationToken cancellationToken);

    /// <summary>One query, so the chart can't end up with the name and description of another save.</summary>
    Task SaveContentAsync(Guid id, string name, string description, ChartData chart, CancellationToken cancellationToken);
    Task SetPublicAsync(Guid id, bool isPublic, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
