using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Interns;
using JuniorHub.Application.Platform;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Chat;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Chat;

/// <summary>Turns messages and conversations into what the pages show, with the people, files and replies.</summary>
public sealed class ChatMapper(IChatRepository chat, IChatLinkSigner signer, TimeProvider clock)
{
    public static ChatContactDto Person(ChatPerson p) => new(p.Id, p.Name, ChatNames.Role(p.Role), p.PhotoUrl);

    private static ChatContactDto Unknown(Guid id) => new(id, "Former member", "student", null);

    public async Task<IReadOnlyList<ConversationMessageDto>> MessagesAsync(IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken)
    {
        if (messages.Count == 0) return [];
        var replyIds = messages.Where(m => m.ReplyToId is not null).Select(m => m.ReplyToId!.Value).Distinct().ToList();
        var replies = replyIds.Count == 0 ? [] : (await chat.GetMessagesAsync(replyIds, cancellationToken)).ToDictionary(m => m.Id);
        var people = await chat.GetPeopleAsync(messages.Select(m => m.SenderId).Concat(replies.Values.Select(r => r.SenderId)).Distinct().ToList(), cancellationToken);
        var files = (await chat.GetAttachmentsAsync(messages.Select(m => m.Id).ToList(), cancellationToken)).ToLookup(a => a.MessageId);
        var expires = clock.GetUtcNow().UtcDateTime + ChatFileRules.LinkLifetime;

        return messages.Select(m =>
        {
            var deleted = m.DeletedUtc is not null;
            ChatReplyDto? reply = null;
            if (m.ReplyToId is { } replyId && replies.TryGetValue(replyId, out var r))
                reply = new ChatReplyDto(r.Id, people.TryGetValue(r.SenderId, out var rp) ? rp.Name : "Former member", ChatNames.Kind(r.Kind),
                    r.DeletedUtc is null ? r.Text : null);
            return new ConversationMessageDto(
                m.Id, m.ConversationId,
                people.TryGetValue(m.SenderId, out var sender) ? Person(sender) : Unknown(m.SenderId),
                ChatNames.Kind(m.Kind),
                deleted ? null : m.Text,
                deleted ? null : m.StickerCode,
                deleted ? [] : files[m.Id].Select(a => Attachment(a, expires)).ToList(),
                reply,
                m.CreatedUtc,
                deleted);
        }).ToList();
    }

    public ChatAttachmentDto Attachment(ChatAttachment a, DateTime expiresUtc)
    {
        var expires = new DateTimeOffset(expiresUtc, TimeSpan.Zero).ToUnixTimeSeconds();
        var url = $"/api/v1/chat/attachments/{a.Id}?exp={expires}&sig={signer.Sign(a.Id, expiresUtc)}";
        return new ChatAttachmentDto(a.Id, a.FileName, a.ContentType, a.SizeBytes, a.IsImage, url);
    }

    /// <summary>
    /// Conversations as the admins watch them: a direct one is titled with both names, a support one with its user, and the
    /// members are listed (up to 10 unless <paramref name="allMembers"/>), except for a broadcast.
    /// </summary>
    public async Task<IReadOnlyList<AdminConversationDto>> AdminConversationsAsync(
        IReadOnlyList<Conversation> conversations, bool withMembers, CancellationToken cancellationToken, bool allMembers = false)
    {
        if (conversations.Count == 0) return [];
        var ids = conversations.Select(c => c.Id).ToList();
        var members = withMembers
            ? (await chat.GetActiveMembersAsync(conversations.Where(c => c.Kind != ConversationKind.Broadcast).Select(c => c.Id).ToList(), cancellationToken))
                .ToLookup(m => m.ConversationId, m => m.UserId)
            : Enumerable.Empty<ConversationMember>().ToLookup(m => m.ConversationId, m => m.UserId);
        var counts = withMembers ? await chat.CountMembersAsync(ids, cancellationToken) : new Dictionary<Guid, int>();
        var flags = withMembers ? await chat.CountOpenReportsAsync(ids, cancellationToken) : new Dictionary<Guid, int>();
        var last = withMembers
            ? (await MessagesAsync(await chat.GetLastMessagesAsync(ids, cancellationToken), cancellationToken)).ToDictionary(m => m.ConversationId)
            : new Dictionary<Guid, ConversationMessageDto>();

        var named = new List<Guid>();
        foreach (var c in conversations)
        {
            if (c.Kind == ConversationKind.Direct && c.DirectKey is { } key) named.AddRange(key.Split(':').Select(Guid.Parse));
            if (c.SupportUserId is { } user) named.Add(user);
        }

        var people = await chat.GetPeopleAsync(named.Concat(members.SelectMany(g => g)).Distinct().ToList(), cancellationToken);
        string Name(Guid id) => people.TryGetValue(id, out var p) ? p.Name : "Former member";

        return conversations.Select(c =>
        {
            var title = c.Kind switch
            {
                ConversationKind.Direct when c.DirectKey is { } key => string.Join(" ↔ ", key.Split(':').Select(Guid.Parse).Select(Name)),
                ConversationKind.Support when c.SupportUserId is { } user => $"Support: {Name(user)}",
                _ => c.Title ?? "Conversation",
            };
            var list = members[c.Id].Where(people.ContainsKey).Select(id => people[id]).OrderBy(p => p.Name);
            return new AdminConversationDto(
                c.Id, ChatNames.Kind(c.Kind), title,
                (allMembers ? list : list.Take(10)).Select(Person).ToList(),
                counts.GetValueOrDefault(c.Id),
                flags.GetValueOrDefault(c.Id),
                last.GetValueOrDefault(c.Id),
                last.TryGetValue(c.Id, out var lm) ? lm.CreatedUtc : c.LastMessageUtc,
                c.Audience is { } a ? ChatNames.Audience(a) : null,
                c.SquadId,
                c.ClassId);
        }).ToList();
    }

