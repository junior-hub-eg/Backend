using JuniorHub.Domain.Chat;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// Copies the chats the one chat replaced (27 Oct 2026) into it: mentor/teacher-student messages and a squad's private
/// messages become direct conversations, a squad's group chat its squad conversation, a class channel its class conversation.
/// A message keeps its id, so a message already copied is skipped and the copy can run at every start-up.
/// </summary>
public static class ChatHistoryImport
{
    /// <returns>How many messages were copied.</returns>
    public static async Task<int> EnsureAsync(JuniorHubDbContext db, CancellationToken cancellationToken = default)
    {
        var direct = await db.DirectMessages.AsNoTracking().Where(m => !db.ChatMessages.Any(c => c.Id == m.Id)).ToListAsync(cancellationToken);
        var squad = await db.SquadChatMessages.AsNoTracking().Where(m => !db.ChatMessages.Any(c => c.Id == m.Id)).ToListAsync(cancellationToken);
        var channel = await db.ClassChannelMessages.AsNoTracking().Where(m => !db.ChatMessages.Any(c => c.Id == m.Id)).ToListAsync(cancellationToken);
        if (direct.Count + squad.Count + channel.Count == 0) return 0;

        var conversations = new Dictionary<string, Conversation>();
        var members = new Dictionary<(Guid, Guid), ConversationMember>();

        async Task<Conversation> ConversationAsync(string key, Func<Task<Conversation?>> find, Func<Conversation> create)
        {
            if (conversations.TryGetValue(key, out var known)) return known;
            var conversation = await find();
            if (conversation is null)
            {
                conversation = create();
                db.Conversations.Add(conversation);
            }

            return conversations[key] = conversation;
        }

        async Task MemberAsync(Conversation conversation, Guid userId, DateTime seenUtc, DateTime? readUtc)
        {
            if (!members.TryGetValue((conversation.Id, userId), out var member))
            {
                member = await db.ConversationMembers.SingleOrDefaultAsync(m => m.ConversationId == conversation.Id && m.UserId == userId, cancellationToken);
                if (member is null)
                {
                    member = new ConversationMember { ConversationId = conversation.Id, UserId = userId, JoinedUtc = seenUtc };
                    db.ConversationMembers.Add(member);
                }

                members[(conversation.Id, userId)] = member;
            }

            if (seenUtc < member.JoinedUtc) member.JoinedUtc = seenUtc;
            if (readUtc is { } read && (member.LastReadUtc is null || read > member.LastReadUtc)) member.LastReadUtc = read;
        }

        Task<Conversation> DirectAsync(Guid a, Guid b, DateTime at)
        {
            var key = Conversation.DirectKeyOf(a, b);
            return ConversationAsync("d:" + key, () => db.Conversations.SingleOrDefaultAsync(c => c.DirectKey == key, cancellationToken),
                () => new Conversation { Kind = ConversationKind.Direct, DirectKey = key, CreatedById = a, CreatedUtc = at, LastMessageUtc = at });
        }

        void AddMessage(Conversation conversation, Guid id, Guid senderId, string text, DateTime at)
        {
            db.ChatMessages.Add(new ChatMessage { Id = id, ConversationId = conversation.Id, SenderId = senderId, Kind = ChatMessageKind.Text, Text = text, CreatedUtc = at });
            if (at > conversation.LastMessageUtc) conversation.LastMessageUtc = at;
            if (at < conversation.CreatedUtc) conversation.CreatedUtc = at;
        }

        foreach (var m in direct.OrderBy(m => m.CreatedUtc))
        {
            var conversation = await DirectAsync(m.SenderId, m.RecipientId, m.CreatedUtc);
            AddMessage(conversation, m.Id, m.SenderId, m.Text, m.CreatedUtc);
            // Someone read everything up to their own message, and up to a message they opened.
            await MemberAsync(conversation, m.SenderId, m.CreatedUtc, m.CreatedUtc);
            await MemberAsync(conversation, m.RecipientId, m.CreatedUtc, m.ReadUtc is null ? null : m.CreatedUtc);
        }

        var squadIds = squad.Select(m => m.SquadId).Distinct().ToList();
        var squadNames = await db.Squads.AsNoTracking().Where(s => squadIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);
        var reads = await db.SquadChatReads.AsNoTracking().Where(r => squadIds.Contains(r.SquadId)).ToListAsync(cancellationToken);
        foreach (var m in squad.OrderBy(m => m.SentUtc))
        {
            Conversation conversation;
            if (m.RecipientId is { } recipient)
            {
                conversation = await DirectAsync(m.SenderId, recipient, m.SentUtc);
                await MemberAsync(conversation, recipient, m.SentUtc,
                    reads.Any(r => r.SquadId == m.SquadId && r.ReaderId == recipient && r.PartnerId == m.SenderId && r.LastReadUtc >= m.SentUtc) ? m.SentUtc : null);
            }
            else
            {
                conversation = await ConversationAsync("s:" + m.SquadId,
                    () => db.Conversations.SingleOrDefaultAsync(c => c.SquadId == m.SquadId, cancellationToken),
                    () => new Conversation
                    {
                        Kind = ConversationKind.Squad, SquadId = m.SquadId, Title = squadNames.GetValueOrDefault(m.SquadId, "Squad"),
                        CreatedUtc = m.SentUtc, LastMessageUtc = m.SentUtc,
                    });
            }

            AddMessage(conversation, m.Id, m.SenderId, m.Body, m.SentUtc);
            await MemberAsync(conversation, m.SenderId, m.SentUtc, m.SentUtc);
        }

        // Who read the group chats, and up to when.
        foreach (var r in reads.Where(r => r.PartnerId == Guid.Empty))
            if (conversations.TryGetValue("s:" + r.SquadId, out var conversation))
                await MemberAsync(conversation, r.ReaderId, r.LastReadUtc, r.LastReadUtc);

        var classIds = channel.Select(m => m.ClassId).Distinct().ToList();
        var classNames = await db.SchoolClasses.AsNoTracking().Where(c => classIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
        foreach (var m in channel.OrderBy(m => m.CreatedUtc))
        {
            var conversation = await ConversationAsync("c:" + m.ClassId,
                () => db.Conversations.SingleOrDefaultAsync(c => c.ClassId == m.ClassId, cancellationToken),
                () => new Conversation
                {
                    Kind = ConversationKind.Class, ClassId = m.ClassId, Title = classNames.GetValueOrDefault(m.ClassId, "Class"),
                    CreatedUtc = m.CreatedUtc, LastMessageUtc = m.CreatedUtc,
                });
            AddMessage(conversation, m.Id, m.SenderId, m.Text, m.CreatedUtc);
            await MemberAsync(conversation, m.SenderId, m.CreatedUtc, m.CreatedUtc);
        }

        await db.SaveChangesAsync(cancellationToken);
        return direct.Count + squad.Count + channel.Count;
    }
}
