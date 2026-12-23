using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Charts;
using FicsitTogether.Core.Common;
using FicsitTogether.Database.Entities;
using FicsitTogether.Database.Repositories;
using FicsitTogether.DtoLib;
using MediatR;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Projects;

/// <param name="File">A project that was downloaded before, as JSON.</param>
public sealed record UploadProjectCommand(Guid DirectoryId, ReadOnlyMemory<byte> File) : IRequest<ProjectDto>, IRequireDirectoryEdit;

internal sealed class UploadProjectHandler(
    IProjectRepository projects,
    ProjectLimits limits,
    ChartSanitizer sanitizer,
    ICurrentUser currentUser,
    ILogger<UploadProjectHandler> logger)
    : IRequestHandler<UploadProjectCommand, ProjectDto>
{
    public async Task<ProjectDto> Handle(UploadProjectCommand request, CancellationToken cancellationToken)
    {
        var file = ProjectFile.Parse(request.File);

        if (request.DirectoryId == currentUser.User.RootDirectoryId)
            throw new BadRequestException("Not allowed to upload projects to root directory.");

        await limits.EnsureRoomForProjectAsync(request.DirectoryId, cancellationToken);

        var chart = sanitizer.Sanitize(file.Chart);
        var project = new Project
        {
            Id = Guid.NewGuid(),
            DirectoryId = request.DirectoryId,
            Name = file.Name,
            Description = file.Description,
            Chart = chart.ToJson(),
        };
        await projects.CreateAsync(project, cancellationToken);
        logger.ProjectUploaded(currentUser.User.Id, project.Id, project.DirectoryId, chart.Nodes.Count, chart.Edges.Count);

        return new ProjectDto(project.Id, project.DirectoryId, project.Name, project.Description, project.Public);
    }
}