    /// <summary>The conversations as the person sees them, newest activity first.</summary>
    public async Task<IReadOnlyList<ConversationDto>> ConversationsAsync(
        IReadOnlyList<Conversation> conversations, Guid me, UserRole role, CancellationToken cancellationToken)
    {
        if (conversations.Count == 0) return [];
        var ids = conversations.Select(c => c.Id).ToList();
        var unread = (await chat.CountUnreadAsync(me, cancellationToken)).ToDictionary(u => u.ConversationId, u => u.Count);
        var counts = await chat.CountMembersAsync(ids, cancellationToken);
        var last = (await MessagesAsync(await chat.GetLastMessagesAsync(ids, cancellationToken), cancellationToken)).ToDictionary(m => m.ConversationId);

        // The other person of each direct conversation; the user of each support one.
        var otherIds = new Dictionary<Guid, Guid>();
        foreach (var c in conversations)
        {
            if (c.Kind == ConversationKind.Direct && c.DirectKey is { } key)
            {
                var pair = key.Split(':').Select(Guid.Parse).ToList();
                otherIds[c.Id] = pair.FirstOrDefault(id => id != me, me);
            }
            else if (c.Kind == ConversationKind.Support && c.SupportUserId is { } user && user != me) otherIds[c.Id] = user;
        }

        var people = await chat.GetPeopleAsync(otherIds.Values.Distinct().ToList(), cancellationToken);

        return conversations.Select(c =>
        {
            ChatContactDto? other = otherIds.TryGetValue(c.Id, out var otherId)
                ? people.TryGetValue(otherId, out var p) ? Person(p) : Unknown(otherId)
                : null;
            var title = other?.Name ?? c.Title ?? "Conversation";
            return new ConversationDto(
                c.Id, ChatNames.Kind(c.Kind), title, other,
                c.Audience is { } a ? ChatNames.Audience(a) : null,
                counts.GetValueOrDefault(c.Id),
                unread.GetValueOrDefault(c.Id),
                last.GetValueOrDefault(c.Id),
                last.TryGetValue(c.Id, out var lm) ? lm.CreatedUtc : c.LastMessageUtc,
                c.Kind != ConversationKind.Broadcast || role == UserRole.Admin,
                c.SquadId,
                c.ClassId);
        }).OrderByDescending(c => c.LastMessageUtc).ToList();
    }
}

/// <summary>GET chat/conversations: every conversation of the person, with unread counts and the last message.</summary>
public sealed class GetConversationsHandler(ICurrentUser current, ChatMembership membership, IChatRepository chat, ChatMapper mapper)
{
    public async Task<Result<IReadOnlyList<ConversationDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        await membership.SyncAsync(current.Id, current.Role, cancellationToken);
        var ids = (await chat.GetMembershipsAsync(current.Id, cancellationToken)).Where(m => m.IsActive).Select(m => m.ConversationId).ToList();
        var conversations = await chat.GetConversationsAsync(ids, cancellationToken);

