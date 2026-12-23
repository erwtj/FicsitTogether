using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FicsitTogether.Database.Repositories;
using FicsitTogether.DtoLib;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Directories;

public sealed record RenameDirectoryCommand(Guid DirectoryId, string? Name) : IRequest, IRequireDirectoryOwner;

internal sealed class RenameDirectoryValidator : AbstractValidator<RenameDirectoryCommand>
{
    public RenameDirectoryValidator() =>
        RuleFor(command => command.Name).RequiredText("Directory name", Limits.MaxNameLength);
}

internal sealed class RenameDirectoryHandler(IDirectoryRepository directories, ICurrentUser currentUser, ILogger<RenameDirectoryHandler> logger)
    : IRequestHandler<RenameDirectoryCommand>
{
    public async Task Handle(RenameDirectoryCommand request, CancellationToken cancellationToken)
    {
        if (request.DirectoryId == currentUser.User.RootDirectoryId)
            throw new BadRequestException("Not allowed to rename root directory.");

        await directories.RenameAsync(request.DirectoryId, request.Name!, cancellationToken);
        logger.DirectoryRenamed(currentUser.User.Id, request.DirectoryId);
    }
}
