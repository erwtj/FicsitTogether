using System.Text.Json;
using FicsitTogether.Core.Collaboration;
using FicsitTogether.Core.Collaboration.Yjs;
using FicsitTogether.Database.Entities;
using FicsitTogether.UnitTests.Charts;
using static FicsitTogether.UnitTests.Charts.TestChart;

namespace FicsitTogether.UnitTests.Collaboration;

public class ProjectDocumentTests
{
    private static ProjectDocument Load(JsonElement chart) => new(new Project
    {
        Id = Guid.NewGuid(), DirectoryId = Guid.NewGuid(), Name = "Iron 🏭", Description = "Plates", Chart = chart,
    });

    private static IEnumerable<string?> Ids(IEnumerable<JsonElement> values) => values.Select(value => value.GetProperty("id").GetString());

    [Test]
    public void A_loaded_chart_is_the_same_when_it_is_read()
    {
        using var document = Load(Small().ToElement());

        var content = document.Read();

        (content.Name, content.Description).ShouldBe(("Iron 🏭", "Plates"));
        content.Nodes.Count.ShouldBe(2);
        JsonElement.DeepEquals(content.Nodes.Single(node => node.GetProperty("id").GetString() == NodeId(1)), RecipeNode(1).ToElement()).ShouldBeTrue();
        JsonElement.DeepEquals(content.Edges.Single(), Edge(1, 1, 2).ToElement()).ShouldBeTrue();
    }

    [Test]
    public void Messages_of_the_real_Yjs_are_understood()
    {
        using var document = new ProjectDocument(null);
        foreach (var update in new[] { YjsMessages.AddRecipe, YjsMessages.AddSink, YjsMessages.AddEdge })
        {
            document.Apply(update).ShouldNotBeNull();
        }

        var content = document.Read();

        content.Nodes.Count.ShouldBe(2);
        content.Edges.Single().GetProperty("data").GetProperty("throughput").GetDouble().ShouldBe(12_345_678_901);
        content.Edges.Single().GetProperty("data").GetProperty("movablePoints")[0].GetProperty("t").GetDouble().ShouldBe(0.5);
    }

    [Test]
    public void The_id_of_the_document_is_safe_in_javascript()
    {
        using var document = new ProjectDocument(null);

        var reader = new YjsReader(document.GetMissing([0]).StateVector);
        reader.ReadVarUint().ShouldBe(1UL);
        reader.ReadVarUint().ShouldBeLessThan(1UL << 53);
    }

    [Test]
    public void A_name_from_the_real_Yjs_is_understood()
    {
        // Setting the same key without having the document is a conflict, in which the highest id wins. So not a ProjectDocument
        var client = new YjsClient();
        client.Apply(YjsMessages.SetName);
        client.Apply(YjsMessages.Everything);

        client.Get("metadata", "name")!.Value.GetString().ShouldBe("Zoë 🏭");
    }

    [Test]
    public void Something_that_is_already_known_is_not_a_change()
    {
        using var document = new ProjectDocument(null);
        document.Apply(YjsMessages.AddRecipe).ShouldNotBeNull();

        document.Apply(YjsMessages.AddRecipe).ShouldBeNull();
    }

    [Test]
    public void A_client_gets_exactly_what_it_is_missing()
    {
        using var document = Load(Small().ToElement());
        var client = new YjsClient();

        client.Apply(document.GetMissing([0]).Update);
        client.Keys("nodes").ShouldBe([NodeId(1), NodeId(2)]);

        // And the other way around
        client.Set("nodes", NodeId(3), EndNode(3));
        document.Apply(client.MissingFor(document.GetMissing(client.StateVector()).StateVector));
        document.Read().Nodes.Count.ShouldBe(3);
    }

    [Test]
    public void An_edge_is_removed_when_one_of_its_nodes_is_deleted()
    {
        using var document = Load(Small().ToElement());
        var client = new YjsClient();
        client.Apply(document.GetMissing([0]).Update);
        document.RemoveDanglingEdges().ShouldBeNull();

        document.Apply(client.Delete("nodes", NodeId(2)));
        client.Apply(document.RemoveDanglingEdges().ShouldNotBeNull());

        document.Read().Edges.ShouldBeEmpty();
        client.Keys("edges").ShouldBeEmpty();
    }

    [Test]
    public void An_edge_to_a_node_that_does_not_exist_is_removed()
    {
        using var document = Load(Small().ToElement());
        document.RemoveDanglingEdges();

        document.Apply(new YjsClient().Set("edges", EdgeId(2), Edge(2, 1, 9)));
        document.RemoveDanglingEdges().ShouldNotBeNull();

        Ids(document.Read().Edges).ShouldBe([EdgeId(1)]);
    }

    [Test]
    public void Edges_stay_as_long_as_an_earlier_message_is_missing()
    {
        using var document = Load(Small().ToElement());
        var client = new YjsClient();
        client.Apply(document.GetMissing([0]).Update);
        document.RemoveDanglingEdges();

        // Replacing a node is a deletion and a new value. Without the message before it, only the deletion can be applied
        var first = client.Set("nodes", NodeId(3), EndNode(3));
        var second = client.Set("nodes", NodeId(2), EndNode(2));

        document.Apply(second);
        document.RemoveDanglingEdges().ShouldBeNull();
        document.Read().Edges.Count.ShouldBe(1);

        document.Apply(first);
        document.RemoveDanglingEdges().ShouldBeNull();
        var content = document.Read();
        content.Edges.Count.ShouldBe(1);
        content.Nodes.Count.ShouldBe(3);
    }

    [Test]
    public void Invalid_messages_are_refused()
    {
        using var document = Load(Small().ToElement());

        Should.Throw<InvalidYjsMessageException>(() => document.Apply([1, 2, 3]));
        Should.Throw<InvalidYjsMessageException>(() => document.GetMissing([9, 9]));

        document.Read().Nodes.Count.ShouldBe(2);
    }

    [TestCase("null")]
    [TestCase("""{"nodes": null}""")]
    [TestCase("""{"nodes": [null, {"id": 5}, {}]}""")]
    public void An_old_chart_with_a_strange_shape_can_be_loaded(string chart)
    {
        using var document = Load(JsonElement.Parse(chart));

        document.Read().Nodes.ShouldBeEmpty();
    }
}
