using FicsitTogether.Core.Directories;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Directories;

[Post("/api/directories/{directoryId}/leave")]
public sealed class LeaveDirectory(ISender sender) : Endpoint<DirectoryRoute, Ok>
{
    public override async Task<Ok> HandleAsync(DirectoryRoute request, CancellationToken cancellationToken)
    {
        await sender.Send(new LeaveDirectoryCommand(request.DirectoryId), cancellationToken);
        return TypedResults.Ok();
    }
}
