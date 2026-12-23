using FicsitTogether.Database.Entities;
using FicsitTogether.Database.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Users;

/// <summary>Finds the user of a login. Someone who logs in for the first time gets a user and a root directory.</summary>
/// <param name="Username">The name in Auth0, if the token contains it.</param>
public sealed record GetOrCreateUserCommand(string Auth0Id, string? Username) : IRequest<User>;

internal sealed class GetOrCreateUserHandler(IUserRepository users, ILogger<GetOrCreateUserHandler> logger)
    : IRequestHandler<GetOrCreateUserCommand, User>
{
    public async Task<User> Handle(GetOrCreateUserCommand request, CancellationToken cancellationToken)
    {
        var existing = await users.GetByAuth0IdAsync(request.Auth0Id, cancellationToken);
        if (existing is not null) return existing;

        var userId = Guid.NewGuid();
        var rootDirectoryId = Guid.NewGuid();
        var user = new User
        {
            Id = userId,
            Username = string.IsNullOrEmpty(request.Username) ? $"user_{userId.ToString()[..8]}" : request.Username,
            Auth0Id = request.Auth0Id,
            RootDirectoryId = rootDirectoryId,
        };
        var rootDirectory = new ProjectDirectory
        {
            Id = rootDirectoryId,
            ParentDirectoryId = rootDirectoryId,
            OwnerId = userId,
            Name = "root",
        };

        // The editor sends several requests at once, so another one can be first. Then that user is the right one
        if (await users.TryCreateAsync(user, rootDirectory, cancellationToken)) logger.UserCreated(userId);

        return await users.GetByAuth0IdAsync(request.Auth0Id, cancellationToken)
            ?? throw new InvalidOperationException("Could not create the user, the username is already taken by another login.");
    }
}
