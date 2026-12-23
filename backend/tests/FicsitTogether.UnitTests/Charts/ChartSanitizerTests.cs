using System.Text.Json;
using System.Text.Json.Nodes;
using FicsitTogether.Core.Charts;
using FicsitTogether.DtoLib;
using static FicsitTogether.UnitTests.Charts.TestChart;

namespace FicsitTogether.UnitTests.Charts;

public class ChartSanitizerTests
{
    private readonly ChartSanitizer _sanitizer = new();

    private ChartDataDto Sanitize(JsonNode chart) => _sanitizer.Sanitize(chart.ToElement());

    private ChartNodeData? SanitizeData(string type, JsonObject data) =>
        Sanitize(Chart([Node(1, type, data)], [])).Nodes.SingleOrDefault()?.Data;

    [Test]
    public void A_valid_chart_stays_the_same()
    {
        var chart = Chart(
            [
                RecipeNode(1), EndNode(2), SpawnerNode(3),
                Node(4, "power-node", new JsonObject { ["recipeClassName"] = PowerRecipe() }),
            ],
            [Edge(1, 1, 2), Edge(2, 3, 1)]);
        chart["nodes"]![0]!["data"]!["sloopData"] = new JsonArray(new JsonObject { ["sloopAmount"] = 1, ["overclockPercentage"] = 150.5 });
        chart["edges"]![0]!["data"]!["movablePoints"] = new JsonArray(new JsonObject { ["id"] = "p", ["t"] = 0.5, ["dx"] = -3, ["dy"] = 4.25 });

        JsonElement.DeepEquals(Sanitize(chart).ToJson(), chart.ToElement()).ShouldBeTrue();
    }

    [TestCase("null")]
    [TestCase("5")]
    [TestCase("[]")]
    [TestCase("{}")]
    [TestCase("""{"nodes": 1, "edges": {}}""")]
    [TestCase("""{"nodes": [null, 1, "a", [], {}], "edges": [null, 1, "a", [], {}]}""")]
    public void Nonsense_becomes_an_empty_chart(string json)
    {
        var chart = _sanitizer.Sanitize(JsonElement.Parse(json));

        chart.Nodes.ShouldBeEmpty();
        chart.Edges.ShouldBeEmpty();
    }

    [Test]
    public void Unknown_fields_are_dropped()
    {
        var chart = Small();
        chart["nodes"]![0]!["selected"] = true;
        chart["nodes"]![0]!["data"]!["_factor"] = 5;
        chart["edges"]![0]!["selected"] = true;

        JsonElement.DeepEquals(Sanitize(chart).ToJson(), Small().ToElement()).ShouldBeTrue();
    }

    [TestCase("id", "\"node-1\"")]
    [TestCase("id", "\"node-00000000000000000000000000000001\\n\"")]
    [TestCase("id", "\"edge-00000000000000000000000000000001\"")]
    [TestCase("id", "\"\\ud83c\"")]
    [TestCase("type", "\"text-node\"")]
    [TestCase("position", "null")]
    [TestCase("position", """{"x": "1", "y": 2}""")]
    [TestCase("data", "null")]
    [TestCase("data", """{"recipeClassName": "Recipe_Unknown_C"}""")]
    [TestCase("data", """{"recipeClassName": 5}""")]
    public void An_invalid_node_is_dropped_together_with_its_edges(string field, string value)
    {
        var json = Small().ToJsonString();
        var original = Small()["nodes"]![0]![field]!.ToJsonString();
        // As text, because half of a surrogate pair can't be put in a JsonNode
        json = new System.Text.RegularExpressions.Regex($"\"{field}\":{System.Text.RegularExpressions.Regex.Escape(original)}").Replace(json, $"\"{field}\":{value}", 1);

        var chart = _sanitizer.Sanitize(JsonElement.Parse(json));

        chart.Nodes.ShouldHaveSingleItem().Id.ShouldBe(NodeId(2));
        chart.Edges.ShouldBeEmpty();
    }

    [Test]
    public void Numbers_are_kept_within_limits()
    {
        var node = RecipeNode(1);
        node["position"] = new JsonObject { ["x"] = 1e300, ["y"] = -5e6 };
        node["width"] = 0;
        node["height"] = 1e9;

        var result = Sanitize(Chart([node], [])).Nodes.Single();

        result.Position.ShouldBe(new ChartPosition(1_000_000, -1_000_000));
        result.Width.ShouldBe(1);
        result.Height.ShouldBe(10_000);
    }

    [Test]
    public void A_missing_size_gets_a_default()
    {
        var node = RecipeNode(1);
        node.Remove("width");
        node["height"] = "tall";

        var result = Sanitize(Chart([node], [])).Nodes.Single();

        (result.Width, result.Height).ShouldBe((200, 100));
    }

    [Test]
    public void Somersloops_are_limited_by_the_building() =>
        SloopsOf("""[{"sloopAmount": 99, "overclockPercentage": 999}, {"sloopAmount": -1, "overclockPercentage": -1}]""")
            .ShouldBe([new SloopData(1, 250), new SloopData(0, 0)]);

