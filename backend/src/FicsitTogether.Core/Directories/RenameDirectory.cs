using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FluentValidation;
using MediatR;

namespace FicsitTogether.Core.Directories;

public sealed record RenameDirectoryCommand(Guid DirectoryId, string? Name) : IRequest, IRequireDirectoryOwner;

internal sealed class RenameDirectoryValidator : AbstractValidator<RenameDirectoryCommand>
{
    public RenameDirectoryValidator() =>
        RuleFor(command => command.Name).RequiredText("Directory name", Limits.MaxNameLength);
}

internal sealed class RenameDirectoryHandler(IDirectoryRepository directories, ICurrentUser currentUser) : IRequestHandler<RenameDirectoryCommand>
{
    public Task Handle(RenameDirectoryCommand request, CancellationToken cancellationToken)
    {
        if (request.DirectoryId == currentUser.User.RootDirectoryId)
            throw new BadRequestException("Not allowed to rename root directory.");

        return directories.RenameAsync(request.DirectoryId, request.Name!, cancellationToken);
    }
}
