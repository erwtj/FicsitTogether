using FicsitTogether.Core.Collaboration;

namespace FicsitTogether.Api.Collaboration;

/// <summary>Saves all open projects before the process stops.</summary>
internal sealed class SaveOnShutdown(ProjectSessionManager sessions, IHostApplicationLifetime lifetime, ILogger<SaveOnShutdown> logger) : IHostedService
{
    /// <summary>Docker sends a SIGTERM on every deploy, and kills the process 10 seconds later.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);

    private Task _saving = Task.CompletedTask;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        // Starts together with closing the connections, instead of after it
        lifetime.ApplicationStopping.Register(() =>
        {
            logger.LogInformation("Stopping, saving open projects");
            _saving = sessions.StopAsync(CancellationToken.None);
        });
        return Task.CompletedTask;
    }

    /// <summary>Called after the web server has stopped, so nothing can change anymore.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _saving.WaitAsync(cancellationToken);
        await sessions.StopAsync(cancellationToken); // What changed since then
    }
}
