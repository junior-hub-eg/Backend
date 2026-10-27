using JuniorHub.Application.Chat;
using JuniorHub.Domain.Chat;
using JuniorHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class ChatRepository(JuniorHubDbContext db) : IChatRepository
{
    public async Task<IReadOnlyDictionary<Guid, ChatPerson>> GetPeopleAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0) return new Dictionary<Guid, ChatPerson>();
        var rows = await (
                from u in db.Users.AsNoTracking()
                where u.Status == UserStatus.Active && userIds.Contains(u.Id)
                join s in db.Students on u.Id equals s.Id into students
                from s in students.DefaultIfEmpty()
                join m in db.Mentors on u.Id equals m.Id into mentors
                from m in mentors.DefaultIfEmpty()
                select new { u.Id, u.FullName, u.Role, StudentPhoto = s != null ? s.PhotoUrl : null, MentorPhoto = m != null ? m.PhotoUrl : null })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.Id, r => new ChatPerson(r.Id, r.FullName, r.Role, r.StudentPhoto ?? r.MentorPhoto));
    }

    public async Task<IReadOnlyList<ChatPerson>> SearchPeopleAsync(
        Guid exceptId, string? query, UserRole? role, int take, CancellationToken cancellationToken)
    {
        var users = db.Users.AsNoTracking().Where(u => u.Status == UserStatus.Active && u.Id != exceptId);
        if (role is { } r) users = users.Where(u => u.Role == r);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            users = users.Where(u => u.FullName.Contains(q) || u.Email.Contains(q));
        }

        var ids = await users.OrderBy(u => u.FullName).Select(u => u.Id).Take(take).ToListAsync(cancellationToken);
        var people = await GetPeopleAsync(ids, cancellationToken);
        return ids.Where(people.ContainsKey).Select(id => people[id]).ToList();
    }

    public async Task<IReadOnlyList<Guid>> GetActiveUserIdsAsync(UserRole? role, CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking().Where(u => u.Status == UserStatus.Active && (role == null || u.Role == role))
            .Select(u => u.Id).ToListAsync(cancellationToken);

    public Task<Conversation?> FindConversationAsync(Guid conversationId, CancellationToken cancellationToken) =>
        db.Conversations.SingleOrDefaultAsync(c => c.Id == conversationId, cancellationToken);

    public Task<Conversation?> FindDirectAsync(string directKey, CancellationToken cancellationToken) =>
        db.Conversations.SingleOrDefaultAsync(c => c.DirectKey == directKey, cancellationToken);

    public Task<Conversation?> FindSquadConversationAsync(Guid squadId, CancellationToken cancellationToken) =>
        db.Conversations.SingleOrDefaultAsync(c => c.SquadId == squadId, cancellationToken);

    public Task<Conversation?> FindClassConversationAsync(Guid classId, CancellationToken cancellationToken) =>
        db.Conversations.SingleOrDefaultAsync(c => c.ClassId == classId, cancellationToken);

    public Task<Conversation?> FindSupportAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Conversations.SingleOrDefaultAsync(c => c.SupportUserId == userId, cancellationToken);

    public async Task<IReadOnlyList<Conversation>> GetConversationsAsync(ConversationKind kind, CancellationToken cancellationToken) =>
        await db.Conversations.Where(c => c.Kind == kind).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Conversation>> GetConversationsAsync(IReadOnlyCollection<Guid> conversationIds, CancellationToken cancellationToken) =>
        conversationIds.Count == 0 ? [] : await db.Conversations.Where(c => conversationIds.Contains(c.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ConversationMember>> GetMembershipsAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.ConversationMembers.Where(m => m.UserId == userId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ConversationMember>> GetMembersAsync(Guid conversationId, CancellationToken cancellationToken) =>
        await db.ConversationMembers.Where(m => m.ConversationId == conversationId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> CountMembersAsync(IReadOnlyCollection<Guid> conversationIds, CancellationToken cancellationToken) =>
        await db.ConversationMembers.AsNoTracking().Where(m => conversationIds.Contains(m.ConversationId) && m.LeftUtc == null)
            .GroupBy(m => m.ConversationId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

    public async Task<IReadOnlyList<ChatMessage>> GetLastMessagesAsync(IReadOnlyCollection<Guid> conversationIds, CancellationToken cancellationToken)
    {
        if (conversationIds.Count == 0) return [];
        var latest = db.ChatMessages.AsNoTracking().Where(m => conversationIds.Contains(m.ConversationId))
            .GroupBy(m => m.ConversationId).Select(g => new { ConversationId = g.Key, CreatedUtc = g.Max(m => m.CreatedUtc) });
        var rows = await db.ChatMessages.AsNoTracking()
            .Join(latest, m => new { m.ConversationId, m.CreatedUtc }, l => new { l.ConversationId, l.CreatedUtc }, (m, _) => m)
            .ToListAsync(cancellationToken);

        // Two messages of the same instant: the one saved last.
        return rows.GroupBy(m => m.ConversationId).Select(g => g.Last()).ToList();
    }

    public async Task<IReadOnlyList<ChatUnreadRow>> CountUnreadAsync(Guid userId, CancellationToken cancellationToken) =>
        await (from m in db.ChatMessages.AsNoTracking()
               join member in db.ConversationMembers.AsNoTracking() on m.ConversationId equals member.ConversationId
               where member.UserId == userId && member.LeftUtc == null && m.SenderId != userId && m.DeletedUtc == null
                     && (member.LastReadUtc == null || m.CreatedUtc > member.LastReadUtc)
               group m by m.ConversationId into g
               select new ChatUnreadRow(g.Key, g.Count()))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ChatMessage>> GetMessagesAsync(Guid conversationId, DateTime? beforeUtc, int take, CancellationToken cancellationToken) =>
        await db.ChatMessages.AsNoTracking().Where(m => m.ConversationId == conversationId && (beforeUtc == null || m.CreatedUtc < beforeUtc))
            .OrderByDescending(m => m.CreatedUtc).Take(take).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ChatMessage>> GetMessagesAsync(IReadOnlyCollection<Guid> messageIds, CancellationToken cancellationToken) =>
        messageIds.Count == 0 ? [] : await db.ChatMessages.AsNoTracking().Where(m => messageIds.Contains(m.Id)).ToListAsync(cancellationToken);

    public Task<ChatMessage?> FindMessageAsync(Guid messageId, CancellationToken cancellationToken) =>
        db.ChatMessages.SingleOrDefaultAsync(m => m.Id == messageId, cancellationToken);

    public async Task<IReadOnlyList<ChatAttachment>> GetAttachmentsAsync(IReadOnlyCollection<Guid> messageIds, CancellationToken cancellationToken) =>
        messageIds.Count == 0 ? [] : await db.ChatAttachments.AsNoTracking().Where(a => messageIds.Contains(a.MessageId)).ToListAsync(cancellationToken);

    public Task<ChatAttachment?> FindAttachmentAsync(Guid attachmentId, CancellationToken cancellationToken) =>
        db.ChatAttachments.AsNoTracking().SingleOrDefaultAsync(a => a.Id == attachmentId, cancellationToken);

    public async Task<IReadOnlyList<ChatReport>> GetReportsAsync(bool openOnly, CancellationToken cancellationToken) =>
        await db.ChatReports.AsNoTracking().Where(r => !openOnly || r.ResolvedUtc == null)
            .OrderByDescending(r => r.CreatedUtc).Take(200).ToListAsync(cancellationToken);

    public Task<ChatReport?> FindReportAsync(Guid reportId, CancellationToken cancellationToken) =>
        db.ChatReports.SingleOrDefaultAsync(r => r.Id == reportId, cancellationToken);

    public Task<bool> HasReportedAsync(Guid messageId, Guid reporterId, CancellationToken cancellationToken) =>
        db.ChatReports.AnyAsync(r => r.MessageId == messageId && r.ReporterId == reporterId, cancellationToken);

    public async Task<IReadOnlyList<ChatReport>> GetOpenReportsAsync(Guid messageId, CancellationToken cancellationToken) =>
        await db.ChatReports.Where(r => r.MessageId == messageId && r.ResolvedUtc == null).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> CountOpenReportsAsync(IReadOnlyCollection<Guid> conversationIds, CancellationToken cancellationToken) =>
        conversationIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await db.ChatReports.AsNoTracking().Where(r => conversationIds.Contains(r.ConversationId) && r.ResolvedUtc == null)
                .GroupBy(r => r.ConversationId).Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

    public async Task<(IReadOnlyList<Conversation> Items, int Total)> SearchConversationsAsync(
        ConversationKind? kind, string? query, bool flaggedOnly, int skip, int take, CancellationToken cancellationToken)
    {
        var conversations = db.Conversations.AsNoTracking()
            .Where(c => !(c.Kind == ConversationKind.Direct || c.Kind == ConversationKind.Group) || db.ChatMessages.Any(m => m.ConversationId == c.Id));
        if (kind is { } k) conversations = conversations.Where(c => c.Kind == k);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            var people = db.Users.Where(u => u.FullName.Contains(q) || u.Email.Contains(q)).Select(u => u.Id);
            conversations = conversations.Where(c =>
                (c.Title != null && c.Title.Contains(q))
                || db.ConversationMembers.Any(m => m.ConversationId == c.Id && people.Contains(m.UserId)));
        }

        if (flaggedOnly) conversations = conversations.Where(c => db.ChatReports.Any(r => r.ConversationId == c.Id && r.ResolvedUtc == null));

        var total = await conversations.CountAsync(cancellationToken);
        var items = await conversations.OrderByDescending(c => c.LastMessageUtc).ThenBy(c => c.Id).Skip(skip).Take(take).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<ConversationMember>> GetActiveMembersAsync(IReadOnlyCollection<Guid> conversationIds, CancellationToken cancellationToken) =>
        conversationIds.Count == 0
            ? []
            : await db.ConversationMembers.AsNoTracking().Where(m => conversationIds.Contains(m.ConversationId) && m.LeftUtc == null)
                .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ChatMessage>> GetUncheckedTextMessagesAsync(int skip, int take, CancellationToken cancellationToken) =>
        await db.ChatMessages.AsNoTracking()
            .Where(m => m.Text != null && m.DeletedUtc == null
                && !db.ChatReports.Any(r => r.MessageId == m.Id && r.ReporterId == ChatSafety.AutoReporterId))
            .OrderBy(m => m.CreatedUtc).ThenBy(m => m.Id).Skip(skip).Take(take).ToListAsync(cancellationToken);

    public void Add(Conversation conversation) => db.Conversations.Add(conversation);
    public void Add(ConversationMember member) => db.ConversationMembers.Add(member);
    public void Add(ChatMessage message) => db.ChatMessages.Add(message);
    public void Add(ChatAttachment attachment) => db.ChatAttachments.Add(attachment);
    public void Add(ChatReport report) => db.ChatReports.Add(report);
}
