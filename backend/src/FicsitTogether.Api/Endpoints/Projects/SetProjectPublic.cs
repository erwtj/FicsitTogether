using FicsitTogether.Core.Projects;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FicsitTogether.Api.Endpoints.Projects;

[Put("/api/projects/{projectId}/public")]
public sealed class SetProjectPublic(ISender sender) : Endpoint<SetProjectPublic.Request, Ok>
{
    public sealed record Request(Guid ProjectId, [FromBody] Body Body);

    public sealed record Body(bool? IsPublic);

    public override async Task<Ok> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        await sender.Send(new SetProjectPublicCommand(request.ProjectId, request.Body.IsPublic), cancellationToken);
        return TypedResults.Ok();
    }
}
