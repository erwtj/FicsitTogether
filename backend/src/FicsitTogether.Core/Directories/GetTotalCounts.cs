using FicsitTogether.Core.Common;
using FicsitTogether.Database.Repositories;
using FicsitTogether.DtoLib;
using MediatR;

namespace FicsitTogether.Core.Directories;

/// <summary>How much the owner of a directory has in total, to show how close they are to the limits.</summary>
public sealed record GetTotalCountsQuery(Guid DirectoryId) : IRequest<TotalCountsDto>, IRequireDirectoryEdit;

internal sealed class GetTotalCountsHandler(IDirectoryRepository directories, IProjectRepository projects)
    : IRequestHandler<GetTotalCountsQuery, TotalCountsDto>
{
    public async Task<TotalCountsDto> Handle(GetTotalCountsQuery request, CancellationToken cancellationToken)
    {
        var directory = await directories.GetAsync(request.DirectoryId, cancellationToken)
            ?? throw new NotFoundException("Directory not found.");

        return new TotalCountsDto(
            TotalProjects: await projects.CountOwnedByAsync(directory.OwnerId, cancellationToken),
            TotalDirectories: await directories.CountOwnedByAsync(directory.OwnerId, cancellationToken));
    }
}
