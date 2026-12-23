using FicsitTogether.Core.Directories;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Directories;

[Delete("/api/directories/{directoryId}")]
public sealed class DeleteDirectory(ISender sender) : Endpoint<DirectoryRoute, Ok>
{
    public override async Task<Ok> HandleAsync(DirectoryRoute request, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteDirectoryCommand(request.DirectoryId), cancellationToken);
        return TypedResults.Ok();
    }
}
