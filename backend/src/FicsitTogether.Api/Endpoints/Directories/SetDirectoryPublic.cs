using FicsitTogether.Core.Directories;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FicsitTogether.Api.Endpoints.Directories;

[Put("/api/directories/{directoryId}/public")]
public sealed class SetDirectoryPublic(ISender sender) : Endpoint<SetDirectoryPublic.Request, Ok>
{
    public sealed record Request(Guid DirectoryId, [FromBody] Body Body);

    public sealed record Body(bool? IsPublic);

    public override async Task<Ok> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        await sender.Send(new SetDirectoryPublicCommand(request.DirectoryId, request.Body.IsPublic), cancellationToken);
        return TypedResults.Ok();
    }
}
