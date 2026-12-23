using FicsitTogether.Core.Projects;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Projects;

[Delete("/api/projects/{projectId}")]
public sealed class DeleteProject(ISender sender) : Endpoint<ProjectRoute, Ok>
{
    public override async Task<Ok> HandleAsync(ProjectRoute request, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteProjectCommand(request.ProjectId), cancellationToken);
        return TypedResults.Ok();
    }
}
