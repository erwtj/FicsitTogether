using FicsitTogether.Core.Directories;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FicsitTogether.Api.Endpoints.Directories;

[Put("/api/directories/{directoryId}/name")]
public sealed class RenameDirectory(ISender sender) : Endpoint<RenameDirectory.Request, Ok>
{
    public sealed record Request(Guid DirectoryId, [FromBody] Body Body);

    public sealed record Body(string? Name);

    public override async Task<Ok> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        await sender.Send(new RenameDirectoryCommand(request.DirectoryId, request.Body.Name), cancellationToken);
        return TypedResults.Ok();
    }
}
