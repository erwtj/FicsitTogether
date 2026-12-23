using FicsitTogether.Core.Collaboration;
using FicsitTogether.DtoLib;
using Microsoft.AspNetCore.SignalR;

namespace FicsitTogether.Api.Collaboration;

/// <summary>Does not wait for the messages. SignalR sends them one by one per connection, in the order of these calls.</summary>
internal sealed class SignalRBroadcaster(IHubContext<ProjectHub, IProjectClient> hub) : IProjectBroadcaster
{
    public void SendIdentity(string connectionId, AwarenessIdentityDto identity) =>
        _ = hub.Clients.Client(connectionId).ReceiveIdentity(identity);

    public void SendUpdate(IReadOnlyList<string> connectionIds, byte[] update)
    {
        if (connectionIds.Count > 0) _ = hub.Clients.Clients(connectionIds).ReceiveUpdate(update);
    }

    public void SendAwareness(IReadOnlyList<string> connectionIds, byte[] awareness)
    {
        if (connectionIds.Count > 0) _ = hub.Clients.Clients(connectionIds).ReceiveAwareness(awareness);
    }
}
