using FicsitTogether.Core.Directories;
using FicsitTogether.Core.Users;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Directories;

[Get("/api/directories/{directoryId}/share")]
public sealed class GetDirectoryUsers(ISender sender) : Endpoint<DirectoryRoute, Ok<IReadOnlyList<MinimalUserDto>>>
{
    public override async Task<Ok<IReadOnlyList<MinimalUserDto>>> HandleAsync(DirectoryRoute request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetDirectoryUsersQuery(request.DirectoryId), cancellationToken));
}
