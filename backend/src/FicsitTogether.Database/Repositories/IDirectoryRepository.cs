using FicsitTogether.Database.Entities;
using FicsitTogether.DtoLib;

namespace FicsitTogether.Database.Repositories;

public interface IDirectoryRepository
{
    Task<ProjectDirectory?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The directory itself and everything above it, ending with the root directory. Empty when the directory does not exist.</summary>
    Task<IReadOnlyList<ProjectDirectory>> GetAncestryAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Which of the given directories are shared with the user directly, so not through a parent.</summary>
    Task<IReadOnlySet<Guid>> GetSharedIdsAsync(Guid userId, IEnumerable<Guid> directoryIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<DirectoryDto>> GetChildrenAsync(Guid parentId, CancellationToken cancellationToken);
    Task<int> CountChildrenAsync(Guid parentId, CancellationToken cancellationToken);
    Task<int> CountOwnedByAsync(Guid ownerId, CancellationToken cancellationToken);

    Task CreateAsync(ProjectDirectory directory, CancellationToken cancellationToken);
    Task RenameAsync(Guid id, string name, CancellationToken cancellationToken);
    Task SetPublicAsync(Guid id, bool isPublic, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<SharedDirectoryDto>> GetSharedWithUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<MinimalUserInfoDto>> GetUsersWithAccessAsync(Guid directoryId, CancellationToken cancellationToken);
    Task<bool> IsSharedWithAsync(Guid directoryId, Guid userId, CancellationToken cancellationToken);
    Task ShareAsync(Guid directoryId, Guid userId, CancellationToken cancellationToken);

    /// <summary>Returns false when it was not shared with the user.</summary>
    Task<bool> UnshareAsync(Guid directoryId, Guid userId, CancellationToken cancellationToken);
}
