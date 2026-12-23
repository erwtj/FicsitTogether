using FicsitTogether.Core.Users;
using FicsitTogether.Database.Entities;
using FicsitTogether.Database.Repositories;
using Microsoft.Extensions.Logging.Testing;

namespace FicsitTogether.UnitTests.Users;

public class GetOrCreateUserTests
{
    private const string Auth0Id = "auth0|1";

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();

    private readonly FakeLogger<GetOrCreateUserHandler> _logger = new();

    private Task<User> GetAsync(string? username = "pioneer") =>
        new GetOrCreateUserHandler(_users, _logger).Handle(new GetOrCreateUserCommand(Auth0Id, username), CancellationToken.None);

    private void StoreCreatedUser() =>
        _users.TryCreateAsync(Arg.Any<User>(), Arg.Any<ProjectDirectory>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            _users.GetByAuth0IdAsync(Auth0Id, Arg.Any<CancellationToken>()).Returns(call.Arg<User>());
            return true;
        });

    [Test]
    public async Task An_existing_user_is_returned()
    {
        var user = TestUser.Create();
        _users.GetByAuth0IdAsync(Auth0Id, Arg.Any<CancellationToken>()).Returns(user);

        (await GetAsync()).ShouldBe(user);
        await _users.DidNotReceiveWithAnyArgs().TryCreateAsync(default!, default!, default);
    }

    [Test]
    public async Task A_new_user_gets_a_root_directory()
    {
        StoreCreatedUser();

        var user = await GetAsync();

        user.Username.ShouldBe("pioneer");
        await _users.Received(1).TryCreateAsync(
            user,
            Arg.Is<ProjectDirectory>(root => root.Id == user.RootDirectoryId && root.IsRoot && root.OwnerId == user.Id && root.Name == "root"),
            Arg.Any<CancellationToken>());
        _logger.Collector.GetSnapshot().ShouldHaveSingleItem().Id.Name.ShouldBe(nameof(GetOrCreateUserHandlerLogger.UserCreated));
    }

    [Test]
    public async Task Someone_without_a_username_gets_one()
    {
        StoreCreatedUser();

        var user = await GetAsync(username: null);

        user.Username.ShouldBe($"user_{user.Id.ToString()[..8]}");
    }

    [Test]
    public async Task When_another_request_was_first_that_user_is_returned()
    {
        var other = TestUser.Create();
        _users.GetByAuth0IdAsync(Auth0Id, Arg.Any<CancellationToken>()).Returns(null, other);
        _users.TryCreateAsync(Arg.Any<User>(), Arg.Any<ProjectDirectory>(), Arg.Any<CancellationToken>()).Returns(false);

        (await GetAsync()).ShouldBe(other);
        _logger.Collector.Count.ShouldBe(0);
    }
}
