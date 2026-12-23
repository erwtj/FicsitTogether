using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FicsitTogether.Database.Repositories;
using FicsitTogether.DtoLib;
using MediatR;

namespace FicsitTogether.Core.Directories;

public sealed record GetDirectoryQuery(Guid DirectoryId) : IRequest<DirectoryContentDto>, IRequireDirectoryEdit;

/// <summary>The same for people without access. Never tells them who the owner is.</summary>
public sealed record GetPublicDirectoryQuery(Guid DirectoryId) : IRequest<DirectoryContentDto>, IRequirePublicDirectory;

internal sealed class GetDirectoryHandler(
    IDirectoryRepository directories,
    IProjectRepository projects,
    ICurrentUser currentUser)
    : IRequestHandler<GetDirectoryQuery, DirectoryContentDto>, IRequestHandler<GetPublicDirectoryQuery, DirectoryContentDto>
{
    public async Task<DirectoryContentDto> Handle(GetDirectoryQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.User.Id;
        var ancestry = await GetAncestryAsync(request.DirectoryId, cancellationToken);
        var sharedIds = await directories.GetSharedIdsAsync(userId, ancestry.Directories.Select(d => d.Id), cancellationToken);

        return await GetContentAsync(ancestry, ancestry.PathFor(userId, sharedIds), cancellationToken);
    }

    public async Task<DirectoryContentDto> Handle(GetPublicDirectoryQuery request, CancellationToken cancellationToken)
    {
        var ancestry = await GetAncestryAsync(request.DirectoryId, cancellationToken);
        var content = await GetContentAsync(ancestry, ancestry.PublicPath(), cancellationToken);

        return content with
        {
            Owner = "",
            SubDirectories = content.SubDirectories.Select(directory => directory with { Owner = "" }).ToList(),
        };
    }

    private async Task<DirectoryAncestry> GetAncestryAsync(Guid directoryId, CancellationToken cancellationToken)
    {
        var ancestry = new DirectoryAncestry(await directories.GetAncestryAsync(directoryId, cancellationToken));
        // Only when it was deleted right after the access check
        return ancestry.Exists ? ancestry : throw new NotFoundException("Directory not found.");
    }

    private async Task<DirectoryContentDto> GetContentAsync(
        DirectoryAncestry ancestry, IReadOnlyList<DirectoryTreeDto> path, CancellationToken cancellationToken)
    {
        var directory = ancestry.Directories[0];
        return new DirectoryContentDto(
            directory.Id,
            directory.Name,
            directory.OwnerId.ToString(),
            directory.ParentDirectoryId,
            directory.Public,
            await directories.GetChildrenAsync(directory.Id, cancellationToken),
            await projects.GetInDirectoryAsync(directory.Id, cancellationToken),
            path);
    }
}
