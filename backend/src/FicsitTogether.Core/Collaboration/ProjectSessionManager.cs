using System.Collections.Concurrent;
using FicsitTogether.Core.Charts;
using FicsitTogether.Database.Entities;
using FicsitTogether.Database.Repositories;
using FicsitTogether.DtoLib;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Collaboration;

/// <summary>
/// All projects that are open right now. They live in the memory of this process, so there can only be one instance of the
/// backend. While a project is open, its chart in the database gets overwritten by the next save.
/// </summary>
public sealed class ProjectSessionManager(
    IServiceScopeFactory scopes,
    IProjectBroadcaster broadcaster,
    ChartSanitizer sanitizer,
    TimeProvider time,
    ILoggerFactory loggers)
{
    // Contains the task, so clients that connect while the project is still loading share one session. A session stays in here
    // until everything is saved. Someone who joins in the meantime gets the live document, the database can still have old data
    private readonly ConcurrentDictionary<Guid, Lazy<Task<ProjectSession>>> _sessions = new();
    private readonly ILogger<ProjectSession> _sessionLogger = loggers.CreateLogger<ProjectSession>();
    private volatile bool _stopping;

    internal int OpenProjects => _sessions.Count;

    /// <summary>Does not check whether the user may edit the project.</summary>
    public async Task<ProjectConnection> JoinAsync(Guid projectId, string connectionId, User user)
    {
        while (true)
        {
            if (_stopping) throw new InvalidOperationException("The server is stopping.");

            var loading = _sessions.GetOrAdd(projectId, id => new Lazy<Task<ProjectSession>>(() => LoadAsync(id)));
            try
            {
                var session = await loading.Value;
                if (session.Join(connectionId, user) is { } connection) return connection;
            }
            catch
            {
                Remove(projectId, loading); // Let the next client try again
                throw;
            }

            Remove(projectId, loading);
        }
    }

    /// <summary>Saves what is not saved yet. From now on nobody can join anymore.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _stopping = true;
        await Task.WhenAll(_sessions.Values.Select(async loading =>
        {
            ProjectSession session;
            try
            {
                session = await loading.Value;
            }
            catch
            {
                return; // Could not be loaded, so there is nothing to save
            }

            await session.FlushAsync(cancellationToken);
        }));
    }

    private async Task<ProjectSession> LoadAsync(Guid projectId)
    {
        await using var scope = scopes.CreateAsyncScope();
        var project = await scope.ServiceProvider.GetRequiredService<IProjectRepository>().GetWithChartAsync(projectId, CancellationToken.None);

        return new ProjectSession(projectId, project, broadcaster, SaveAsync, _ => _sessions.TryRemove(projectId, out Lazy<Task<ProjectSession>>? _), sanitizer, time, _sessionLogger);
    }

    private async Task SaveAsync(Guid projectId, string name, string description, ChartDataDto chart, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IProjectRepository>().SaveContentAsync(projectId, name, description, chart, cancellationToken);
    }

    private void Remove(Guid projectId, Lazy<Task<ProjectSession>> loading) =>
        _sessions.TryRemove(new KeyValuePair<Guid, Lazy<Task<ProjectSession>>>(projectId, loading));
}