        // A direct or group conversation shows once it has a message; squads, classes and support always.
        var withMessages = (await chat.GetLastMessagesAsync(ids, cancellationToken)).Select(m => m.ConversationId).ToHashSet();
        var shown = conversations.Where(c => c.Kind is not (ConversationKind.Direct or ConversationKind.Broadcast) || withMessages.Contains(c.Id)).ToList();
        return (await mapper.ConversationsAsync(shown, current.Id, current.Role, cancellationToken)).ToList();
    }
}

/// <summary>GET chat/conversations/{id}: one conversation and its members.</summary>
public sealed class GetConversationHandler(ICurrentUser current, ChatMembership membership, IChatRepository chat, ChatMapper mapper)
{
    public async Task<Result<ConversationDetailDto>> HandleAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        if (await membership.AccessAsync(conversationId, current.Id, current.Role, cancellationToken) is not { } access) return ChatErrors.NotFound;
        var dto = (await mapper.ConversationsAsync([access.Conversation], current.Id, current.Role, cancellationToken)).Single();

        // A broadcast's thousands of readers are not listed.
        IReadOnlyList<ChatContactDto> members = [];
        if (access.Conversation.Kind != ConversationKind.Broadcast)
        {
            var ids = (await chat.GetMembersAsync(conversationId, cancellationToken)).Where(m => m.IsActive).Select(m => m.UserId).ToList();
            members = (await chat.GetPeopleAsync(ids, cancellationToken)).Values.OrderBy(p => p.Name).Select(ChatMapper.Person).ToList();
        }

        return new ConversationDetailDto(dto, members);
    }
}

/// <summary>GET chat/people: anyone on the platform to start a conversation with (27 Oct 2026: anyone can message anyone).</summary>
public sealed class SearchChatPeopleHandler(ICurrentUser current, IChatRepository chat)
{
    public async Task<Result<IReadOnlyList<ChatContactDto>>> HandleAsync(string? query, string? role, CancellationToken cancellationToken)
    {
        UserRole? filter = Enum.TryParse<UserRole>(role, ignoreCase: true, out var r) ? r : null;
        var people = await chat.SearchPeopleAsync(current.Id, query, filter, 30, cancellationToken);
        return people.Select(ChatMapper.Person).ToList();
    }
}

/// <summary>POST chat/conversations/direct: the conversation with one person, started when missing.</summary>
public sealed class StartDirectHandler(ICurrentUser current, ChatMembership membership, IChatRepository chat, ChatMapper mapper)
{
    public async Task<Result<ConversationDto>> HandleAsync(StartDirectRequest request, CancellationToken cancellationToken)
    {
        if (request.UserId == current.Id) return ChatErrors.Self;
        if ((await chat.GetPeopleAsync([request.UserId], cancellationToken)).Count == 0) return ChatErrors.PersonNotFound;
        var conversation = await membership.DirectAsync(current.Id, request.UserId, cancellationToken);
        if (await membership.AccessAsync(conversation.Id, current.Id, current.Role, cancellationToken) is null) return ChatErrors.NotFound;
        return (await mapper.ConversationsAsync([conversation], current.Id, current.Role, cancellationToken)).Single();
    }
}

/// <summary>POST chat/conversations/group: a group of people the person picks.</summary>
public sealed class CreateGroupHandler(ICurrentUser current, IChatRepository chat, IUnitOfWork unitOfWork, TimeProvider clock, ChatMapper mapper)
{
    public async Task<Result<ConversationDto>> HandleAsync(CreateGroupRequest request, CancellationToken cancellationToken)
    {
        var title = request.Title?.Trim();
        if (string.IsNullOrEmpty(title))
            return Error.Validation(new Dictionary<string, string[]> { ["title"] = ["Give the group a name."] });
        if (title.Length > Conversation.TitleMaxLength)
            return Error.Validation(new Dictionary<string, string[]> { ["title"] = [$"Up to {Conversation.TitleMaxLength} characters."] });

        var ids = (request.MemberIds ?? []).Where(id => id != current.Id).Distinct().Take(100).ToList();
        var people = await chat.GetPeopleAsync(ids, cancellationToken);
        if (people.Count < 2) return ChatErrors.GroupTooSmall;

        var now = clock.GetUtcNow().UtcDateTime;
        var conversation = new Conversation { Kind = ConversationKind.Group, Title = title, CreatedById = current.Id, CreatedUtc = now, LastMessageUtc = now };
        chat.Add(conversation);
        chat.Add(new ConversationMember { ConversationId = conversation.Id, UserId = current.Id, JoinedUtc = now, LastReadUtc = now });
        foreach (var id in people.Keys) chat.Add(new ConversationMember { ConversationId = conversation.Id, UserId = id, JoinedUtc = now });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await mapper.ConversationsAsync([conversation], current.Id, current.Role, cancellationToken)).Single();
    }
}

