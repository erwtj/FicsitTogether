using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FicsitTogether.Database.Repositories;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Directories;

/// <summary>The owner takes away the access of someone else.</summary>
public sealed record UnshareDirectoryCommand(Guid DirectoryId, Guid UserId) : IRequest, IRequireDirectoryOwner;

/// <summary>Someone gives up their own access.</summary>
public sealed record LeaveDirectoryCommand(Guid DirectoryId) : IRequest, IRequireDirectoryEdit;

internal sealed class UnshareDirectoryValidator : AbstractValidator<UnshareDirectoryCommand>
{
    public UnshareDirectoryValidator() => RuleFor(command => command.UserId).RequiredId();
}

internal sealed class UnshareDirectoryHandler(IDirectoryRepository directories, ICurrentUser currentUser, ILogger<UnshareDirectoryHandler> logger)
    : IRequestHandler<UnshareDirectoryCommand>, IRequestHandler<LeaveDirectoryCommand>
{
    public async Task Handle(UnshareDirectoryCommand request, CancellationToken cancellationToken)
    {
        if (await directories.UnshareAsync(request.DirectoryId, request.UserId, cancellationToken))
            logger.DirectoryUnshared(currentUser.User.Id, request.DirectoryId, request.UserId);
    }

    public async Task Handle(LeaveDirectoryCommand request, CancellationToken cancellationToken)
    {
        if (await directories.UnshareAsync(request.DirectoryId, currentUser.User.Id, cancellationToken))
            logger.DirectoryLeft(currentUser.User.Id, request.DirectoryId);
    }
}
