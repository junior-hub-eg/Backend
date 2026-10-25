using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Interns;

/*
 * Decisions of 22 Oct 2026: the team page has a group chat for the whole squad and its monitor, and a private chat with
 * the monitor or any teammate. Each chat shows its unread count and the last 50 messages, with older ones on request.
 * New messages reach open pages through the live channel ("ChatMessage").
 */

internal static class SquadChat
{
    public const int PageSize = 50;

    public sealed record Person(Guid Id, string Name, string? PhotoUrl, string Kind, string Role);

    /// <summary>Everyone the student can chat with privately: the monitor first, then the teammates (not the student).</summary>
    public static IReadOnlyList<Person> Partners(SquadInfo squad, Guid me)
    {
        var people = new List<Person>();
        if (squad.Monitor is { } monitor) people.Add(new Person(monitor.Id, monitor.FullName, monitor.PhotoUrl, "Monitor", monitor.Title));
        people.AddRange(squad.Members.Where(m => m.StudentId != me)
            .Select(m => new Person(m.StudentId, m.FullName, m.PhotoUrl, "Teammate", m.Role.ToString())));
        return people;
    }

    /// <summary>Names and photos of everyone in the squad, the student included, for the messages.</summary>
    public static IReadOnlyDictionary<Guid, Person> Everyone(SquadInfo squad) => Partners(squad, Guid.Empty).ToDictionary(p => p.Id);

    /// <summary>The squad of the signed-in student, once its project is revealed.</summary>
    public static async Task<Result<SquadInfo>> SquadAsync(IInternsRepository interns, Guid studentId, CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(studentId, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        if (!squad.IsProjectRevealed) return InternsErrors.ProjectNotReady;
        return squad;
    }

    /// <summary>Null (the group chat) or someone the student can chat with privately.</summary>
    public static bool CanChatWith(SquadInfo squad, Guid me, Guid? with) =>
        with is not { } id || Partners(squad, me).Any(p => p.Id == id);

    public static ChatMessageDto ToDto(ChatMessageInfo message, IReadOnlyDictionary<Guid, Person> people, Guid me)
    {
        var sender = people.GetValueOrDefault(message.SenderId);
        Guid? with = message.RecipientId is null ? null : message.SenderId == me ? message.RecipientId : message.SenderId;
        return new ChatMessageDto(message.Id, message.SenderId, sender?.Name ?? "Former member", sender?.PhotoUrl, with,
            message.Body, message.SentUtc, message.SenderId == me);
    }
}

/// <summary>The student's chats: the squad group, the monitor and each teammate, with unread counts and last messages.</summary>
public sealed class GetChatThreadsHandler(ICurrentStudent currentStudent, IInternsRepository interns)
{
    public async Task<Result<ChatThreadsResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        var found = await SquadChat.SquadAsync(interns, currentStudent.Id, cancellationToken);
        if (found.Value is not { } squad) return found.Error!;
        var me = currentStudent.Id;
        var people = SquadChat.Everyone(squad);

        async Task<ChatThreadDto> ThreadAsync(Guid? with, string kind, string name, string? photoUrl, string? role)
        {
            var summary = await interns.GetChatSummaryAsync(squad.Id, me, with, cancellationToken);
            return new ChatThreadDto(with, kind, name, photoUrl, role, summary.Unread,
                summary.Last is { } last ? SquadChat.ToDto(last, people, me) : null);
        }

        var threads = new List<ChatThreadDto> { await ThreadAsync(null, "Group", squad.Name, null, null) };
        foreach (var partner in SquadChat.Partners(squad, me))
            threads.Add(await ThreadAsync(partner.Id, partner.Kind, partner.Name, partner.PhotoUrl, partner.Role));
        return new ChatThreadsResponse(threads);
    }
}

/// <summary>One chat's last 50 messages, oldest first; with <c>before</c>, the 50 before that time.</summary>
public sealed class GetChatMessagesHandler(ICurrentStudent currentStudent, IInternsRepository interns)
{
    public async Task<Result<ChatMessagesResponse>> HandleAsync(Guid? with, DateTime? before, CancellationToken cancellationToken)
    {
        var found = await SquadChat.SquadAsync(interns, currentStudent.Id, cancellationToken);
        if (found.Value is not { } squad) return found.Error!;
        if (!SquadChat.CanChatWith(squad, currentStudent.Id, with)) return InternsErrors.ChatNotFound;

        var page = await interns.GetChatMessagesAsync(squad.Id, currentStudent.Id, with, before?.ToUniversalTime(), SquadChat.PageSize + 1, cancellationToken);
        var people = SquadChat.Everyone(squad);
        var messages = page.Take(SquadChat.PageSize).Reverse().Select(m => SquadChat.ToDto(m, people, currentStudent.Id)).ToList();
        return new ChatMessagesResponse(messages, page.Count > SquadChat.PageSize);
    }
}