/// <summary>POST chat/conversations/support: the person's conversation with the admins (technical support).</summary>
public sealed class GetSupportHandler(ICurrentUser current, ChatMembership membership, ChatMapper mapper)
{
    public async Task<Result<ConversationDto>> HandleAsync(CancellationToken cancellationToken)
    {
        if (current.Role == UserRole.Admin) return ChatErrors.Self;
        var conversation = await membership.SupportAsync(current.Id, cancellationToken);
        return (await mapper.ConversationsAsync([conversation], current.Id, current.Role, cancellationToken)).Single();
    }
}

/// <summary>GET chat/conversations/{id}/messages: a page of messages, oldest first.</summary>
public sealed class GetChatMessagesHandler(ICurrentUser current, ChatMembership membership, IChatRepository chat, ChatMapper mapper)
{
    public const int PageSize = 40;

    public async Task<Result<ChatPageDto>> HandleAsync(Guid conversationId, DateTime? beforeUtc, int? take, CancellationToken cancellationToken)
    {
        if (await membership.AccessAsync(conversationId, current.Id, current.Role, cancellationToken) is null) return ChatErrors.NotFound;
        return await PageAsync(chat, mapper, conversationId, beforeUtc, take, cancellationToken);
    }

    internal static async Task<ChatPageDto> PageAsync(
        IChatRepository chat, ChatMapper mapper, Guid conversationId, DateTime? beforeUtc, int? take, CancellationToken cancellationToken)
    {
        var size = Math.Clamp(take ?? PageSize, 1, 100);
        var newestFirst = await chat.GetMessagesAsync(conversationId, beforeUtc, size + 1, cancellationToken);
        var page = newestFirst.Take(size).Reverse().ToList();
        return new ChatPageDto(await mapper.MessagesAsync(page, cancellationToken), newestFirst.Count > size);
    }
}

