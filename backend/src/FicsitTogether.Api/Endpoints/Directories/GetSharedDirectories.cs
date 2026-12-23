using FicsitTogether.Core.Directories;
using FicsitTogether.DtoLib;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Directories;

[Get("/api/directories/shared")]
public sealed class GetSharedDirectories(ISender sender) : Endpoint<NoRequest, Ok<IReadOnlyList<SharedDirectoryDto>>>
{
    public override async Task<Ok<IReadOnlyList<SharedDirectoryDto>>> HandleAsync(NoRequest request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetSharedDirectoriesQuery(), cancellationToken));
}