/// <summary>Sends a message to the squad (no <c>with</c>) or privately; open pages hear it at once.</summary>
public sealed class SendChatMessageHandler(
    ICurrentStudent currentStudent, IInternsRepository interns, IUnitOfWork unitOfWork, ILiveUpdates live, TimeProvider clock,
    Platform.NotificationService? notifications = null, Platform.INotificationRepository? notificationRows = null)
{
    public async Task<Result<ChatMessageDto>> HandleAsync(SendChatMessageRequest request, CancellationToken cancellationToken)
    {
        var body = request.Body?.Trim() ?? "";
        if (body.Length is 0 or > SquadChatMessage.BodyMaxLength)
            return Error.Validation(new Dictionary<string, string[]> { ["body"] = [$"Write a message of 1 to {SquadChatMessage.BodyMaxLength} characters."] });

        var found = await SquadChat.SquadAsync(interns, currentStudent.Id, cancellationToken);
        if (found.Value is not { } squad) return found.Error!;
        if (!SquadChat.CanChatWith(squad, currentStudent.Id, request.With)) return InternsErrors.ChatNotFound;

        var message = new SquadChatMessage
        {
            SquadId = squad.Id,
            SenderId = currentStudent.Id,
            RecipientId = request.With,
            Body = body,
            SentUtc = clock.GetUtcNow().UtcDateTime,
        };
        interns.Add(message);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var dto = SquadChat.ToDto(new ChatMessageInfo(message.Id, message.SenderId, message.RecipientId, message.Body, message.SentUtc),
            SquadChat.Everyone(squad), currentStudent.Id);
        await live.ChatMessageAsync(squad.Id,
            new ChatMessageEvent(dto.Id, squad.Id, dto.SenderId, dto.SenderName, dto.SenderPhotoUrl, message.RecipientId, dto.Body, dto.SentUtc),
            cancellationToken);
        await TellMonitorAsync(squad, message, cancellationToken);
        return dto;
    }

    /// <summary>
    /// A group message tells the monitor (the "Chat message" email setting of the mentor area), at most once every 30 minutes
    /// per squad so a busy chat does not flood them.
    /// </summary>
    private async Task TellMonitorAsync(SquadInfo squad, SquadChatMessage message, CancellationToken cancellationToken)
    {
        if (message.RecipientId is not null || squad.Monitor is not { } monitor || notifications is null || notificationRows is null) return;
        var last = await notificationRows.GetLatestAsync(monitor.Id, Domain.Enums.NotificationType.SquadChatMessage, cancellationToken);
        if (last is not null && last.ExtraText == squad.Name && message.SentUtc - last.CreatedUtc < TimeSpan.FromMinutes(30)) return;
        await notifications.SendAsync(monitor.Id, Domain.Enums.NotificationType.SquadChatMessage, $"/mentor/squads/{squad.Id}?tab=chat", squad.Name,
            $"رسالة جديدة في شات فريق {squad.Name}.", $"New message in the {squad.Name} chat.", cancellationToken);
    }
}

/// <summary>Marks one chat read up to now, so its unread count is 0.</summary>
public sealed class MarkChatReadHandler(ICurrentStudent currentStudent, IInternsRepository interns, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(MarkChatReadRequest request, CancellationToken cancellationToken)
    {
        var found = await SquadChat.SquadAsync(interns, currentStudent.Id, cancellationToken);
        if (found.Value is not { } squad) return found.Error!;
        if (!SquadChat.CanChatWith(squad, currentStudent.Id, request.With)) return InternsErrors.ChatNotFound;

        var partner = request.With ?? Guid.Empty;
        var now = clock.GetUtcNow().UtcDateTime;
        if (await interns.GetChatReadAsync(squad.Id, currentStudent.Id, partner, cancellationToken) is { } read) read.LastReadUtc = now;
        else interns.Add(new SquadChatRead { SquadId = squad.Id, ReaderId = currentStudent.Id, PartnerId = partner, LastReadUtc = now });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <param name="With">The other person of a private chat; null for the squad's group chat.</param>
public sealed record SendChatMessageRequest(Guid? With, string? Body);

/// <param name="With">The other person of a private chat; null for the squad's group chat.</param>
public sealed record MarkChatReadRequest(Guid? With);

/// <param name="With">The other person of a private chat (from the student's side); null for the group chat.</param>
public sealed record ChatMessageDto(
    Guid Id, Guid SenderId, string SenderName, string? SenderPhotoUrl, Guid? With, string Body, DateTime SentUtc, bool IsMine);

/// <param name="With">Null for the group chat, else the monitor's or teammate's id.</param>
/// <param name="Kind">Group, Monitor or Teammate.</param>
/// <param name="Role">The teammate's role, or the monitor's title.</param>
public sealed record ChatThreadDto(Guid? With, string Kind, string Name, string? PhotoUrl, string? Role, int Unread, ChatMessageDto? LastMessage);

public sealed record ChatThreadsResponse(IReadOnlyList<ChatThreadDto> Threads);

/// <param name="Messages">Oldest first.</param>
/// <param name="HasMore">Older messages exist: ask again with before = the first message's time.</param>
public sealed record ChatMessagesResponse(IReadOnlyList<ChatMessageDto> Messages, bool HasMore);
