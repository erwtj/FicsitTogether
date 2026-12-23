using System.Net.Mime;
using System.Text.Json;
using FicsitTogether.Core.Projects;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Projects;

[Get("/api/projects/{projectId}/download")]
public sealed class DownloadProject(ISender sender) : Endpoint<ProjectRoute, FileContentHttpResult>
{
    public override async Task<FileContentHttpResult> HandleAsync(ProjectRoute request, CancellationToken cancellationToken)
    {
        var project = await sender.Send(new DownloadProjectQuery(request.ProjectId), cancellationToken);
        return TypedResults.File(
            JsonSerializer.SerializeToUtf8Bytes(project, JsonSerializerOptions.Web),
            MediaTypeNames.Application.Json,
            $"{project.Name}.json");
    }
}
