using FicsitTogether.Core.Directories;
using FicsitTogether.DtoLib;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Directories;

[Get("/api/directories/{directoryId}/owner/count")]
public sealed class GetTotalCounts(ISender sender) : Endpoint<DirectoryRoute, Ok<TotalCountsDto>>
{
    public override async Task<Ok<TotalCountsDto>> HandleAsync(DirectoryRoute request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetTotalCountsQuery(request.DirectoryId), cancellationToken));
}
