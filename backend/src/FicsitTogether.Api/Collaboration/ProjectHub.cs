using FicsitTogether.Api.Auth;
using FicsitTogether.Core.Collaboration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace FicsitTogether.Api.Collaboration;

/// <summary>
/// The connection of an editor with one project, which is in the query of the URL. The changes themselves are Yjs updates,
/// see <see cref="ProjectSessionManager"/> for what happens with them.
/// </summary>
[Authorize(ProjectAccessRequirement.Policy)]
public sealed class ProjectHub(ProjectSessionManager sessions, ILogger<ProjectHub> logger) : Hub<IProjectClient>
{
    public const string Path = "/hubs/project";

    private static readonly object ConnectionKey = new();

    private ProjectConnection Connection => (ProjectConnection)Context.Items[ConnectionKey]!;

    internal static Guid? GetProjectId(HttpContext context) =>
        Guid.TryParse(context.Request.Query["projectId"], out var id) ? id : null;

    public override async Task OnConnectedAsync()
    {
        // Both are there, otherwise ProjectAccessHandler would have refused the connection
        var http = Context.GetHttpContext()!;
        Context.Items[ConnectionKey] = await sessions.JoinAsync(GetProjectId(http)!.Value, Context.ConnectionId, http.GetUser()!);
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.Items.TryGetValue(ConnectionKey, out var connection)) ((ProjectConnection)connection!).Leave();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Compares documents. The client says what it has, and gets what it is missing. After that it should send what the
    /// server is missing with <see cref="SendUpdate"/>.
    /// </summary>
    /// <param name="stateVector">The Yjs state vector of the client.</param>
    public SyncResponse? Sync(byte[] stateVector)
    {
        SyncResponse? response = null;
        CloseWhenInvalid(() =>
        {
            var (update, serverStateVector) = Connection.GetMissing(stateVector);
            response = new SyncResponse(update, serverStateVector);
        });
        return response;
    }

    /// <param name="update">A Yjs update with what the client changed.</param>
    public void SendUpdate(byte[] update) => CloseWhenInvalid(() => Connection.Update(update));

    /// <param name="awareness">A y-protocols awareness update about the client itself, with what it has selected.</param>
    public void SendAwareness(byte[] awareness) => CloseWhenInvalid(() => Connection.UpdateAwareness(awareness));

    /// <summary>
    /// After an invalid message we don't know anymore whether the client and the server have the same document. The editor
    /// shows a warning when the connection is closed, so nobody continues in a project that is not saved.
    /// </summary>
    private void CloseWhenInvalid(Action handle)
    {
        try
        {
            handle();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Invalid message from connection {ConnectionId}", Context.ConnectionId);
            Context.Abort();
        }
    }
}
