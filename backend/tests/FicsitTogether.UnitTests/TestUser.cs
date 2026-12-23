using FicsitTogether.Core.Abstractions;
using FicsitTogether.Database.Entities;

namespace FicsitTogether.UnitTests;

internal static class TestUser
{
    public static User Create(string username = "pioneer") => new()
    {
        Id = Guid.NewGuid(),
        Username = username,
        Auth0Id = $"auth0|{username}",
        RootDirectoryId = Guid.NewGuid(),
    };

    public static ICurrentUser AsCurrent(this User user)
    {
        var current = Substitute.For<ICurrentUser>();
        current.User.Returns(user);
        return current;
    }

    public static ProjectDirectory Directory(this User owner, Guid? parentId = null) => new()
    {
        Id = Guid.NewGuid(),
        ParentDirectoryId = parentId ?? owner.RootDirectoryId,
        OwnerId = owner.Id,
        Name = "Directory",
    };
}
