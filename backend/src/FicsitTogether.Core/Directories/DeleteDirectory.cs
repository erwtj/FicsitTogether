using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FicsitTogether.Database.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Directories;

/// <summary>Also deletes everything in it.</summary>
public sealed record DeleteDirectoryCommand(Guid DirectoryId) : IRequest, IRequireDirectoryEdit;

internal sealed class DeleteDirectoryHandler(IDirectoryRepository directories, ICurrentUser currentUser, ILogger<DeleteDirectoryHandler> logger)
    : IRequestHandler<DeleteDirectoryCommand>
{
    public async Task Handle(DeleteDirectoryCommand request, CancellationToken cancellationToken)
    {
        var directory = await directories.GetAsync(request.DirectoryId, cancellationToken)
            ?? throw new NotFoundException("Directory not found.");

        if (directory.IsRoot) throw new BadRequestException("Can not delete root directory");

        await directories.DeleteAsync(directory.Id, cancellationToken);
        logger.DirectoryDeleted(currentUser.User.Id, directory.Id);
    }
}
