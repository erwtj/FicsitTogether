using System.Text;
using System.Text.Json.Nodes;
using FicsitTogether.Core.Common;
using FicsitTogether.Core.Projects;
using FicsitTogether.DtoLib;
using FicsitTogether.UnitTests.Charts;

namespace FicsitTogether.UnitTests.Projects;

public class ProjectFileTests
{
    private static JsonObject File() => new() { ["name"] = "Iron", ["description"] = "", ["chart"] = TestChart.Small() };

    private static ProjectFile Parse(string json) => ProjectFile.Parse(Encoding.UTF8.GetBytes(json));

    private static string ErrorFor(string json) => Should.Throw<BadRequestException>(() => Parse(json)).Message;

    [Test]
    public void A_downloaded_project_can_be_read()
    {
        var file = Parse(File().ToJsonString());

        file.Name.ShouldBe("Iron");
        file.Description.ShouldBe("");
        file.Chart.GetProperty("nodes").GetArrayLength().ShouldBe(2);
    }

    [Test]
    public void Movable_points_are_allowed()
    {
        var file = File();
        file["chart"]!["edges"]![0]!["data"]!["movablePoints"] = new JsonArray(new JsonObject { ["id"] = "p", ["t"] = 0.5, ["dx"] = 1, ["dy"] = 1 });

        Should.NotThrow(() => Parse(file.ToJsonString()));
    }

    [TestCase("")]
    [TestCase("{")]
    [TestCase("this is not JSON")]
    public void A_file_that_is_not_json_is_refused(string json) => ErrorFor(json).ShouldBe("Invalid JSON file.");

    [TestCase("null")]
    [TestCase("[]")]
    [TestCase("{}")]
    [TestCase("""{"name": "a", "description": "b"}""")]
    [TestCase("""{"name": null, "description": "b", "chart": {"nodes": [], "edges": []}}""")]
    [TestCase("""{"name": "a", "description": "b", "chart": {"nodes": [{"id": "x"}], "edges": []}}""")]
    [TestCase("""{"name": "a", "description": "b", "chart": {"nodes": [null], "edges": []}}""")]
    [TestCase("""{"name": "a", "description": "b", "chart": {"nodes": [], "edges": [null]}}""")]
    [TestCase("""{"name": "a", "description": "b", "chart": {"nodes": [], "edges": 5}}""")]
    public void Json_that_is_not_a_project_is_refused(string json) => ErrorFor(json).ShouldBe("This file is not a valid project.");

    [Test]
    public void Long_texts_are_refused()
    {
        var file = File();
        file["name"] = new string('a', Limits.MaxNameLength + 1);
        ErrorFor(file.ToJsonString()).ShouldBe("Project name must be at most 35 characters");

        file = File();
        file["description"] = new string('a', Limits.MaxDescriptionLength + 1);
        ErrorFor(file.ToJsonString()).ShouldBe("Project description must be at most 255 characters");
    }

    [Test]
    public void Too_many_nodes_are_refused()
    {
        var file = File();
        file["chart"]!["nodes"] = new JsonArray([.. Enumerable.Range(0, Limits.MaxChartNodes + 1).Select(TestChart.RecipeNode)]);

        ErrorFor(file.ToJsonString()).ShouldBe("Maximum 2000 nodes allowed");
    }
}
