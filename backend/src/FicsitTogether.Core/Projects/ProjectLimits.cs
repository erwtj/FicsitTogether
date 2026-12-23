using FicsitTogether.Core.Common;
using FicsitTogether.Database.Repositories;
using FicsitTogether.DtoLib;

namespace FicsitTogether.Core.Projects;

public sealed class ProjectLimits(IDirectoryRepository directories, IProjectRepository projects)
{
    /// <summary>Throws when a directory, or its owner, already has the maximum number of projects.</summary>
    public async Task EnsureRoomForProjectAsync(Guid directoryId, CancellationToken cancellationToken)
    {
        var directory = await directories.GetAsync(directoryId, cancellationToken)
            ?? throw new NotFoundException("Directory not found.");

        if (await projects.CountInDirectoryAsync(directoryId, cancellationToken) >= Limits.MaxProjectsPerDirectory)
            throw new BadRequestException($"Maximum of {Limits.MaxProjectsPerDirectory} projects per directory reached.");

        if (await projects.CountOwnedByAsync(directory.OwnerId, cancellationToken) >= Limits.MaxProjectsPerUser)
            throw new BadRequestException($"Maximum of {Limits.MaxProjectsPerUser} total projects per user reached.");
    }
}