/// <summary>
/// POST chat/conversations/{id}/messages: text, a sticker, or files with an optional caption. It goes live to everyone in
/// the conversation, and to their bell at most once every 30 minutes per conversation.
/// </summary>
public sealed class SendChatMessageHandler(
    ICurrentUser current,
    ChatMembership membership,
    IChatRepository chat,
    IChatFileStore files,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ChatMapper mapper,
    NotificationService notifications,
    INotificationRepository notificationRows,
    ChatSafety safety,
    ILiveUpdates? live = null)
{
    public async Task<Result<ConversationMessageDto>> HandleAsync(
        Guid conversationId, SendConversationMessageRequest request, IReadOnlyList<ChatUpload>? uploads, CancellationToken cancellationToken)
    {
        if (await membership.AccessAsync(conversationId, current.Id, current.Role, cancellationToken) is not { } access) return ChatErrors.NotFound;
        if (!access.CanWrite) return ChatErrors.ReadOnly;

        var text = string.IsNullOrWhiteSpace(request.Text) ? null : request.Text.Trim();
        var sticker = string.IsNullOrWhiteSpace(request.StickerCode) ? null : request.StickerCode.Trim().ToLowerInvariant();
        uploads ??= [];
        if (text is null && sticker is null && uploads.Count == 0) return ChatErrors.Empty;
        if (text is { Length: > ChatMessage.TextMaxLength }) return ChatErrors.TooLong;
        if (sticker is not null && !ChangeAvatarHandler.Avatars.Contains(sticker)) return ChatErrors.UnknownSticker;
        if (uploads.Count > ChatFileRules.MaxFiles) return ChatErrors.TooManyFiles;

        Guid? replyTo = null;
        if (request.ReplyToId is { } replyId && await chat.FindMessageAsync(replyId, cancellationToken) is { } original && original.ConversationId == conversationId)
            replyTo = original.Id;

        // Every file is checked before any is saved.
        var checkedFiles = new List<(ChatUpload Upload, string Name, string ContentType, bool IsImage)>();
        foreach (var upload in uploads)
        {
            var name = ChatFileRules.CleanName(upload.FileName);
            var head = new byte[16];
            int read;
            await using (var stream = upload.Open()) read = await stream.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false, cancellationToken);
            if (ChatFileRules.Classify(name, head.AsSpan(0, read)) is not { } kind) return ChatErrors.FileType(name);
            if (upload.Length > ChatFileRules.MaxBytes(kind.IsImage)) return ChatErrors.FileTooLarge(name, ChatFileRules.MaxBytes(kind.IsImage));
            if (upload.Length == 0) return ChatErrors.FileType(name);
            checkedFiles.Add((upload, name, kind.ContentType, kind.IsImage));
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var message = new ChatMessage
        {
            ConversationId = conversationId,
            SenderId = current.Id,
            Kind = checkedFiles.Count > 0
                ? checkedFiles.All(f => f.IsImage) ? ChatMessageKind.Image : ChatMessageKind.File
                : sticker is not null ? ChatMessageKind.Sticker : ChatMessageKind.Text,
            Text = text,
            StickerCode = checkedFiles.Count == 0 ? sticker : null,
            ReplyToId = replyTo,
            CreatedUtc = now,
        };
        chat.Add(message);
        foreach (var f in checkedFiles)
        {
            await using var stream = f.Upload.Open();
            var path = await files.SaveAsync(stream, Path.GetExtension(f.Name).ToLowerInvariant(), cancellationToken);
            chat.Add(new ChatAttachment
            {
                MessageId = message.Id, FileName = f.Name, ContentType = f.ContentType, SizeBytes = f.Upload.Length, StoragePath = path, IsImage = f.IsImage,
            });
        }

        // Phone numbers, e-mail addresses and outside links go to the admins' moderation page; the admins' own messages pass.
        var found = current.Role == UserRole.Admin ? [] : safety.Scan(text);
        if (found.Count > 0)
            chat.Add(new ChatReport
            {
                MessageId = message.Id, ConversationId = conversationId, ReporterId = ChatSafety.AutoReporterId, Reason = ChatSafety.Describe(found),
                CreatedUtc = now,
            });

        access.Conversation.LastMessageUtc = now;
        access.Member.LastReadUtc = now;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var dto = (await mapper.MessagesAsync([message], cancellationToken)).Single();
        await DeliverAsync(access.Conversation, dto, now, cancellationToken);
        if (found.Count > 0)
        {
            var admins = await chat.GetActiveUserIdsAsync(UserRole.Admin, cancellationToken);
            await notifications.SendToManyAsync(admins, NotificationType.SystemMessage, "/admin/moderation", $"{dto.Sender.Name}: {ChatSafety.Describe(found)}",
                "رسالة فيها رقم تليفون أو لينك خارجي محتاجة مراجعة.", "A chat message with contact details or an outside link needs a look.", cancellationToken);
        }

        return dto;
    }

    private async Task DeliverAsync(Conversation conversation, ConversationMessageDto message, DateTime now, CancellationToken cancellationToken)
    {
        var audience = await membership.AudienceAsync(conversation, message.CreatedUtc, cancellationToken);
        if (live is not null)
            await live.ConversationMessageAsync(audience, new ConversationMessageEvent(message, ChatNames.Kind(conversation.Kind)), cancellationToken);

        var recipients = audience.Where(id => id != current.Id).ToList();
        if (recipients.Count == 0) return;
        var name = message.Sender.Name;
        var preview = Preview(message);

        if (conversation.Kind == ConversationKind.Broadcast)
        {
            foreach (var group in (await chat.GetPeopleAsync(recipients, cancellationToken)).Values.GroupBy(p => p.Role))
                await notifications.SendToManyAsync(group.Select(p => p.Id), NotificationType.AnnouncementPublished, ChatNames.Link(group.Key, conversation.Id),
                    preview, $"إعلان جديد من {name}.", $"New announcement from {name}.", cancellationToken);
            return;
        }

        var type = conversation.Kind switch
        {
            ConversationKind.Squad => NotificationType.SquadChatMessage,
            ConversationKind.Class => NotificationType.TeacherMessage,
            _ => NotificationType.DirectMessage,
        };
        var where = conversation.Kind is ConversationKind.Direct ? null : conversation.Title;
        var people = await chat.GetPeopleAsync(recipients, cancellationToken);
        foreach (var person in people.Values)
        {
            var link = ChatNames.Link(person.Role, conversation.Id);
            var last = await notificationRows.GetLatestAsync(person.Id, type, cancellationToken);
            if (last is not null && last.Link == link && now - last.CreatedUtc < TimeSpan.FromMinutes(30)) continue;
            await notifications.SendAsync(person.Id, type, link, preview,
                where is null ? $"رسالة جديدة من {name}." : $"رسالة جديدة من {name} في {where}.",
                where is null ? $"New message from {name}." : $"New message from {name} in {where}.",
                cancellationToken);
        }
    }

    private static string Preview(ConversationMessageDto message) => message.Kind switch
    {
        "sticker" => "🙂",
        "image" => message.Text ?? "📷",
        "file" => message.Text ?? "📎 " + string.Join(", ", message.Attachments.Select(a => a.FileName)),
        _ => message.Text is { Length: > 120 } t ? t[..120] + "…" : message.Text ?? "",
    };
}

