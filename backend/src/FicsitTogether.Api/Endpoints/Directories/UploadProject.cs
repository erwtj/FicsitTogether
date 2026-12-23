using System.Net.Mime;
using FicsitTogether.Core.Common;
using FicsitTogether.Core.Projects;
using FicsitTogether.DtoLib;
using MediatR;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FicsitTogether.Api.Endpoints.Directories;

/// <summary>Creates a project from a file that was downloaded before.</summary>
[Post("/api/directories/{directoryId}/upload")]
[RequireAntiforgeryToken(false)] // Only needed with cookies, we use tokens
public sealed class UploadProject(ISender sender) : Endpoint<UploadProject.Request, Created<ProjectDto>>
{
    public sealed record Request(Guid DirectoryId, [FromForm(Name = "file")] IFormFile? File);

    public override async Task<Created<ProjectDto>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        if (request.File is not { } file) throw new BadRequestException("No file uploaded.");

        if (!string.Equals(file.ContentType, MediaTypeNames.Application.Json, StringComparison.OrdinalIgnoreCase))
            throw new UnsupportedMediaTypeException("Only JSON files are allowed.");

        if (file.Length > Limits.MaxProjectSizeBytes)
            throw new BadRequestException($"File exceeds the maximum allowed size of {Limits.MaxProjectSizeBytes / (1024 * 1024)} MB.");

        using var content = new MemoryStream((int)file.Length);
        await file.CopyToAsync(content, cancellationToken);

        var project = await sender.Send(
            new UploadProjectCommand(request.DirectoryId, content.GetBuffer().AsMemory(0, (int)content.Length)), cancellationToken);
        return TypedResults.Created($"/api/projects/{project.Id}", project);
    }
}
