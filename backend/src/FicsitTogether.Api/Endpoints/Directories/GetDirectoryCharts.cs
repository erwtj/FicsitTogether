using System.Text.Json;
using FicsitTogether.Core.Directories;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Directories;

[Get("/api/directories/{directoryId}/charts")]
public sealed class GetDirectoryCharts(ISender sender) : Endpoint<DirectoryRoute, Ok<IReadOnlyList<JsonElement>>>
{
    public override async Task<Ok<IReadOnlyList<JsonElement>>> HandleAsync(DirectoryRoute request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetDirectoryChartsQuery(request.DirectoryId), cancellationToken));
}
