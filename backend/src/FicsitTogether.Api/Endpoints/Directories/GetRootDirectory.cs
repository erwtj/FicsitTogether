using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Directories;
using FicsitTogether.DtoLib;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Directories;

[Get("/api/directories/root")]
public sealed class GetRootDirectory(ISender sender, ICurrentUser currentUser) : Endpoint<NoRequest, Ok<DirectoryContentDto>>
{
    public override async Task<Ok<DirectoryContentDto>> HandleAsync(NoRequest request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetDirectoryQuery(currentUser.User.RootDirectoryId), cancellationToken));
}
