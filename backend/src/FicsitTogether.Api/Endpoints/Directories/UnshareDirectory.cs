using FicsitTogether.Core.Directories;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FicsitTogether.Api.Endpoints.Directories;

// Not a DELETE, because the user is in the body
[Post("/api/directories/{directoryId}/unshare")]
public sealed class UnshareDirectory(ISender sender) : Endpoint<UnshareDirectory.Request, Ok>
{
    public sealed record Request(Guid DirectoryId, [FromBody] Body Body);

    public sealed record Body(Guid UserId);

    public override async Task<Ok> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        await sender.Send(new UnshareDirectoryCommand(request.DirectoryId, request.Body.UserId), cancellationToken);
        return TypedResults.Ok();
    }
}
