using FicsitTogether.Api.Endpoints.Projects;
using FicsitTogether.Api.Infrastructure;
using FicsitTogether.Core.Projects;
using FicsitTogether.DtoLib;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.RateLimiting;

namespace FicsitTogether.Api.Endpoints.Public;

[Get("/api/public/projects/{projectId}")]
[AllowAnonymous]
[EnableRateLimiting(PublicRateLimit.Policy)]
public sealed class GetPublicProject(ISender sender) : Endpoint<ProjectRoute, Ok<PublicProjectDto>>
{
    public override async Task<Ok<PublicProjectDto>> HandleAsync(ProjectRoute request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetPublicProjectQuery(request.ProjectId), cancellationToken));
}
