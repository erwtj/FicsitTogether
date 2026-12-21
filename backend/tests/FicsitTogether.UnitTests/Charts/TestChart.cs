using System.Text.Json;
using System.Text.Json.Nodes;

namespace FicsitTogether.UnitTests.Charts;

/// <summary>Makes valid parts of a chart, so a test only has to change what it is about.</summary>
internal static class TestChart
{
    public static string NodeId(int number) => $"node-{number:x32}";

    public static string EdgeId(int number) => $"edge-{number:x32}";

    public static JsonObject Node(int number, string type, JsonObject data) => new()
    {
        ["id"] = NodeId(number),
        ["type"] = type,
        ["position"] = new JsonObject { ["x"] = 10, ["y"] = 20 },
        ["data"] = data,
        ["width"] = 200,
        ["height"] = 100,
    };

    /// <summary>One input, one output, and room for one Somersloop.</summary>
    public static JsonObject RecipeNode(int number) =>
        Node(number, "recipe-node", new JsonObject { ["recipeClassName"] = "Recipe_IronPlate_C" });

    public static JsonObject EndNode(int number) =>
        Node(number, "end-node", new JsonObject { ["itemClassName"] = "Desc_IronPlate_C", ["sinkOutput"] = true });

    public static JsonObject SpawnerNode(int number) =>
        Node(number, "item-spawner-node", new JsonObject { ["itemClassName"] = "Desc_IronIngot_C", ["outputAmount"] = 30 });

    public static JsonObject Edge(int number, int source, int target) => new()
    {
        ["id"] = EdgeId(number),
        ["type"] = "item-edge",
        ["source"] = NodeId(source),
        ["target"] = NodeId(target),
        ["sourceHandle"] = $"{NodeId(source)}-output-handle-0",
        ["targetHandle"] = $"{NodeId(target)}-input-handle-0",
        ["data"] = new JsonObject { ["throughput"] = 30 },
        ["selected"] = false,
    };

    public static JsonObject Chart(JsonNode[] nodes, JsonNode[] edges) => new()
    {
        ["nodes"] = new JsonArray(nodes),
        ["edges"] = new JsonArray(edges),
    };

    /// <summary>A recipe that is connected with a sink.</summary>
    public static JsonObject Small() => Chart([RecipeNode(1), EndNode(2)], [Edge(1, 1, 2)]);

    public static JsonElement ToElement(this JsonNode node) => JsonSerializer.SerializeToElement(node);
}
