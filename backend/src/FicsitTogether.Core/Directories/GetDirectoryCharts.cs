using System.Text.Json;
using FicsitTogether.Core.Common;
using FicsitTogether.Database.Repositories;
using MediatR;

namespace FicsitTogether.Core.Directories;

/// <summary>The charts of all projects in a directory and everything below it.</summary>
public sealed record GetDirectoryChartsQuery(Guid DirectoryId) : IRequest<IReadOnlyList<JsonElement>>, IRequireDirectoryEdit;

internal sealed class GetDirectoryChartsHandler(IProjectRepository projects) : IRequestHandler<GetDirectoryChartsQuery, IReadOnlyList<JsonElement>>
{
    public Task<IReadOnlyList<JsonElement>> Handle(GetDirectoryChartsQuery request, CancellationToken cancellationToken) =>
        projects.GetChartsRecursiveAsync(request.DirectoryId, cancellationToken);
}
