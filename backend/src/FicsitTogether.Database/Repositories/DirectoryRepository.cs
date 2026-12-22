using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Directories;
using FicsitTogether.Core.Entities;
using FicsitTogether.Core.Users;
using Microsoft.EntityFrameworkCore;

namespace FicsitTogether.Database.Repositories;

internal sealed class DirectoryRepository(AppDbContext db) : IDirectoryRepository
{
    private IQueryable<ProjectDirectory> Directories => db.Directories.AsNoTracking();

    public Task<ProjectDirectory?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Directories.SingleOrDefaultAsync(directory => directory.Id == id, cancellationToken);

    public async Task<DirectoryAncestry> GetAncestryAsync(Guid id, CancellationToken cancellationToken)
    {
        // Entity Framework has no recursive queries. This one stops at the root directory, which is its own parent
        var directories = await db.Directories.FromSql($"""
            WITH RECURSIVE ancestry AS (
                SELECT * FROM directories WHERE id = {id.ToString()}
                UNION ALL
                SELECT parent.*
                FROM directories parent
                    INNER JOIN ancestry child ON parent.id = child.parent_directory
                WHERE child.id != child.parent_directory
            )
            SELECT * FROM ancestry
            """).AsNoTracking().ToDictionaryAsync(directory => directory.Id, cancellationToken);

        // The database does not promise any order
        var path = new List<ProjectDirectory>();
        for (var next = directories.GetValueOrDefault(id); next is not null; next = next.IsRoot ? null : directories.GetValueOrDefault(next.ParentDirectoryId))
        {
            path.Add(next);
        }

        return new DirectoryAncestry(path);
    }

    public async Task<IReadOnlySet<Guid>> GetSharedIdsAsync(Guid userId, IEnumerable<Guid> directoryIds, CancellationToken cancellationToken) =>
        await db.DirectoryShares
            .Where(share => share.UserId == userId && directoryIds.Contains(share.DirectoryId))
            .Select(share => share.DirectoryId)
            .ToHashSetAsync(cancellationToken);

    public async Task<IReadOnlyList<DirectoryDto>> GetChildrenAsync(Guid parentId, CancellationToken cancellationToken) =>
        await Children(parentId)
            .OrderBy(directory => directory.CreatedAt).ThenBy(directory => directory.Id)
            .Select(directory => new DirectoryDto(directory.Id, directory.Name, directory.OwnerId.ToString(), directory.ParentDirectoryId, directory.Public))
            .ToListAsync(cancellationToken);

    public Task<int> CountChildrenAsync(Guid parentId, CancellationToken cancellationToken) =>
        Children(parentId).CountAsync(cancellationToken);

    public Task<int> CountOwnedByAsync(Guid ownerId, CancellationToken cancellationToken) =>
        Directories.CountAsync(directory => directory.OwnerId == ownerId, cancellationToken);

    public async Task CreateAsync(ProjectDirectory directory, CancellationToken cancellationToken)
    {
        db.Directories.Add(directory);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task RenameAsync(Guid id, string name, CancellationToken cancellationToken) =>
        Directories.Where(directory => directory.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(directory => directory.Name, name), cancellationToken);

    public Task SetPublicAsync(Guid id, bool isPublic, CancellationToken cancellationToken) =>
        Directories.Where(directory => directory.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(directory => directory.Public, isPublic), cancellationToken);

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        Directories.Where(directory => directory.Id == id).ExecuteDeleteAsync(cancellationToken);

    public async Task<IReadOnlyList<SharedDirectoryDto>> GetSharedWithUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await (
            from share in db.DirectoryShares
            join directory in db.Directories on share.DirectoryId equals directory.Id
            join owner in db.Users on directory.OwnerId equals owner.Id
            where share.UserId == userId
            orderby directory.CreatedAt, directory.Id
            select new SharedDirectoryDto(directory.Id, directory.Name, directory.ParentDirectoryId, directory.Public, owner.Username, owner.Id)
        ).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MinimalUserDto>> GetUsersWithAccessAsync(Guid directoryId, CancellationToken cancellationToken) =>
        await (
            from share in db.DirectoryShares
            join user in db.Users on share.UserId equals user.Id
            join directory in db.Directories on share.DirectoryId equals directory.Id
            where share.DirectoryId == directoryId && share.UserId != directory.OwnerId
            select new MinimalUserDto(user.Id, user.Username)
        ).ToListAsync(cancellationToken);

    public Task<bool> IsSharedWithAsync(Guid directoryId, Guid userId, CancellationToken cancellationToken) =>
        Shares(directoryId, userId).AnyAsync(cancellationToken);

    public async Task ShareAsync(Guid directoryId, Guid userId, CancellationToken cancellationToken)
    {
        db.DirectoryShares.Add(new DirectoryShare { DirectoryId = directoryId, UserId = userId });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> UnshareAsync(Guid directoryId, Guid userId, CancellationToken cancellationToken) =>
        await Shares(directoryId, userId).ExecuteDeleteAsync(cancellationToken) > 0;

    /// <summary>A root directory is its own parent, but not its own child.</summary>
    private IQueryable<ProjectDirectory> Children(Guid parentId) =>
        Directories.Where(directory => directory.ParentDirectoryId == parentId && directory.Id != parentId);

    private IQueryable<DirectoryShare> Shares(Guid directoryId, Guid userId) =>
        db.DirectoryShares.Where(share => share.DirectoryId == directoryId && share.UserId == userId);
}
