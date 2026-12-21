using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FluentValidation;
using MediatR;

namespace FicsitTogether.Core.Directories;

/// <summary>The owner takes away the access of someone else.</summary>
public sealed record UnshareDirectoryCommand(Guid DirectoryId, Guid UserId) : IRequest, IRequireDirectoryOwner;

/// <summary>Someone gives up their own access.</summary>
public sealed record LeaveDirectoryCommand(Guid DirectoryId) : IRequest, IRequireDirectoryEdit;

internal sealed class UnshareDirectoryValidator : AbstractValidator<UnshareDirectoryCommand>
{
    public UnshareDirectoryValidator() => RuleFor(command => command.UserId).RequiredId();
}

internal sealed class UnshareDirectoryHandler(IDirectoryRepository directories, ICurrentUser currentUser)
    : IRequestHandler<UnshareDirectoryCommand>, IRequestHandler<LeaveDirectoryCommand>
{
    public Task Handle(UnshareDirectoryCommand request, CancellationToken cancellationToken) =>
        directories.UnshareAsync(request.DirectoryId, request.UserId, cancellationToken);

    public Task Handle(LeaveDirectoryCommand request, CancellationToken cancellationToken) =>
        directories.UnshareAsync(request.DirectoryId, currentUser.User.Id, cancellationToken);
}
