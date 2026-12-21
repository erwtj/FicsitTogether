using FicsitTogether.Core.Abstractions;
using MediatR;

namespace FicsitTogether.Core.Users;

/// <summary>Deletes the account and everything that belongs to it, here and in Auth0.</summary>
public sealed record DeleteCurrentUserCommand : IRequest;

internal sealed class DeleteCurrentUserHandler(IUserRepository users, IIdentityProvider identityProvider, ICurrentUser currentUser)
    : IRequestHandler<DeleteCurrentUserCommand>
{
    public async Task Handle(DeleteCurrentUserCommand request, CancellationToken cancellationToken)
    {
        var user = currentUser.User;
        await users.DeleteAsync(user.Id, cancellationToken);
        // Not cancellable anymore, or someone who closes the page keeps a login without an account
        await identityProvider.DeleteUserAsync(user.Auth0Id, CancellationToken.None);
    }
}
