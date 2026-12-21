using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FicsitTogether.Core.Directories;
using FicsitTogether.Core.Entities;
using FicsitTogether.Core.Projects;

namespace FicsitTogether.UnitTests.Common;

public class AuthorizationBehaviorTests
{
    private sealed record EditDirectory(Guid DirectoryId) : IRequireDirectoryEdit;
    private sealed record OwnDirectory(Guid DirectoryId) : IRequireDirectoryOwner;
    private sealed record ViewDirectory(Guid DirectoryId) : IRequirePublicDirectory;
    private sealed record EditProject(Guid ProjectId) : IRequireProjectEdit;
    private sealed record ViewProject(Guid ProjectId) : IRequirePublicProject;

    private readonly User _owner = TestUser.Create("owner");
    private readonly User _friend = TestUser.Create("friend");
    private readonly User _stranger = TestUser.Create("stranger");
    private readonly IDirectoryRepository _directories = Substitute.For<IDirectoryRepository>();
    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly Guid _projectId = Guid.NewGuid();
    private Guid _directoryId;

    [SetUp]
    public void SetUp()
    {
        SetDirectory(isPublic: false);
        _directories.GetSharedIdsAsync(default, default!, default).ReturnsForAnyArgs(call =>
            call.Arg<Guid>() == _friend.Id ? new HashSet<Guid> { _directoryId } : new HashSet<Guid>());
    }

    private void SetDirectory(bool isPublic)
    {
        _directoryId = Guid.NewGuid();
        var directory = new ProjectDirectory { Id = _directoryId, ParentDirectoryId = _owner.RootDirectoryId, OwnerId = _owner.Id, Name = "a", Public = isPublic };
        _directories.GetAncestryAsync(default, default).ReturnsForAnyArgs(new DirectoryAncestry([]));
        _directories.GetAncestryAsync(_directoryId, Arg.Any<CancellationToken>()).Returns(new DirectoryAncestry([directory]));
        _directories.GetAsync(_directoryId, Arg.Any<CancellationToken>()).Returns(directory);
        SetProject(isPublic: false);
    }

    private void SetProject(bool isPublic) =>
        _projects.GetAsync(_projectId, Arg.Any<CancellationToken>()).Returns(new ProjectDto(_projectId, _directoryId, "a", "b", isPublic));

    private async Task<bool> IsAllowedAsync<TRequest>(User? user, TRequest request) where TRequest : notnull
    {
        // Without a user, asking for one throws
        var current = user?.AsCurrent() ?? Substitute.For<ICurrentUser>();
        if (user is null) current.User.Returns(_ => throw new InvalidOperationException());

        var behavior = new AuthorizationBehavior<TRequest, bool>(new AccessService(_directories, _projects), _directories, current);
        try
        {
            return await behavior.Handle(request, _ => Task.FromResult(true), CancellationToken.None);
        }
        catch (ForbiddenException)
        {
            return false;
        }
    }

    [Test]
    public async Task The_owner_and_people_it_is_shared_with_can_edit()
    {
        foreach (var user in new[] { _owner, _friend })
        {
            (await IsAllowedAsync(user, new EditDirectory(_directoryId))).ShouldBeTrue();
            (await IsAllowedAsync(user, new EditProject(_projectId))).ShouldBeTrue();
        }

        (await IsAllowedAsync(_stranger, new EditDirectory(_directoryId))).ShouldBeFalse();
        (await IsAllowedAsync(_stranger, new EditProject(_projectId))).ShouldBeFalse();
    }

    [Test]
    public async Task Everyone_can_edit_their_own_root_directory() =>
        (await IsAllowedAsync(_stranger, new EditDirectory(_stranger.RootDirectoryId))).ShouldBeTrue();

    [Test]
    public async Task Some_things_are_only_for_the_owner()
    {
        (await IsAllowedAsync(_owner, new OwnDirectory(_directoryId))).ShouldBeTrue();
        (await IsAllowedAsync(_friend, new OwnDirectory(_directoryId))).ShouldBeFalse();
        await Should.ThrowAsync<NotFoundException>(() => IsAllowedAsync(_owner, new OwnDirectory(Guid.NewGuid())));
    }

    [Test]
    public async Task Nothing_is_public_by_default()
    {
        (await IsAllowedAsync(null, new ViewDirectory(_directoryId))).ShouldBeFalse();
        (await IsAllowedAsync(null, new ViewProject(_projectId))).ShouldBeFalse();
    }

    [Test]
    public async Task A_public_directory_makes_its_projects_public()
    {
        SetDirectory(isPublic: true);

        (await IsAllowedAsync(null, new ViewDirectory(_directoryId))).ShouldBeTrue();
        (await IsAllowedAsync(null, new ViewProject(_projectId))).ShouldBeTrue();
    }

    [Test]
    public async Task A_public_project_does_not_make_its_directory_public()
    {
        SetProject(isPublic: true);

        (await IsAllowedAsync(null, new ViewProject(_projectId))).ShouldBeTrue();
        (await IsAllowedAsync(null, new ViewDirectory(_directoryId))).ShouldBeFalse();
    }

    [Test]
    public async Task Public_does_not_mean_that_everyone_can_edit()
    {
        SetDirectory(isPublic: true);

        (await IsAllowedAsync(_stranger, new EditDirectory(_directoryId))).ShouldBeFalse();
    }

    [Test]
    public async Task What_does_not_exist_is_not_accessible()
    {
        (await IsAllowedAsync(_owner, new EditDirectory(Guid.NewGuid()))).ShouldBeFalse();
        (await IsAllowedAsync(_owner, new EditProject(Guid.NewGuid()))).ShouldBeFalse();
        (await IsAllowedAsync(null, new ViewProject(Guid.NewGuid()))).ShouldBeFalse();
    }
}
