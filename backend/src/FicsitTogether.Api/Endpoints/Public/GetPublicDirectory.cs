using FicsitTogether.Api.Endpoints.Directories;
using FicsitTogether.Api.Infrastructure;
using FicsitTogether.Core.Directories;
using FicsitTogether.DtoLib;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.RateLimiting;

namespace FicsitTogether.Api.Endpoints.Public;

[Get("/api/public/directories/{directoryId}")]
[AllowAnonymous]
[EnableRateLimiting(PublicRateLimit.Policy)]
public sealed class GetPublicDirectory(ISender sender) : Endpoint<DirectoryRoute, Ok<DirectoryContentDto>>
{
    public override async Task<Ok<DirectoryContentDto>> HandleAsync(DirectoryRoute request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetPublicDirectoryQuery(request.DirectoryId), cancellationToken));
}
