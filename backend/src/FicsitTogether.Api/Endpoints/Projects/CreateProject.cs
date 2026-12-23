using FicsitTogether.Core.Projects;
using FicsitTogether.DtoLib;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FicsitTogether.Api.Endpoints.Projects;

[Post("/api/projects")]
public sealed class CreateProject(ISender sender) : Endpoint<CreateProject.Request, Created<ProjectDto>>
{
    public sealed record Request([FromBody] CreateProjectCommand Command);

    public override async Task<Created<ProjectDto>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        var project = await sender.Send(request.Command, cancellationToken);
        return TypedResults.Created($"/api/projects/{project.Id}", project);
    }
}
