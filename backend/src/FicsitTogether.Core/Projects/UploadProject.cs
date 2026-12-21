using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Charts;
using FicsitTogether.Core.Common;
using FicsitTogether.Core.Entities;
using MediatR;

namespace FicsitTogether.Core.Projects;

/// <param name="File">A project that was downloaded before, as JSON.</param>
public sealed record UploadProjectCommand(Guid DirectoryId, ReadOnlyMemory<byte> File) : IRequest<ProjectDto>, IRequireDirectoryEdit;

internal sealed class UploadProjectHandler(
    IProjectRepository projects,
    ProjectLimits limits,
    ChartSanitizer sanitizer,
    ICurrentUser currentUser)
    : IRequestHandler<UploadProjectCommand, ProjectDto>
{
    public async Task<ProjectDto> Handle(UploadProjectCommand request, CancellationToken cancellationToken)
    {
        var file = ProjectFile.Parse(request.File);

        if (request.DirectoryId == currentUser.User.RootDirectoryId)
            throw new BadRequestException("Not allowed to upload projects to root directory.");

        await limits.EnsureRoomForProjectAsync(request.DirectoryId, cancellationToken);

        var project = new Project
        {
            Id = Guid.NewGuid(),
            DirectoryId = request.DirectoryId,
            Name = file.Name,
            Description = file.Description,
            Chart = sanitizer.Sanitize(file.Chart).ToJson(),
        };
        await projects.CreateAsync(project, cancellationToken);

        return new ProjectDto(project.Id, project.DirectoryId, project.Name, project.Description, project.Public);
    }
}
