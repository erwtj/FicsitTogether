using FicsitTogether.Core.Directories;
using FicsitTogether.DtoLib;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Directories;

[Get("/api/directories/{directoryId}")]
public sealed class GetDirectory(ISender sender) : Endpoint<DirectoryRoute, Ok<DirectoryContentDto>>
{
    public override async Task<Ok<DirectoryContentDto>> HandleAsync(DirectoryRoute request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetDirectoryQuery(request.DirectoryId), cancellationToken));
}
