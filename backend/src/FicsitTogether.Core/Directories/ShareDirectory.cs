using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FicsitTogether.Database.Repositories;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Directories;

/// <param name="User">Username of the person to share it with.</param>
public sealed record ShareDirectoryCommand(Guid DirectoryId, string? User) : IRequest, IRequireDirectoryOwner;

internal sealed class ShareDirectoryValidator : AbstractValidator<ShareDirectoryCommand>
{
    private const int MaxUsernameLength = 100;

    public ShareDirectoryValidator() =>
        RuleFor(command => command.User)
            .Cascade(CascadeMode.Stop)
            .Must(name => !string.IsNullOrEmpty(name)).WithMessage("Username is required")
            .MaximumLength(MaxUsernameLength).WithMessage("Username is too long");
}

internal sealed class ShareDirectoryHandler(
    IDirectoryRepository directories,
    IUserRepository users,
    ICurrentUser currentUser,
    ILogger<ShareDirectoryHandler> logger)
    : IRequestHandler<ShareDirectoryCommand>
{
    public async Task Handle(ShareDirectoryCommand request, CancellationToken cancellationToken)
    {
        if (request.DirectoryId == currentUser.User.RootDirectoryId)
            throw new BadRequestException("Not allowed to share root directory.");

        if (request.User == currentUser.User.Username)
            throw new BadRequestException("Not allowed to share with yourself.");

        var user = await users.GetByUsernameAsync(request.User!, cancellationToken)
            ?? throw new NotFoundException("User does not exist.");

        if (await directories.IsSharedWithAsync(request.DirectoryId, user.Id, cancellationToken))
            throw new BadRequestException("Directory is already shared with this user.");

        await directories.ShareAsync(request.DirectoryId, user.Id, cancellationToken);
        logger.DirectoryShared(currentUser.User.Id, request.DirectoryId, user.Id);
    }
}
