using JuniorHub.Application.Interns;
using JuniorHub.Infrastructure.Interns;
using Microsoft.Extensions.Options;

namespace JuniorHub.Api.Live;

/// <summary>
/// Two minutes after start-up and then every Figma:PollMinutes (15 by default, never under 5), reads the Figma files of
/// running squads (3 Dec 2026: webhooks need a paid Figma plan). Does nothing until Figma__AccessToken is set; each version
/// and comment is recorded once, so running it often is safe.
/// </summary>
internal sealed class FigmaPollService(IServiceScopeFactory scopes, IOptions<FigmaOptions> options, ILogger<FigmaPollService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);
            await RunAsync(stoppingToken);
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(5, options.Value.PollMinutes)));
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
            var (files, recorded) = await scope.ServiceProvider.GetRequiredService<FigmaPollJob>().RunAsync(cancellationToken);
            if (files > 0) logger.LogInformation("Figma read: {Files} files checked, {Recorded} new activities.", files, recorded);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The Figma read failed.");
        }
    }
}
