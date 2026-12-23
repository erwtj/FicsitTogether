using FicsitTogether.Core.Common;
using FicsitTogether.Database.Repositories;
using FicsitTogether.DtoLib;
using MediatR;

namespace FicsitTogether.Core.Projects;

public sealed record GetProjectQuery(Guid ProjectId) : IRequest<ProjectDto>, IRequireProjectEdit;

public sealed record GetPublicProjectQuery(Guid ProjectId) : IRequest<PublicProjectDto>, IRequirePublicProject;

public sealed record DownloadProjectQuery(Guid ProjectId) : IRequest<ProjectFile>, IRequireProjectEdit;

// A project can only be missing here when it was deleted right after the access check
internal sealed class GetProjectHandler(IProjectRepository projects)
    : IRequestHandler<GetProjectQuery, ProjectDto>,
      IRequestHandler<GetPublicProjectQuery, PublicProjectDto>,
      IRequestHandler<DownloadProjectQuery, ProjectFile>
{
    public async Task<ProjectDto> Handle(GetProjectQuery request, CancellationToken cancellationToken) =>
        await projects.GetAsync(request.ProjectId, cancellationToken) ?? throw new UnauthorizedException();

    public async Task<PublicProjectDto> Handle(GetPublicProjectQuery request, CancellationToken cancellationToken)
    {
        var project = await projects.GetWithChartAsync(request.ProjectId, cancellationToken)
            ?? throw new NotFoundException("Project not found.");
        return new PublicProjectDto(project.Id, project.DirectoryId, project.Name, project.Description, project.Chart);
    }

    public async Task<ProjectFile> Handle(DownloadProjectQuery request, CancellationToken cancellationToken)
    {
        var project = await projects.GetWithChartAsync(request.ProjectId, cancellationToken) ?? throw new UnauthorizedException();
        return new ProjectFile(project.Name, project.Description, project.Chart);
    }
}
