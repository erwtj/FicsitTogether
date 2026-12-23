using FicsitTogether.Core.Common;
using FicsitTogether.Core.Directories;
using FicsitTogether.Database.Entities;
using FicsitTogether.Database.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace FicsitTogether.UnitTests.Directories;

public class ShareDirectoryTests
{
    private readonly User _owner = TestUser.Create("owner");
    private readonly User _friend = TestUser.Create("friend");
    private readonly Guid _directoryId = Guid.NewGuid();
    private readonly IDirectoryRepository _directories = Substitute.For<IDirectoryRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();

    [SetUp]
    public void SetUp() => _users.GetByUsernameAsync("friend", Arg.Any<CancellationToken>()).Returns(_friend);

    private Task ShareAsync(Guid directoryId, string username) =>
        new ShareDirectoryHandler(_directories, _users, _owner.AsCurrent(), NullLogger<ShareDirectoryHandler>.Instance)
            .Handle(new ShareDirectoryCommand(directoryId, username), CancellationToken.None);

    [Test]
    public async Task It_is_shared_with_the_user_with_that_name()
    {
        await ShareAsync(_directoryId, "friend");

        await _directories.Received(1).ShareAsync(_directoryId, _friend.Id, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_root_directory_can_not_be_shared() =>
        (await Should.ThrowAsync<BadRequestException>(() => ShareAsync(_owner.RootDirectoryId, "friend"))).Message.ShouldBe("Not allowed to share root directory.");

    [Test]
    public async Task You_can_not_share_with_yourself() =>
        (await Should.ThrowAsync<BadRequestException>(() => ShareAsync(_directoryId, "owner"))).Message.ShouldBe("Not allowed to share with yourself.");

    [Test]
    public async Task The_user_has_to_exist() =>
        (await Should.ThrowAsync<NotFoundException>(() => ShareAsync(_directoryId, "nobody"))).Message.ShouldBe("User does not exist.");

    [Test]
    public async Task You_can_not_share_twice()
    {
        _directories.IsSharedWithAsync(_directoryId, _friend.Id, Arg.Any<CancellationToken>()).Returns(true);

        (await Should.ThrowAsync<BadRequestException>(() => ShareAsync(_directoryId, "friend"))).Message.ShouldBe("Directory is already shared with this user.");
    }
}
