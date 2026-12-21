using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Entities;

namespace FicsitTogether.Core.Common;

public sealed class AccessService(IDirectoryRepository directories, IProjectRepository projects)
{
    public async Task<bool> CanEditDirectoryAsync(User user, Guid directoryId, CancellationToken cancellationToken)
    {
        if (user.RootDirectoryId == directoryId) return true;

        var ancestry = await directories.GetAncestryAsync(directoryId, cancellationToken);
        var sharedIds = await directories.GetSharedIdsAsync(user.Id, ancestry.Directories.Select(d => d.Id), cancellationToken);
        return ancestry.CanBeEditedBy(user.Id, sharedIds);
    }

    public async Task<bool> CanEditProjectAsync(User user, Guid projectId, CancellationToken cancellationToken)
    {
        var project = await projects.GetAsync(projectId, cancellationToken);
        return project is not null && await CanEditDirectoryAsync(user, project.DirectoryId, cancellationToken);
    }

    public async Task<bool> IsPublicDirectoryAsync(Guid directoryId, CancellationToken cancellationToken) =>
        (await directories.GetAncestryAsync(directoryId, cancellationToken)).IsPublic;

    public async Task<bool> IsPublicProjectAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var project = await projects.GetAsync(projectId, cancellationToken);
        if (project is null) return false;
        return project.Public || await IsPublicDirectoryAsync(project.DirectoryId, cancellationToken);
    }
}
