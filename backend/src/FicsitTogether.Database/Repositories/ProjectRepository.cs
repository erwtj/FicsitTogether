using System.Text.Json;
using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Charts;
using FicsitTogether.Core.Entities;
using FicsitTogether.Core.Projects;
using Microsoft.EntityFrameworkCore;

namespace FicsitTogether.Database.Repositories;

internal sealed class ProjectRepository(AppDbContext db) : IProjectRepository
{
    private IQueryable<Project> Projects => db.Projects.AsNoTracking();

    public Task<ProjectDto?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Projects.Where(project => project.Id == id)
            .Select(project => new ProjectDto(project.Id, project.DirectoryId, project.Name, project.Description, project.Public))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Project?> GetWithChartAsync(Guid id, CancellationToken cancellationToken) =>
        Projects.SingleOrDefaultAsync(project => project.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ProjectDto>> GetInDirectoryAsync(Guid directoryId, CancellationToken cancellationToken) =>
        await Projects.Where(project => project.DirectoryId == directoryId)
            .OrderBy(project => project.CreatedAt).ThenBy(project => project.Id)
            .Select(project => new ProjectDto(project.Id, project.DirectoryId, project.Name, project.Description, project.Public))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<JsonElement>> GetChartsRecursiveAsync(Guid directoryId, CancellationToken cancellationToken) =>
        await db.Projects.FromSql($"""
            WITH RECURSIVE below(id) AS (
                SELECT id FROM directories WHERE id = {directoryId.ToString()}
                UNION -- Not UNION ALL, because a root directory is its own child
                SELECT child.id FROM directories child INNER JOIN below ON child.parent_directory = below.id
            )
            SELECT * FROM projects WHERE parent_directory IN (SELECT id FROM below)
            """).Select(project => project.Chart).ToListAsync(cancellationToken);

    public Task<int> CountInDirectoryAsync(Guid directoryId, CancellationToken cancellationToken) =>
        Projects.CountAsync(project => project.DirectoryId == directoryId, cancellationToken);

    public Task<int> CountOwnedByAsync(Guid ownerId, CancellationToken cancellationToken) =>
        Projects.CountAsync(project => db.Directories.Any(directory => directory.Id == project.DirectoryId && directory.OwnerId == ownerId), cancellationToken);

    public async Task CreateAsync(Project project, CancellationToken cancellationToken)
    {
        db.Projects.Add(project);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveContentAsync(Guid id, string name, string description, ChartData chart, CancellationToken cancellationToken)
    {
        var json = chart.ToJson();
        return Projects.Where(project => project.Id == id).ExecuteUpdateAsync(update => update
            .SetProperty(project => project.Chart, json)
            .SetProperty(project => project.Name, name)
            .SetProperty(project => project.Description, description), cancellationToken);
    }

    public Task SetPublicAsync(Guid id, bool isPublic, CancellationToken cancellationToken) =>
        Projects.Where(project => project.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(project => project.Public, isPublic), cancellationToken);

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        Projects.Where(project => project.Id == id).ExecuteDeleteAsync(cancellationToken);
}
