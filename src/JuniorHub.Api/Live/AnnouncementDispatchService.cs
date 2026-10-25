using JuniorHub.Application.MentorArea;

namespace JuniorHub.Api.Live;

/// <summary>Every minute, sends the mentors' scheduled announcements whose time has come (design M7, 26 Oct 2026).</summary>
internal sealed class AnnouncementDispatchService(IServiceScopeFactory scopes, ILogger<AnnouncementDispatchService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var sent = await scope.ServiceProvider.GetRequiredService<MentorAnnouncementDispatcher>().SendDueAsync(stoppingToken);
                if (sent > 0) logger.LogInformation("Sent {Count} scheduled announcements.", sent);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Could not send the scheduled announcements.");
            }
        }
    }
}
