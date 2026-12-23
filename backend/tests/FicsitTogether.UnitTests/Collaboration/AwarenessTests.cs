using System.Text.Json.Nodes;
using FicsitTogether.Core.Collaboration;
using FicsitTogether.Core.Collaboration.Yjs;
using static FicsitTogether.UnitTests.Charts.TestChart;

namespace FicsitTogether.UnitTests.Collaboration;

public class AwarenessTests
{
    private readonly Awareness _awareness = new();

    [Test]
    public void A_newer_state_replaces_an_older_one()
    {
        _awareness.Set(1, 1, "\"a\"").ShouldNotBeNull();
        var update = _awareness.Set(1, 2, "\"b\"").ShouldNotBeNull();

        var (clock, state) = YjsClient.ReadAwareness(update)[1];
        clock.ShouldBe(2UL);
        state.GetString().ShouldBe("b");
    }

    [Test]
    public void An_older_or_repeated_state_is_ignored()
    {
        _awareness.Set(1, 2, "\"b\"");

        _awareness.Set(1, 2, "\"c\"").ShouldBeNull();
        _awareness.Set(1, 1, "\"a\"").ShouldBeNull();
        YjsClient.ReadAwareness(_awareness.EncodeAll())[1].State.GetString().ShouldBe("b");
    }

    [Test]
    public void The_same_state_again_is_not_sent_to_others()
    {
        _awareness.Set(1, 1, "\"a\"");

        _awareness.Set(1, 2, "\"a\"").ShouldBeNull();
    }

    [Test]
    public void Someone_who_left_is_not_in_the_list_anymore()
    {
        _awareness.Set(1, 5, "\"a\"");
        _awareness.Set(2, 1, "\"b\"");

        var update = _awareness.Remove(1).ShouldNotBeNull();

        // Yjs only removes a client for the same clock when the state is null
        var (clock, state) = YjsClient.ReadAwareness(update)[1];
        clock.ShouldBe(5UL);
        state.ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        YjsClient.ReadAwareness(_awareness.EncodeAll()).Keys.ShouldBe([2UL]);
        _awareness.Remove(1).ShouldBeNull();
    }

    [Test]
    public void Only_the_selection_is_taken_from_a_message()
    {
        var message = AwarenessMessage.Parse(YjsMessages.Awareness).ShouldNotBeNull();

        message.AwarenessId.ShouldBe(1111UL);
        message.SelectedNodes.ShouldBe([NodeId(1)]);
    }

    [Test]
    public void Without_a_state_someone_is_offline() =>
        AwarenessMessage.Parse(YjsClient.Awareness(1, 1, null))!.SelectedNodes.ShouldBeNull();

    [Test]
    public void A_state_without_a_selection_has_nothing_selected()
    {
        AwarenessMessage.Parse(YjsClient.Awareness(1, 1, new JsonObject()))!.SelectedNodes.ShouldBeEmpty();
        AwarenessMessage.Parse(YjsClient.Awareness(1, 1, new JsonObject { ["selectedNodes"] = "all" }))!.SelectedNodes.ShouldBeEmpty();
    }

    [Test]
    public void A_message_about_several_clients_is_ignored() => AwarenessMessage.Parse([2, 1, 1, 0, 2, 1, 0]).ShouldBeNull();

    [Test]
    public void A_damaged_message_is_refused()
    {
        Should.Throw<InvalidYjsMessageException>(() => AwarenessMessage.Parse([1, 1]));
        Should.Throw<InvalidYjsMessageException>(() => AwarenessMessage.Parse([1, 1, 1, 1, (byte)'{']));
    }
}

public class ConnectionColorTests
{
    [Test]
    public void Nobody_gets_the_color_of_someone_else()
    {
        var taken = new HashSet<string>();
        for (var i = 0; i < 50; i++) taken.Add(ConnectionColor.Pick(taken)).ShouldBeTrue();
    }
}
