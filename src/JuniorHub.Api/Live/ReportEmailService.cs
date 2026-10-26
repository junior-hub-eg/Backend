using JuniorHub.Application.Reports;

namespace JuniorHub.Api.Live;

/// <summary>
/// Every 15 minutes, emails the scheduled reports that are due (08:00 Cairo time on the chosen day, once per week or
/// month, 26 Oct 2026). A failure is logged and the next round tries again; it never stops the site.
/// </summary>
internal sealed class ReportEmailService(IServiceScopeFactory scopes, ILogger<ReportEmailService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);
            await SendAsync(stoppingToken);
            using var timer = new PeriodicTimer(Interval);
            while (await timer.WaitForNextTickAsync(stoppingToken)) await SendAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task SendAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var sent = await scope.ServiceProvider.GetRequiredService<DueReportSender>().SendDueAsync(
                (userId, exception) => logger.LogError(exception, "Could not send the scheduled report of user {UserId}.", userId), cancellationToken);
            if (sent > 0) logger.LogInformation("Sent {Count} scheduled report emails.", sent);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Could not send the scheduled report emails.");
        }
    }
}
