using FicsitTogether.DtoLib;
using MessagePack;
using Microsoft.AspNetCore.SignalR.Protocol;

namespace FicsitTogether.UnitTests.Api;

/// <summary>The frontend reads these messages by name, and the .NET client of the integration tests would accept other names.</summary>
public class HubMessageTests
{
    [Test]
    public void An_identity_looks_like_the_type_in_dtolib()
    {
        var id = Guid.NewGuid();

        Send(new AwarenessIdentityDto(new MinimalUserInfoDto(id, "pioneer"), "#4dabf7"))
            .ShouldContain($$"""{"user":{"id":"{{id}}","username":"pioneer"},"color":"#4dabf7"}""", Case.Sensitive);
    }

    [Test]
    public void A_sync_response_has_the_names_of_the_frontend() =>
        Send(new SyncResponse([1], [2])).ShouldContain("""{"update":"AQ==","stateVector":"Ag=="}""", Case.Sensitive);

    /// <summary>What goes over the WebSocket, as JSON.</summary>
    private static string Send(object message)
    {
        var bytes = new MessagePackHubProtocol().GetMessageBytes(new InvocationMessage("Receive", [message]));
        return MessagePackSerializer.ConvertToJson(bytes[LengthPrefix(bytes)..]);
    }

    private static int LengthPrefix(ReadOnlyMemory<byte> bytes)
    {
        var length = 0;
        while ((bytes.Span[length++] & 0x80) != 0) { }
        return length;
    }
}
