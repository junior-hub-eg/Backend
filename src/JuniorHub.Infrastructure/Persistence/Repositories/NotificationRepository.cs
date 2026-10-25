using JuniorHub.Application.Platform;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class NotificationRepository(JuniorHubDbContext db) : INotificationRepository
{
    public async Task<IReadOnlyList<Notification>> GetForRecipientAsync(Guid recipientId, bool unreadOnly, int limit, CancellationToken cancellationToken)
    {
        var query = db.Notifications.AsNoTracking().Where(n => n.RecipientId == recipientId);
        if (unreadOnly)
            query = query.Where(n => n.ReadUtc == null);

        return await query
            .OrderByDescending(n => n.CreatedUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountUnreadAsync(Guid recipientId, CancellationToken cancellationToken) =>
        db.Notifications.CountAsync(n => n.RecipientId == recipientId && n.ReadUtc == null, cancellationToken);

    public Task<Notification?> FindAsync(Guid notificationId, Guid recipientId, CancellationToken cancellationToken) =>
        db.Notifications.SingleOrDefaultAsync(n => n.Id == notificationId && n.RecipientId == recipientId, cancellationToken);

    public void Add(Notification notification) => db.Notifications.Add(notification);

    public Task<Notification?> GetLatestAsync(Guid recipientId, NotificationType type, CancellationToken cancellationToken) =>
        db.Notifications.AsNoTracking().Where(n => n.RecipientId == recipientId && n.Type == type)
            .OrderByDescending(n => n.CreatedUtc).FirstOrDefaultAsync(cancellationToken);
}
