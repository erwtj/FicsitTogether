using System.Text.Json;
using System.Text.Json.Serialization;
using FicsitTogether.Core.Common;
using FicsitTogether.DtoLib;

namespace FicsitTogether.Core.Projects;

/// <summary>A project as a JSON file, which people can download and upload again.</summary>
public sealed record ProjectFile(string Name, string Description, JsonElement Chart)
{
    /// <summary>
    /// Checks the general shape of an uploaded file, so someone who picks the wrong file hears about it instead of
    /// getting an empty project. The details of the chart are up to <see cref="Charts.ChartSanitizer"/>.
    /// </summary>
    public static ProjectFile Parse(ReadOnlyMemory<byte> json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var content = document.Deserialize<Content>(Options)
                ?? throw new BadRequestException(InvalidProject);
            Validate(content);

            return new ProjectFile(content.Name, content.Description, document.RootElement.GetProperty("chart").Clone());
        }
        // A syntax error comes from JsonDocument and has no path, a value of the wrong type does
        catch (JsonException exception)
        {
            throw new BadRequestException(exception.Path is null ? "Invalid JSON file." : InvalidProject);
        }
        catch (InvalidOperationException) // Text with half of a surrogate pair
        {
            throw new BadRequestException("Invalid JSON file.");
        }
    }

    private const string InvalidProject = "This file is not a valid project.";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        RespectNullableAnnotations = true,
        NumberHandling = JsonNumberHandling.Strict,
    };

    private static void Validate(Content content)
    {
        // Nullable annotations are not checked for the values in a list
        if (content.Chart.Nodes.Contains(null!) || content.Chart.Edges.Contains(null!))
            throw new BadRequestException(InvalidProject);
        if (content.Name.Length > Limits.MaxNameLength)
            throw new BadRequestException($"Project name must be at most {Limits.MaxNameLength} characters");
        if (content.Description.Length > Limits.MaxDescriptionLength)
            throw new BadRequestException($"Project description must be at most {Limits.MaxDescriptionLength} characters");
        if (content.Chart.Nodes.Count > Limits.MaxChartNodes)
            throw new BadRequestException($"Maximum {Limits.MaxChartNodes} nodes allowed");
        if (content.Chart.Edges.Count > Limits.MaxChartEdges)
            throw new BadRequestException($"Maximum {Limits.MaxChartEdges} edges allowed");
        if (content.Chart.Edges.Any(edge => edge.Data.MovablePoints?.Count > Limits.MaxMovablePoints))
            throw new BadRequestException($"Maximum {Limits.MaxMovablePoints} movable points per edge");
    }

    // Only used to check which fields are there

    private sealed record Content(
        [property: JsonRequired] string Name,
        [property: JsonRequired] string Description,
        [property: JsonRequired] ChartShape Chart);

    private sealed record ChartShape([property: JsonRequired] List<Node> Nodes, [property: JsonRequired] List<Edge> Edges);

    private sealed record Node(
        [property: JsonRequired] string Id,
        [property: JsonRequired] string Type,
        [property: JsonRequired] Position Position,
        [property: JsonRequired] Dictionary<string, JsonElement> Data,
        [property: JsonRequired] double Width,
        [property: JsonRequired] double Height);

    private sealed record Position([property: JsonRequired] double X, [property: JsonRequired] double Y);

    private sealed record Edge(
        [property: JsonRequired] string Id,
        [property: JsonRequired] string Type,
        [property: JsonRequired] string Source,
        [property: JsonRequired] string Target,
        [property: JsonRequired] EdgeData Data,
        string? SourceHandle,
        string? TargetHandle);

    private sealed record EdgeData([property: JsonRequired] double Throughput, List<JsonElement>? MovablePoints);
}
