using FicsitTogether.Core.Directories;
using FicsitTogether.DtoLib;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FicsitTogether.Api.Endpoints.Directories;

[Post("/api/directories")]
public sealed class CreateDirectory(ISender sender) : Endpoint<CreateDirectory.Request, Created<DirectoryDto>>
{
    public sealed record Request([FromBody] CreateDirectoryCommand Command);

    public override async Task<Created<DirectoryDto>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        var directory = await sender.Send(request.Command, cancellationToken);
        return TypedResults.Created($"/api/directories/{directory.Id}", directory);
    }
}
