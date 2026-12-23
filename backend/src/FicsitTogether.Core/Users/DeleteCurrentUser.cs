using FicsitTogether.Core.Abstractions;
using FicsitTogether.Database.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Users;

/// <summary>Deletes the account and everything that belongs to it, here and in Auth0.</summary>
public sealed record DeleteCurrentUserCommand : IRequest;

internal sealed class DeleteCurrentUserHandler(
    IUserRepository users,
    IIdentityProvider identityProvider,
    ICurrentUser currentUser,
    ILogger<DeleteCurrentUserHandler> logger)
    : IRequestHandler<DeleteCurrentUserCommand>
{
    public async Task Handle(DeleteCurrentUserCommand request, CancellationToken cancellationToken)
    {
        var user = currentUser.User;
        await users.DeleteAsync(user.Id, cancellationToken);
        logger.UserDeleted(user.Id);
        // Not cancellable anymore, or someone who closes the page keeps a login without an account
        await identityProvider.DeleteUserAsync(user.Auth0Id, CancellationToken.None);
    }
}
