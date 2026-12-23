using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FicsitTogether.Database.Repositories;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Directories;

public sealed record SetDirectoryPublicCommand(Guid DirectoryId, bool? IsPublic) : IRequest, IRequireDirectoryEdit;

internal sealed class SetDirectoryPublicValidator : AbstractValidator<SetDirectoryPublicCommand>
{
    public SetDirectoryPublicValidator() =>
        RuleFor(command => command.IsPublic).NotNull().WithMessage("isPublic field is required");
}

internal sealed class SetDirectoryPublicHandler(IDirectoryRepository directories, ICurrentUser currentUser, ILogger<SetDirectoryPublicHandler> logger)
    : IRequestHandler<SetDirectoryPublicCommand>
{
    public async Task Handle(SetDirectoryPublicCommand request, CancellationToken cancellationToken)
    {
        // A root directory can't be shared, so whoever may edit one is always its owner
        if (request.DirectoryId == currentUser.User.RootDirectoryId)
            throw new BadRequestException("Not allowed to change visibility of root directory.");

        await directories.SetPublicAsync(request.DirectoryId, request.IsPublic!.Value, cancellationToken);
        logger.DirectoryVisibilityChanged(currentUser.User.Id, request.DirectoryId, request.IsPublic.Value);
    }
}
