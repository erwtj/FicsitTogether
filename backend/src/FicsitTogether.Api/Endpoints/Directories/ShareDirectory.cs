using FicsitTogether.Core.Directories;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FicsitTogether.Api.Endpoints.Directories;

[Post("/api/directories/{directoryId}/share")]
public sealed class ShareDirectory(ISender sender) : Endpoint<ShareDirectory.Request, Ok>
{
    public sealed record Request(Guid DirectoryId, [FromBody] Body Body);

    public sealed record Body(string? User);

    public override async Task<Ok> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        await sender.Send(new ShareDirectoryCommand(request.DirectoryId, request.Body.User), cancellationToken);
        return TypedResults.Ok();
    }
}
