using JuniorHub.Application.Admin;
using JuniorHub.Application.Certificates;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Api.Live;

/// <summary>
/// A minute after start-up and then every hour, gives every student the certificates they earned and do not have yet
/// (each finished course level, track and squad project, 26 Oct 2026): they wait for the admin's signature, the admins
/// are told, and the log lists them. It catches what finished before the certificates existed and anything a hook missed.
/// </summary>
internal sealed class CertificateScanService(IServiceScopeFactory scopes, ILogger<CertificateScanService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            await ScanAsync(stoppingToken);
            using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
            while (await timer.WaitForNextTickAsync(stoppingToken)) await ScanAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task ScanAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var added = await scope.ServiceProvider.GetRequiredService<TrackCertificateScanner>().AddMissingAsync(null, cancellationToken);
            if (added.Count == 0) return;

            foreach (var c in added)
                logger.LogInformation("Certificate waiting for approval: student {StudentId}, {Kind} {Title}.", c.StudentId, c.Kind,
                    c.ModuleTitle is null ? c.TrackName : $"{c.ModuleTitle} · {c.Level}");
            logger.LogInformation("Found {Count} earned certificates the students did not have.", added.Count);

            await scope.ServiceProvider.GetRequiredService<AdminNotifier>().NotifyAsync(NotificationType.CertificatesPending, "/admin/certificates",
                added.Count.ToString(),
                $"{added.Count} شهادة جديدة في انتظار توقيعك.", $"{added.Count} new certificates are waiting for your signature.", cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Could not look for earned certificates.");
        }
    }
}
