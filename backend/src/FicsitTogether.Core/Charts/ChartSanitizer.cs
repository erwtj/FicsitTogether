using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.RegularExpressions;
using FicsitTogether.DtoLib;

namespace FicsitTogether.Core.Charts;

/// <summary>
/// Rebuilds a chart from the fields we know. Invalid nodes are dropped, and so are the edges that use them, duplicates and
/// everything we don't know. All charts pass through here before they are stored, so a new node type or field that is not
/// added here works in the editor and then disappears after a reload.
/// </summary>
public sealed partial class ChartSanitizer
{
    private const double MaxCoordinate = 1_000_000;
    private const double MaxNodeSize = 10_000;
    private const double MaxAmount = 10_000_000_000; // Items or mL per minute
    private const double MaxOverclockPercentage = 250;
    private const int MaxMovablePointIdLength = 100;
    private const string EdgeType = "item-edge";

    [GeneratedRegex(@"\Anode-[0-9a-f]{32}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NodeIdRegex { get; }

    [GeneratedRegex(@"\Aedge-[0-9a-f]{32}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EdgeIdRegex { get; }

    public static bool IsNodeId(string id) => NodeIdRegex.IsMatch(id);

    public ChartDataDto Sanitize(JsonElement chart) => Sanitize(Array(chart, "nodes"), Array(chart, "edges"));

    public ChartDataDto Sanitize(IEnumerable<JsonElement> rawNodes, IEnumerable<JsonElement> rawEdges)
    {
        var nodes = new OrderedDictionary<string, NodeDto>();
        foreach (var raw in rawNodes.Take(Limits.MaxChartNodes))
        {
            if (SanitizeNode(raw) is { } node) nodes.TryAdd(node.Id, node);
        }

        var edges = new OrderedDictionary<string, EdgeDto>();
        foreach (var raw in rawEdges.Take(Limits.MaxChartEdges))
        {
            if (SanitizeEdge(raw, nodes) is { } edge) edges.TryAdd(edge.Id, edge);
        }

        return new ChartDataDto([.. nodes.Values], [.. edges.Values]);
    }

    private static NodeDto? SanitizeNode(JsonElement raw)
    {
        if (!TryGetString(raw, "id", out var id) || !IsNodeId(id)) return null;
        if (!TryGetString(raw, "type", out var type)) return null;
        if (!TryGet(raw, "position", out var position)) return null;
        if (!TryGetNumber(position, "x", out var x) || !TryGetNumber(position, "y", out var y)) return null;
        if (!TryGet(raw, "data", out var rawData)) return null;

        ChartNodeData? data = type switch
        {
            "recipe-node" => SanitizeRecipeData(rawData),
            "item-spawner-node" => SanitizeItemSpawnerData(rawData),
            "end-node" => SanitizeEndData(rawData),
            "power-node" => SanitizePowerData(rawData),
            _ => null,
        };
        if (data is null) return null;

        return new NodeDto(
            id,
            type,
            new ChartPosition(Math.Clamp(x, -MaxCoordinate, MaxCoordinate), Math.Clamp(y, -MaxCoordinate, MaxCoordinate)),
            data,
            Width: TryGetNumber(raw, "width", out var width) ? Math.Clamp(width, 1, MaxNodeSize) : 200,
            Height: TryGetNumber(raw, "height", out var height) ? Math.Clamp(height, 1, MaxNodeSize) : 100);
    }

    private static RecipeNodeData? SanitizeRecipeData(JsonElement raw)
    {
        if (!TryGetRecipe(raw, out var recipe)) return null;

        var maxSloops = Math.Max(0, GameData.GetBuilding(recipe.ProducedIn)?.SomersloopsNeeded ?? 0);
        if (maxSloops == 0 || !TryGet(raw, "sloopData", out var rawSloops) || rawSloops.ValueKind != JsonValueKind.Array)
            return new RecipeNodeData(recipe.ClassName);

        var sloops = new List<SloopData>();
        foreach (var rawSloop in rawSloops.EnumerateArray())
        {
            // One invalid setup makes all of them unreliable
            if (!TryGetNumber(rawSloop, "sloopAmount", out var amount) || !TryGetNumber(rawSloop, "overclockPercentage", out var overclock))
                return new RecipeNodeData(recipe.ClassName);

            sloops.Add(new SloopData(Math.Clamp(amount, 0, maxSloops), Math.Clamp(overclock, 0, MaxOverclockPercentage)));
        }

        return new RecipeNodeData(recipe.ClassName, sloops);
    }

    private static ItemSpawnerNodeData? SanitizeItemSpawnerData(JsonElement raw)
    {
        if (!TryGetItem(raw, out var item)) return null;
        return new ItemSpawnerNodeData(item, TryGetNumber(raw, "outputAmount", out var amount) ? Math.Clamp(amount, 0, MaxAmount) : 0);
    }

    private static EndNodeData? SanitizeEndData(JsonElement raw)
    {
        if (!TryGetItem(raw, out var item)) return null;
        return new EndNodeData(item, TryGet(raw, "sinkOutput", out var sink) && sink.ValueKind == JsonValueKind.True);
    }

    private static PowerNodeData? SanitizePowerData(JsonElement raw)
    {
        if (!TryGetRecipe(raw, out var recipe)) return null;

        // Only recipes of generators
        var building = GameData.GetBuilding(recipe.ProducedIn);
        return building is null || building.PowerProduction == 0 ? null : new PowerNodeData(recipe.ClassName);
    }

    private static EdgeDto? SanitizeEdge(JsonElement raw, IReadOnlyDictionary<string, NodeDto> nodes)
    {
        if (!TryGetString(raw, "id", out var id) || !EdgeIdRegex.IsMatch(id)) return null;

        if (!TryGetString(raw, "source", out var source) || !nodes.TryGetValue(source, out var sourceNode)) return null;
        if (!TryGetString(raw, "target", out var target) || !nodes.TryGetValue(target, out var targetNode)) return null;

        if (!TryGetString(raw, "sourceHandle", out var sourceHandle) || !HasHandle(sourceNode, "output", OutputCount(sourceNode.Data), sourceHandle)) return null;
        if (!TryGetString(raw, "targetHandle", out var targetHandle) || !HasHandle(targetNode, "input", InputCount(targetNode.Data), targetHandle)) return null;

        TryGet(raw, "data", out var data);
        var throughput = TryGetNumber(data, "throughput", out var amount) ? Math.Clamp(amount, 0, MaxAmount) : 0;
        var points = Array(data, "movablePoints")
            .Take(Limits.MaxMovablePoints)
            .Select(SanitizeMovablePoint)
            .OfType<MovablePoint>()
            .ToList();

        return new EdgeDto(id, EdgeType, source, target, sourceHandle, targetHandle, new ChartEdgeData(throughput, points.Count > 0 ? points : null));
    }

    private static MovablePoint? SanitizeMovablePoint(JsonElement raw)
    {
        if (!TryGetString(raw, "id", out var id) || id.Length is 0 or > MaxMovablePointIdLength) return null;
        if (id.Contains('\0')) return null; // PostgreSQL can't store these, so nothing of the project would be saved anymore
        if (!TryGetNumber(raw, "t", out var t) || t is < 0 or > 1) return null;
        if (!TryGetNumber(raw, "dx", out var dx) || Math.Abs(dx) > MaxCoordinate) return null;
        if (!TryGetNumber(raw, "dy", out var dy) || Math.Abs(dy) > MaxCoordinate) return null;
        return new MovablePoint(id, t, dx, dy);
    }

    private static int InputCount(ChartNodeData data) => data switch
    {
        RecipeNodeData recipe => GameData.GetRecipe(recipe.RecipeClassName)!.Input.Count,
        PowerNodeData power => GameData.GetRecipe(power.RecipeClassName)!.Input.Count, // Its fuel
        EndNodeData => 1,
        _ => 0,
    };

    private static int OutputCount(ChartNodeData data) => data switch
    {
        RecipeNodeData recipe => GameData.GetRecipe(recipe.RecipeClassName)!.Output.Count,
        ItemSpawnerNodeData => 1,
        _ => 0,
    };

    private static bool HasHandle(NodeDto node, string direction, int count, string handle)
    {
        for (var i = 0; i < count; i++)
        {
            if (handle == $"{node.Id}-{direction}-handle-{i}") return true;
        }

        return false;
    }

    private static bool TryGetRecipe(JsonElement raw, [NotNullWhen(true)] out Recipe? recipe)
    {
        recipe = TryGetString(raw, "recipeClassName", out var className) ? GameData.GetRecipe(className) : null;
        return recipe is not null;
    }

    private static bool TryGetItem(JsonElement raw, [NotNullWhen(true)] out string? className) =>
        TryGetString(raw, "itemClassName", out className) && GameData.HasItem(className);

    private static bool TryGet(JsonElement raw, string name, out JsonElement value)
    {
        value = default;
        return raw.ValueKind == JsonValueKind.Object && raw.TryGetProperty(name, out value);
    }

    private static bool TryGetString(JsonElement raw, string name, [NotNullWhen(true)] out string? value)
    {
        value = null;
        if (!TryGet(raw, name, out var element) || element.ValueKind != JsonValueKind.String) return false;

        try
        {
            value = element.GetString();
        }
        catch (InvalidOperationException)
        {
            // Half of a surrogate pair, which is valid JSON but not valid text
        }

        return value is not null;
    }

    private static bool TryGetNumber(JsonElement raw, string name, out double value)
    {
        value = 0;
        return TryGet(raw, name, out var element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetDouble(out value)
            && double.IsFinite(value);
    }

    private static IEnumerable<JsonElement> Array(JsonElement raw, string name) =>
        TryGet(raw, name, out var element) && element.ValueKind == JsonValueKind.Array ? element.EnumerateArray() : [];
}
