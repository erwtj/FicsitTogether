using FicsitTogether.Core.Directories;
using FicsitTogether.Database.Entities;

namespace FicsitTogether.UnitTests.Directories;

public class DirectoryAncestryTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly IReadOnlySet<Guid> NothingShared = new HashSet<Guid>();

    /// <summary>From the root directory down, like you would write a path.</summary>
    private static DirectoryAncestry Path(params (string Name, bool Public)[] directories)
    {
        var path = new List<ProjectDirectory>();
        foreach (var (name, isPublic) in directories)
        {
            var id = Guid.NewGuid();
            path.Insert(0, new ProjectDirectory
            {
                Id = id,
                ParentDirectoryId = path.FirstOrDefault()?.Id ?? id,
                OwnerId = Owner,
                Name = name,
                Public = isPublic,
            });
        }

        return new DirectoryAncestry(path);
    }

    private static DirectoryAncestry Path(params string[] names) => Path(names.Select(name => (name, false)).ToArray());

    [Test]
    public void The_root_directory_does_not_count_for_the_depth()
    {
        Path("root").Depth.ShouldBe(0);
        Path("root", "a").Depth.ShouldBe(0);
        Path("root", "a", "b").Depth.ShouldBe(1);
    }

    [Test]
    public void The_owner_can_edit_and_see_the_whole_path()
    {
        var ancestry = Path("root", "a", "b");

        ancestry.CanBeEditedBy(Owner, NothingShared).ShouldBeTrue();
        ancestry.PathFor(Owner, NothingShared).Select(d => d.Name).ShouldBe(["a", "b"]);
    }

    [Test]
    public void A_stranger_has_no_access()
    {
        var ancestry = Path("root", "a");

        ancestry.CanBeEditedBy(Stranger, NothingShared).ShouldBeFalse();
        ancestry.PathFor(Stranger, NothingShared).ShouldBeEmpty();
        ancestry.IsPublic.ShouldBeFalse();
    }

    [Test]
    public void Access_is_inherited_but_what_is_above_stays_hidden()
    {
        var ancestry = Path("root", "private", "shared", "inside", "deeper");
        var shared = new HashSet<Guid> { ancestry.Directories[2].Id };

        ancestry.CanBeEditedBy(Stranger, shared).ShouldBeTrue();
        ancestry.PathFor(Stranger, shared).Select(d => d.Name).ShouldBe(["shared", "inside", "deeper"]);
    }

    [Test]
    public void The_public_path_starts_at_the_highest_public_directory()
    {
        var ancestry = Path(("root", false), ("private", false), ("public", true), ("inside", false), ("also public", true), ("deeper", false));

        ancestry.IsPublic.ShouldBeTrue();
        ancestry.PublicPath().Select(d => d.Name).ShouldBe(["public", "inside", "also public", "deeper"]);
    }

    [Test]
    public void A_directory_that_does_not_exist_is_not_accessible()
    {
        var ancestry = new DirectoryAncestry([]);

        ancestry.Exists.ShouldBeFalse();
        ancestry.IsPublic.ShouldBeFalse();
        ancestry.CanBeEditedBy(Owner, NothingShared).ShouldBeFalse();
    }
}
