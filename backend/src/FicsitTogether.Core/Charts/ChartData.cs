using System.Text.Json;
using System.Text.Json.Serialization;

namespace FicsitTogether.Core.Charts;

// The chart as it is stored and sent. Must stay the same as the types in dtolib/src/index.ts

public sealed record ChartData(IReadOnlyList<ChartNode> Nodes, IReadOnlyList<ChartEdge> Edges)
{
    public static ChartData Empty { get; } = new([], []);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public JsonElement ToJson() => JsonSerializer.SerializeToElement(this, Options);
}

public sealed record ChartPosition(double X, double Y);

public sealed record ChartNode(string Id, string Type, ChartPosition Position, ChartNodeData Data, double Width, double Height);

// Without a discriminator: the type is a field of the node, not of the data
[JsonDerivedType(typeof(RecipeNodeData))]
[JsonDerivedType(typeof(ItemSpawnerNodeData))]
[JsonDerivedType(typeof(EndNodeData))]
[JsonDerivedType(typeof(PowerNodeData))]
public abstract record ChartNodeData;

public sealed record RecipeNodeData(string RecipeClassName, IReadOnlyList<SloopData>? SloopData = null) : ChartNodeData;

public sealed record SloopData(double SloopAmount, double OverclockPercentage);

/// <param name="OutputAmount">Items, or mL for fluids, per minute.</param>
public sealed record ItemSpawnerNodeData(string ItemClassName, double OutputAmount) : ChartNodeData;

public sealed record EndNodeData(string ItemClassName, bool SinkOutput) : ChartNodeData;

public sealed record PowerNodeData(string RecipeClassName) : ChartNodeData;

public sealed record ChartEdge(
    string Id,
    string Type,
    string Source,
    string Target,
    string SourceHandle,
    string TargetHandle,
    ChartEdgeData Data)
{
    /// <summary>What someone has selected is never saved.</summary>
    public bool Selected => false;
}

/// <param name="Throughput">Items, or mL for fluids, per minute.</param>
public sealed record ChartEdgeData(double Throughput, IReadOnlyList<MovablePoint>? MovablePoints = null);

public sealed record MovablePoint(string Id, double T, double Dx, double Dy);
