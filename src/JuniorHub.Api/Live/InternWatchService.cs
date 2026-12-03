using JuniorHub.Application.Interns;

namespace JuniorHub.Api.Live;

/// <summary>
/// A minute after start-up and then every hour, runs the internship watch (phase D): deadline reminders, inactivity
/// alerts and the squad-at-risk flag. Each notification is sent once, so running it often is safe.
/// </summary>
internal sealed class InternWatchService(IServiceScopeFactory scopes, ILogger<InternWatchService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            await RunAsync(stoppingToken);
            using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
            while (await timer.WaitForNextTickAsync(stoppingToken)) await RunAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var (squads, sent, atRisk) = await scope.ServiceProvider.GetRequiredService<InternWatchJob>().RunAsync(cancellationToken);
            logger.LogInformation("Internship watch: {Squads} squads checked, {Sent} notifications sent, {AtRisk} at risk.", squads, sent, atRisk);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The internship watch failed.");
        }
    }
}
