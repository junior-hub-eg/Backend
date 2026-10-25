using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Auth;
using JuniorHub.Application.Common;
using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Platform;

namespace JuniorHub.Application.Platform;

// ─── Repository ──────────────────────────────────────────────────────────────

public interface INotificationRepository
{
    /// <summary>Notifications for a recipient, newest first. Optionally only unread.</summary>
    Task<IReadOnlyList<Notification>> GetForRecipientAsync(Guid recipientId, bool unreadOnly, int limit, CancellationToken cancellationToken);

    /// <summary>Unread count for a recipient.</summary>
    Task<int> CountUnreadAsync(Guid recipientId, CancellationToken cancellationToken);

    /// <summary>One notification, tracked, or null.</summary>
    Task<Notification?> FindAsync(Guid notificationId, Guid recipientId, CancellationToken cancellationToken);

    /// <summary>The recipient's newest notification of that type, or null.</summary>
    Task<Notification?> GetLatestAsync(Guid recipientId, NotificationType type, CancellationToken cancellationToken);

    void Add(Notification notification);
}

// ─── DTOs ────────────────────────────────────────────────────────────────────

public sealed record NotificationDto(
    Guid Id,
    string Type,
    string? TextAr,
    string? TextEn,
    string? Link,
    string? ExtraText,
    DateTime CreatedUtc,
    bool IsRead);

// ─── Service ─────────────────────────────────────────────────────────────────

/// <summary>Creates and persists a notification. Delivers live via SignalR /hubs/live and email when enabled.</summary>
public sealed class NotificationService(
    INotificationRepository notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILiveUpdates? liveUpdates = null,
    IPlatformSettings? settings = null,
    IEmailSender? emailSender = null,
    IUserRepository? users = null,
    MentorArea.IMentorAreaRepository2? mentorSettings = null)
{
    /// <summary>
    /// The same notification to many people at once (a class): saved together and pushed live, without email, so a
    /// teacher's broadcast or new assignment returns at once instead of sending one email per student.
    /// </summary>
    public async Task SendToManyAsync(
        IEnumerable<Guid> recipientIds,
        NotificationType type,
        string? link = null,
        string? extraText = null,
        string? textAr = null,
        string? textEn = null,
        CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var sent = recipientIds.Distinct().Select(id => new Notification(id, type, link, extraText, now, textAr, textEn)).ToList();
        if (sent.Count == 0) return;
        foreach (var n in sent) notifications.Add(n);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (liveUpdates is null) return;
        foreach (var n in sent)
        {
            try
            {
                await liveUpdates.NotificationReceivedAsync(
                    n.RecipientId, new NotificationEvent(n.Id, n.Type.ToString(), n.TextAr, n.TextEn, n.Link, n.ExtraText, n.CreatedUtc), cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Live push failed; the notification is saved
            }
        }
    }

    public async Task SendAsync(
        Guid recipientId,
        NotificationType type,
        string? link = null,
        string? extraText = null,
        string? textAr = null,
        string? textEn = null,
        CancellationToken cancellationToken = default)
    {
        var notification = new Notification(recipientId, type, link, extraText, clock.GetUtcNow().UtcDateTime, textAr, textEn);
        notifications.Add(notification);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (liveUpdates is not null)
        {
            try
            {
                await liveUpdates.NotificationReceivedAsync(
                    recipientId,
                    new NotificationEvent(notification.Id, notification.Type.ToString(), notification.TextAr, notification.TextEn, notification.Link, notification.ExtraText, notification.CreatedUtc),
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Live push failed; in-app notification is already saved
            }
        }

        if (settings is not null && emailSender is not null && users is not null)
        {
            try
            {
                var platformSettings = await settings.GetAsync(cancellationToken);
                // A mentor can turn some kinds of email off (design M9, 26 Oct 2026).
                var wanted = true;
                if (mentorSettings is not null && MentorArea.MentorEmailCategories.For(type) is { } category
                    && await mentorSettings.GetNotificationSettingsAsync(recipientId, cancellationToken) is { } mine)
                    wanted = category(mine);
                if (platformSettings.EmailNotifications && wanted)
                {
                    var user = await users.FindByIdAsync(recipientId, cancellationToken);
                    if (user is not null && !string.IsNullOrWhiteSpace(user.Email))
                    {
                        var subject = textAr ?? textEn ?? $"Junior Hub: {type}";
                        var body = $"{subject}\n\n{(notification.ExtraText ?? "")}\n\n{(notification.Link ?? "")}";
                        await emailSender.SendAsync(new EmailMessage(user.Email, subject, body), cancellationToken);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Email delivery failed; ignore in demo/offline
            }
        }
    }
}

// ─── Handlers ────────────────────────────────────────────────────────────────

/// <summary>Lists notifications for the signed-in user (student, mentor, admin).</summary>
public sealed class GetNotificationsHandler(INotificationRepository notifications)
{
    public async Task<Result<IReadOnlyList<NotificationDto>>> HandleAsync(
        Guid recipientId, bool unreadOnly, int limit, CancellationToken cancellationToken)
    {
        if (limit is < 1 or > 100)
            return new Error("INVALID_LIMIT", "Limit must be between 1 and 100.", ErrorType.Validation);

        var items = await notifications.GetForRecipientAsync(recipientId, unreadOnly, limit, cancellationToken);
        return items.Select(ToDto).ToList();
    }

    private static NotificationDto ToDto(Notification n) =>
        new(n.Id, n.Type.ToString(), n.TextAr, n.TextEn, n.Link, n.ExtraText, n.CreatedUtc, n.IsRead);
}

/// <summary>Returns the unread notification count badge number for the signed-in user.</summary>
public sealed class GetNotificationCountHandler(INotificationRepository notifications)
{
    public async Task<int> HandleAsync(Guid recipientId, CancellationToken cancellationToken) =>
        await notifications.CountUnreadAsync(recipientId, cancellationToken);
}

/// <summary>Marks one notification as read.</summary>
public sealed class MarkNotificationReadHandler(INotificationRepository notifications, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<NotificationDto>> HandleAsync(Guid notificationId, Guid recipientId, CancellationToken cancellationToken)
    {
        var notification = await notifications.FindAsync(notificationId, recipientId, cancellationToken);
        if (notification is null)
            return new Error("NOTIFICATION_NOT_FOUND", "Notification not found.", ErrorType.NotFound);

        notification.MarkRead(clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new NotificationDto(notification.Id, notification.Type.ToString(), notification.TextAr, notification.TextEn, notification.Link, notification.ExtraText, notification.CreatedUtc, notification.IsRead);
    }
}

/// <summary>Marks all notifications as read for a recipient.</summary>
public sealed class MarkAllNotificationsReadHandler(INotificationRepository notifications, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task HandleAsync(Guid recipientId, CancellationToken cancellationToken)
    {
        var items = await notifications.GetForRecipientAsync(recipientId, unreadOnly: true, limit: 1000, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var n in items) n.MarkRead(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
