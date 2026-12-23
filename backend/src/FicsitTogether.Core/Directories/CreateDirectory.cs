using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FicsitTogether.Database.Entities;
using FicsitTogether.Database.Repositories;
using FicsitTogether.DtoLib;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Directories;

/// <param name="DirectoryId">The directory to create it in.</param>
public sealed record CreateDirectoryCommand(Guid DirectoryId, string? Name) : IRequest<DirectoryDto>, IRequireDirectoryEdit;

internal sealed class CreateDirectoryValidator : AbstractValidator<CreateDirectoryCommand>
{
    public CreateDirectoryValidator()
    {
        RuleFor(command => command.DirectoryId).RequiredId();
        RuleFor(command => command.Name).RequiredText("Directory name", Limits.MaxNameLength);
    }
}

internal sealed class CreateDirectoryHandler(IDirectoryRepository directories, ICurrentUser currentUser, ILogger<CreateDirectoryHandler> logger)
    : IRequestHandler<CreateDirectoryCommand, DirectoryDto>
{
    public async Task<DirectoryDto> Handle(CreateDirectoryCommand request, CancellationToken cancellationToken)
    {
        var parent = new DirectoryAncestry(await directories.GetAncestryAsync(request.DirectoryId, cancellationToken));
        if (!parent.Exists) throw new NotFoundException("Directory not found.");

        if (parent.Depth >= Limits.MaxDirectoryDepth)
            throw new BadRequestException($"Maximum directory depth of {Limits.MaxDirectoryDepth} reached.");

        if (await directories.CountChildrenAsync(request.DirectoryId, cancellationToken) >= Limits.MaxDirectoriesPerDirectory)
            throw new BadRequestException($"Maximum of {Limits.MaxDirectoriesPerDirectory} directories per directory reached.");

        // Someone else can make directories in a shared one. Those belong to its owner, and count for them
        var ownerId = parent.Directories[0].OwnerId;
        if (await directories.CountOwnedByAsync(ownerId, cancellationToken) >= Limits.MaxDirectoriesPerUser)
            throw new BadRequestException($"Maximum of {Limits.MaxDirectoriesPerUser} total directories per user reached.");

        var directory = new ProjectDirectory
        {
            Id = Guid.NewGuid(),
            ParentDirectoryId = request.DirectoryId,
            OwnerId = ownerId,
            Name = request.Name!,
        };
        await directories.CreateAsync(directory, cancellationToken);
        logger.DirectoryCreated(currentUser.User.Id, directory.Id, directory.ParentDirectoryId);

        return new DirectoryDto(directory.Id, directory.Name, ownerId.ToString(), directory.ParentDirectoryId, directory.Public);
    }
}
