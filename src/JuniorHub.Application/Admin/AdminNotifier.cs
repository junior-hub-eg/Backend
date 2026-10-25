using JuniorHub.Application.Platform;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Admin;

/// <summary>Sends one notification to every admin, for requests that wait for them.</summary>
public sealed class AdminNotifier(IAdminRepository admins, NotificationService notifications)
{
    public async Task NotifyAsync(NotificationType type, string link, string? extraText, string textAr, string textEn, CancellationToken cancellationToken)
    {
        foreach (var admin in await admins.GetAdminsAsync(cancellationToken))
            await notifications.SendAsync(admin.Id, type, link, extraText, textAr, textEn, cancellationToken);
    }
}