/// <summary>POST chat/conversations/{id}/read: the person read the conversation up to now.</summary>
public sealed class MarkConversationReadHandler(ICurrentUser current, ChatMembership membership, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        if (await membership.AccessAsync(conversationId, current.Id, current.Role, cancellationToken) is not { } access) return ChatErrors.NotFound;
        access.Member.LastReadUtc = clock.GetUtcNow().UtcDateTime;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>GET chat/unread: the numbers on the top bar's chat button.</summary>
public sealed class GetChatUnreadHandler(ICurrentUser current, ChatMembership membership, IChatRepository chat)
{
    public async Task<Result<ChatUnreadDto>> HandleAsync(CancellationToken cancellationToken)
    {
        await membership.SyncAsync(current.Id, current.Role, cancellationToken);
        var rows = await chat.CountUnreadAsync(current.Id, cancellationToken);
        return new ChatUnreadDto(rows.Count(r => r.Count > 0), rows.Sum(r => r.Count));
    }
}

/// <summary>DELETE chat/messages/{id} (and admin/chat/messages/{id}): the sender or an admin takes back a message; it shows as deleted.</summary>
public sealed class DeleteChatMessageHandler(
    ICurrentUser current, IChatRepository chat, ChatMembership membership, IUnitOfWork unitOfWork, TimeProvider clock, ChatMapper mapper,
    ILiveUpdates? live = null)
{
    public async Task<Result<bool>> HandleAsync(Guid messageId, CancellationToken cancellationToken)
    {
        if (await chat.FindMessageAsync(messageId, cancellationToken) is not { } message) return ChatErrors.MessageNotFound;
        if (message.SenderId != current.Id && current.Role != UserRole.Admin) return ChatErrors.NotYours;
        if (await chat.FindConversationAsync(message.ConversationId, cancellationToken) is not { } conversation) return ChatErrors.NotFound;
        var now = clock.GetUtcNow().UtcDateTime;
        message.DeletedUtc ??= now;
        // An admin deleting a reported message has dealt with its reports.
        if (current.Role == UserRole.Admin)
            foreach (var report in await chat.GetOpenReportsAsync(messageId, cancellationToken))
            {
                report.ResolvedUtc = now;
                report.ResolvedById = current.Id;
            }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (live is not null)
        {
            var dto = (await mapper.MessagesAsync([message], cancellationToken)).Single();
            await live.ConversationMessageAsync(await membership.AudienceAsync(conversation, message.CreatedUtc, cancellationToken),
                new ConversationMessageEvent(dto, ChatNames.Kind(conversation.Kind)), cancellationToken);
        }

        return true;
    }
}

/// <summary>POST chat/messages/{id}/report: tells the admins about a message (their moderation page).</summary>
public sealed class ReportChatMessageHandler(
    ICurrentUser current, IChatRepository chat, ChatMembership membership, IUnitOfWork unitOfWork, TimeProvider clock, NotificationService notifications)
{
    public async Task<Result<bool>> HandleAsync(Guid messageId, ReportChatMessageRequest request, CancellationToken cancellationToken)
    {
        if (await chat.FindMessageAsync(messageId, cancellationToken) is not { } message) return ChatErrors.MessageNotFound;
        if (await membership.AccessAsync(message.ConversationId, current.Id, current.Role, cancellationToken) is null) return ChatErrors.MessageNotFound;
        if (await chat.HasReportedAsync(messageId, current.Id, cancellationToken)) return true;

        var reason = request.Reason?.Trim();
        if (reason is { Length: > ChatReport.ReasonMaxLength }) reason = reason[..ChatReport.ReasonMaxLength];
        chat.Add(new ChatReport
        {
            MessageId = messageId, ConversationId = message.ConversationId, ReporterId = current.Id, Reason = reason,
            CreatedUtc = clock.GetUtcNow().UtcDateTime,
        });
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var admins = await chat.GetActiveUserIdsAsync(UserRole.Admin, cancellationToken);
        await notifications.SendToManyAsync(admins, NotificationType.SystemMessage, "/admin/moderation", reason,
            "تم الإبلاغ عن رسالة في الشات.", "A chat message was reported.", cancellationToken);
        return true;
    }
}

/// <summary>A file of a message, for its signed link.</summary>
public sealed record ChatFileDto(Stream Content, string FileName, string ContentType, bool IsImage);

/// <summary>GET chat/attachments/{id}: the file, when the link's signature is valid and not expired.</summary>
public sealed class OpenChatAttachmentHandler(IChatRepository chat, IChatFileStore files, IChatLinkSigner signer, TimeProvider clock)
{
    public async Task<Result<ChatFileDto>> HandleAsync(Guid attachmentId, long expires, string? signature, CancellationToken cancellationToken)
    {
        if (!signer.IsValid(attachmentId, expires, signature, clock.GetUtcNow().UtcDateTime)) return ChatErrors.MessageNotFound;
        if (await chat.FindAttachmentAsync(attachmentId, cancellationToken) is not { } attachment) return ChatErrors.MessageNotFound;
        if (await chat.FindMessageAsync(attachment.MessageId, cancellationToken) is not { DeletedUtc: null }) return ChatErrors.MessageNotFound;
        if (files.Open(attachment.StoragePath) is not { } stream) return ChatErrors.MessageNotFound;
        return new ChatFileDto(stream, attachment.FileName, attachment.ContentType, attachment.IsImage);
    }
}

// ---------- Admin ----------

/// <summary>POST admin/chat/broadcasts/{audience}: the broadcast conversation of everyone, the students, the mentors or the teachers.</summary>
public sealed class GetBroadcastHandler(ICurrentUser current, ChatMembership membership, ChatMapper mapper)
{
    public async Task<Result<ConversationDto>> HandleAsync(string audience, CancellationToken cancellationToken)
    {
        if (current.Role != UserRole.Admin) return ChatErrors.AdminsOnly;
        if (!ChatNames.TryAudience(audience, out var a))
            return Error.Validation(new Dictionary<string, string[]> { ["audience"] = ["Choose everyone, students, mentors or teachers."] });
        var conversation = await membership.BroadcastAsync(a, current.Id, cancellationToken);
        await membership.AccessAsync(conversation.Id, current.Id, current.Role, cancellationToken);
        return (await mapper.ConversationsAsync([conversation], current.Id, current.Role, cancellationToken)).Single();
    }
}

/// <summary>GET admin/chat/reports: the reported messages, open ones first.</summary>
public sealed class GetChatReportsHandler(IChatRepository chat, ChatMapper mapper)
{
    public async Task<Result<IReadOnlyList<ChatReportDto>>> HandleAsync(bool openOnly, CancellationToken cancellationToken)
    {
        var reports = await chat.GetReportsAsync(openOnly, cancellationToken);
        if (reports.Count == 0) return Array.Empty<ChatReportDto>();
        var messages = (await mapper.MessagesAsync(await chat.GetMessagesAsync(reports.Select(r => r.MessageId).Distinct().ToList(), cancellationToken), cancellationToken))
            .ToDictionary(m => m.Id);
        var conversations = (await chat.GetConversationsAsync(reports.Select(r => r.ConversationId).Distinct().ToList(), cancellationToken)).ToDictionary(c => c.Id);
        var people = await chat.GetPeopleAsync(reports.Select(r => r.ReporterId).Distinct().ToList(), cancellationToken);
        var titles = (await mapper.AdminConversationsAsync(conversations.Values.ToList(), withMembers: false, cancellationToken)).ToDictionary(c => c.Id, c => c.Title);
        var auto = new ChatContactDto(ChatSafety.AutoReporterId, ChatSafety.AutoReporterName, "system", null);

        return reports.Where(r => messages.ContainsKey(r.MessageId)).Select(r =>
        {
            var c = conversations.GetValueOrDefault(r.ConversationId);
            var automatic = r.ReporterId == ChatSafety.AutoReporterId;
            var reporter = automatic ? auto
                : people.TryGetValue(r.ReporterId, out var p) ? ChatMapper.Person(p) : new ChatContactDto(r.ReporterId, "Former member", "student", null);
            return new ChatReportDto(r.Id, messages[r.MessageId], c is null ? "direct" : ChatNames.Kind(c.Kind), titles.GetValueOrDefault(r.ConversationId, ""),
                reporter, r.Reason, r.CreatedUtc, r.ResolvedUtc, r.ConversationId, automatic);
        }).OrderBy(r => r.ResolvedUtc is not null).ThenByDescending(r => r.CreatedUtc).ToList();
    }
}

/// <summary>POST admin/chat/reports/{id}/resolve: the admin dealt with the report.</summary>
public sealed class ResolveChatReportHandler(ICurrentUser current, IChatRepository chat, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid reportId, CancellationToken cancellationToken)
    {
        if (await chat.FindReportAsync(reportId, cancellationToken) is not { } report) return ChatErrors.ReportNotFound;
        report.ResolvedUtc ??= clock.GetUtcNow().UtcDateTime;
        report.ResolvedById ??= current.Id;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>GET admin/chat/conversations/{id}/messages: the admin reads a reported conversation.</summary>
public sealed class GetAdminChatMessagesHandler(IChatRepository chat, ChatMapper mapper)
{
    public async Task<Result<ChatPageDto>> HandleAsync(Guid conversationId, DateTime? beforeUtc, int? take, CancellationToken cancellationToken)
    {
        if (await chat.FindConversationAsync(conversationId, cancellationToken) is null) return ChatErrors.NotFound;
        return await GetChatMessagesHandler.PageAsync(chat, mapper, conversationId, beforeUtc, take, cancellationToken);
    }
}

/// <summary>GET admin/chat/conversations: every conversation on the platform, for the admins to watch (students are 12 to 18).</summary>
public sealed class GetAdminConversationsHandler(IChatRepository chat, ChatMapper mapper)
{
    public const int PageSize = 30;

    public async Task<Result<AdminConversationPageDto>> HandleAsync(
        string? kind, string? query, bool flaggedOnly, int? page, int? take, CancellationToken cancellationToken)
    {
        ConversationKind? filter = null;
        if (!string.IsNullOrWhiteSpace(kind))
        {
            if (!Enum.TryParse<ConversationKind>(kind, ignoreCase: true, out var k) || !Enum.IsDefined(k))
                return Error.Validation(new Dictionary<string, string[]> { ["kind"] = ["Choose direct, group, squad, class, support or broadcast."] });
            filter = k;
        }

        var size = Math.Clamp(take ?? PageSize, 1, 100);
        var skip = (Math.Max(page ?? 1, 1) - 1) * size;
        var (items, total) = await chat.SearchConversationsAsync(filter, query, flaggedOnly, skip, size, cancellationToken);
        return new AdminConversationPageDto(await mapper.AdminConversationsAsync(items, withMembers: true, cancellationToken), total);
    }
}

/// <summary>GET admin/chat/conversations/{id}: one conversation with everyone in it.</summary>
public sealed class GetAdminConversationHandler(IChatRepository chat, ChatMapper mapper)
{
    public async Task<Result<AdminConversationDto>> HandleAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        if (await chat.FindConversationAsync(conversationId, cancellationToken) is not { } conversation) return ChatErrors.NotFound;
        return (await mapper.AdminConversationsAsync([conversation], withMembers: true, cancellationToken, allMembers: true)).Single();
    }
}

/// <summary>
/// POST admin/chat/scan: runs the safety check on the messages sent before it existed (and the copied-in old chats), and
/// flags those with a phone number, an e-mail address or an outside link. Each message is checked once.
/// </summary>
public sealed class ScanChatHandler(IChatRepository chat, ChatSafety safety, IUnitOfWork unitOfWork, TimeProvider clock)
{
    private const int Batch = 500;

    public async Task<Result<ChatScanDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var admins = (await chat.GetActiveUserIdsAsync(UserRole.Admin, cancellationToken)).ToHashSet();
        var now = clock.GetUtcNow().UtcDateTime;
        int checkedCount = 0, flagged = 0;
        for (var skip = 0; ; skip += Batch)
        {
            var messages = await chat.GetUncheckedTextMessagesAsync(skip, Batch, cancellationToken);
            foreach (var m in messages)
            {
                checkedCount++;
                if (admins.Contains(m.SenderId)) continue;
                var found = safety.Scan(m.Text);
                if (found.Count == 0) continue;
                chat.Add(new ChatReport
                {
                    MessageId = m.Id, ConversationId = m.ConversationId, ReporterId = ChatSafety.AutoReporterId, Reason = ChatSafety.Describe(found),
                    CreatedUtc = now,
                });
                flagged++;
            }

            if (messages.Count < Batch) break;
        }

        if (flagged > 0) await unitOfWork.SaveChangesAsync(cancellationToken);
        return new ChatScanDto(checkedCount, flagged);
    }
}
