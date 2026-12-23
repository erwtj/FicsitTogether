using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FicsitTogether.Database.Repositories;
using FicsitTogether.DtoLib;
using MediatR;

namespace FicsitTogether.Core.Directories;

/// <summary>Directories of others that are shared with the current user.</summary>
public sealed record GetSharedDirectoriesQuery : IRequest<IReadOnlyList<SharedDirectoryDto>>;

/// <summary>Everyone a directory is shared with.</summary>
public sealed record GetDirectoryUsersQuery(Guid DirectoryId) : IRequest<IReadOnlyList<MinimalUserInfoDto>>, IRequireDirectoryOwner;

internal sealed class GetSharedDirectoriesHandler(IDirectoryRepository directories, ICurrentUser currentUser)
    : IRequestHandler<GetSharedDirectoriesQuery, IReadOnlyList<SharedDirectoryDto>>,
      IRequestHandler<GetDirectoryUsersQuery, IReadOnlyList<MinimalUserInfoDto>>
{
    public Task<IReadOnlyList<SharedDirectoryDto>> Handle(GetSharedDirectoriesQuery request, CancellationToken cancellationToken) =>
        directories.GetSharedWithUserAsync(currentUser.User.Id, cancellationToken);

    public Task<IReadOnlyList<MinimalUserInfoDto>> Handle(GetDirectoryUsersQuery request, CancellationToken cancellationToken) =>
        directories.GetUsersWithAccessAsync(request.DirectoryId, cancellationToken);
}
