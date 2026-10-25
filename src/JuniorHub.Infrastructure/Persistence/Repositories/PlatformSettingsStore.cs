using JuniorHub.Application.Platform;
using JuniorHub.Domain.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>
/// The System Settings row, kept in memory for a few seconds: every API request checks maintenance mode. A save updates
/// the memory at once, so the admin sees the change right away. A missing row means the defaults.
/// </summary>
internal sealed class PlatformSettingsStore(IServiceScopeFactory scopes, TimeProvider clock) : IPlatformSettings
{
    private static readonly TimeSpan KeepFor = TimeSpan.FromSeconds(10);
    private readonly SemaphoreSlim _lock = new(1, 1);
    private PlatformSettingsDto? _cached;
    private DateTime _cachedAtUtc;

    public async Task<PlatformSettingsDto> GetAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (_cached is { } fresh && now - _cachedAtUtc < KeepFor) return fresh;

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var row = await db.PlatformSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == PlatformSettings.SingletonId, cancellationToken)
            ?? PlatformSettings.Defaults(now);
        return Remember(row, now);
    }

    public async Task<PlatformSettingsDto> SaveAsync(UpdatePlatformSettingsRequest request, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var now = clock.GetUtcNow().UtcDateTime;
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var row = await db.PlatformSettings.SingleOrDefaultAsync(s => s.Id == PlatformSettings.SingletonId, cancellationToken);
            if (row is null)
            {
                row = PlatformSettings.Defaults(now);
                db.PlatformSettings.Add(row);
            }

            row.PlatformName = request.PlatformName!.Trim();
            row.SupportEmail = request.SupportEmail!.Trim();
            row.TimeZone = request.TimeZone!.Trim();
            row.MaintenanceMode = request.MaintenanceMode;
            row.AllowStudentRegistration = request.AllowStudentRegistration;
            row.EmailNotifications = request.EmailNotifications;
            row.UpdatedUtc = now;
            await db.SaveChangesAsync(cancellationToken);
            return Remember(row, now);
        }
        finally
        {
            _lock.Release();
        }
    }

    private PlatformSettingsDto Remember(PlatformSettings row, DateTime now)
    {
        _cached = new PlatformSettingsDto(row.PlatformName, row.SupportEmail, row.TimeZone, row.MaintenanceMode,
            row.AllowStudentRegistration, row.EmailNotifications, row.UpdatedUtc);
        _cachedAtUtc = now;
        return _cached;
    }
}
