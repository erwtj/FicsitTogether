using FicsitTogether.Database.Entities;
using FicsitTogether.DtoLib;

namespace FicsitTogether.Core.Directories;

/// <summary>
/// A directory and everything above it, starting with the directory itself and ending with the root directory of its
/// owner. Access and visibility are inherited, so this is what decides who can see or edit something.
/// </summary>
public sealed class DirectoryAncestry(IReadOnlyList<ProjectDirectory> directories)
{
    public IReadOnlyList<ProjectDirectory> Directories => directories;

    public bool Exists => directories.Count > 0;

    /// <summary>How many directories are above it, without counting the root directory.</summary>
    public int Depth => Math.Max(0, directories.Count(directory => !directory.IsRoot) - 1);

    public bool IsPublic => directories.Any(directory => directory.Public);

    public bool CanBeEditedBy(Guid userId, IReadOnlySet<Guid> sharedIds) => AccessibleTo(userId, sharedIds).Any();

    /// <summary>The path from the top to the directory, as far as this user can see it. Without the root directory.</summary>
    public IReadOnlyList<DirectoryTreeDto> PathFor(Guid userId, IReadOnlySet<Guid> sharedIds) =>
        ToPath(AccessibleTo(userId, sharedIds));

    /// <summary>The path from the highest public directory to the directory. Without the root directory.</summary>
    public IReadOnlyList<DirectoryTreeDto> PublicPath() => ToPath(UpToLast(directory => directory.Public));

    private IEnumerable<ProjectDirectory> AccessibleTo(Guid userId, IReadOnlySet<Guid> sharedIds) =>
        UpToLast(directory => directory.OwnerId == userId || sharedIds.Contains(directory.Id));

    /// <summary>A directory inherits from everything above it, so all directories below the last match are included.</summary>
    private IEnumerable<ProjectDirectory> UpToLast(Func<ProjectDirectory, bool> matches)
    {
        var count = directories.Count;
        while (count > 0 && !matches(directories[count - 1])) count--;
        return directories.Take(count);
    }

    private static List<DirectoryTreeDto> ToPath(IEnumerable<ProjectDirectory> visible) =>
        visible.Where(directory => !directory.IsRoot)
            .Reverse()
            .Select(directory => new DirectoryTreeDto(directory.Id, directory.Name))
            .ToList();
}