    [TestCase("""[{"sloopAmount": 1, "overclockPercentage": 100}, {"sloopAmount": 1}]""")]
    [TestCase("""{"sloopAmount": 1}""")]
    [TestCase("null")]
    public void One_invalid_somersloop_setup_drops_all_of_them(string sloopData) => SloopsOf(sloopData).ShouldBeNull();

    private IReadOnlyList<SloopData>? SloopsOf(string sloopData) =>
        SanitizeData("recipe-node", new JsonObject { ["recipeClassName"] = "Recipe_IronPlate_C", ["sloopData"] = JsonNode.Parse(sloopData) })
            .ShouldBeOfType<RecipeNodeData>().SloopData;

    [Test]
    public void A_power_node_needs_the_recipe_of_a_generator() =>
        SanitizeData("power-node", new JsonObject { ["recipeClassName"] = "Recipe_IronPlate_C" }).ShouldBeNull();

    [Test]
    public void An_item_without_an_amount_gives_nothing() =>
        SanitizeData("item-spawner-node", new JsonObject { ["itemClassName"] = "Desc_IronPlate_C", ["outputAmount"] = "many" })
            .ShouldBe(new ItemSpawnerNodeData("Desc_IronPlate_C", 0));

    [Test]
    public void Only_true_sinks_the_output() =>
        SanitizeData("end-node", new JsonObject { ["itemClassName"] = "Desc_IronPlate_C", ["sinkOutput"] = "true" })
            .ShouldBe(new EndNodeData("Desc_IronPlate_C", false));

    [Test]
    public void The_first_of_two_nodes_or_edges_with_the_same_id_is_kept()
    {
        var chart = Sanitize(Chart([RecipeNode(1), EndNode(2), EndNode(1)], [Edge(1, 1, 2), Edge(1, 2, 1)]));

        chart.Nodes.Select(node => node.Type).ShouldBe(["recipe-node", "end-node"]);
        chart.Edges.ShouldHaveSingleItem().Source.ShouldBe(NodeId(1));
    }

    [TestCase("id", "edge-1")]
    [TestCase("source", "node-00000000000000000000000000000009")]
    [TestCase("target", "node-00000000000000000000000000000009")]
    [TestCase("sourceHandle", "node-00000000000000000000000000000001-output-handle-1")]
    [TestCase("sourceHandle", "node-00000000000000000000000000000001-input-handle-0")]
    [TestCase("targetHandle", "node-00000000000000000000000000000001-input-handle-0")]
    [TestCase("targetHandle", null)]
    public void An_edge_needs_two_existing_handles(string field, string? value)
    {
        var chart = Small();
        chart["edges"]![0]![field] = value;

        Sanitize(chart).Edges.ShouldBeEmpty();
    }

    [Test]
    public void Invalid_movable_points_are_dropped()
    {
        var chart = Small();
        chart["edges"]![0]!["data"]!["movablePoints"] = JsonNode.Parse("""
            [
                {"id": "ok", "t": 1, "dx": 0, "dy": 0},
                {"id": "", "t": 0.5, "dx": 0, "dy": 0},
                {"id": "a\u0000b", "t": 0.5, "dx": 0, "dy": 0},
                {"id": "t", "t": 1.1, "dx": 0, "dy": 0},
                {"id": "dx", "t": 0.5, "dx": 1000001, "dy": 0},
                {"id": "old", "x": 1, "y": 2},
                null
            ]
            """);

        Sanitize(chart).Edges.Single().Data.MovablePoints.ShouldBe([new MovablePoint("ok", 1, 0, 0)]);
    }

    [Test]
    public void Too_many_nodes_edges_and_points_are_cut_off()
    {
        var chart = Chart(
            [.. Enumerable.Range(1, Limits.MaxChartNodes + 5).Select(RecipeNode)],
            [.. Enumerable.Range(1, Limits.MaxChartEdges + 5).Select(i => Edge(i, 1, 2))]);
        chart["edges"]![0]!["data"]!["movablePoints"] = new JsonArray([.. Enumerable.Range(1, Limits.MaxMovablePoints + 5)
            .Select(i => new JsonObject { ["id"] = $"{i}", ["t"] = 0.5, ["dx"] = 0, ["dy"] = 0 })]);

        var result = Sanitize(chart);

        result.Nodes.Count.ShouldBe(Limits.MaxChartNodes);
        result.Edges.Count.ShouldBe(Limits.MaxChartEdges);
        result.Edges[0].Data.MovablePoints!.Count.ShouldBe(Limits.MaxMovablePoints);
    }

    private static string PowerRecipe()
    {
        using var stream = typeof(GameData).Assembly.GetManifestResourceStream("recipes.json")!;
        return JsonSerializer.Deserialize<List<Recipe>>(stream, JsonSerializerOptions.Web)!
            .First(recipe => GameData.GetBuilding(recipe.ProducedIn)?.PowerProduction > 0).ClassName;
    }
}
