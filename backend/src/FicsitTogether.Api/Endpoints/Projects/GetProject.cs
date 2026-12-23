using FicsitTogether.Core.Projects;
using FicsitTogether.DtoLib;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Projects;

// There is no endpoint to change a project. That happens in the editor, over the ProjectHub
[Get("/api/projects/{projectId}")]
public sealed class GetProject(ISender sender) : Endpoint<ProjectRoute, Ok<ProjectDto>>
{
    public override async Task<Ok<ProjectDto>> HandleAsync(ProjectRoute request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetProjectQuery(request.ProjectId), cancellationToken));
}
