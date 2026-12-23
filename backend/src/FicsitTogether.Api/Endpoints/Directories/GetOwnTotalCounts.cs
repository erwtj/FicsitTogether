using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Directories;
using FicsitTogether.DtoLib;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Directories;

[Get("/api/directories/root/owner/count")]
public sealed class GetOwnTotalCounts(ISender sender, ICurrentUser currentUser) : Endpoint<NoRequest, Ok<TotalCountsDto>>
{
    public override async Task<Ok<TotalCountsDto>> HandleAsync(NoRequest request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetTotalCountsQuery(currentUser.User.RootDirectoryId), cancellationToken));
}
