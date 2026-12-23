using FicsitTogether.Core.Directories;
using FicsitTogether.DtoLib;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Directories;

[Get("/api/directories/{directoryId}/share")]
public sealed class GetDirectoryUsers(ISender sender) : Endpoint<DirectoryRoute, Ok<IReadOnlyList<MinimalUserInfoDto>>>
{
    public override async Task<Ok<IReadOnlyList<MinimalUserInfoDto>>> HandleAsync(DirectoryRoute request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetDirectoryUsersQuery(request.DirectoryId), cancellationToken));
}
