using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Interns;
using JuniorHub.Application.Teachers;
using JuniorHub.Domain.Chat;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Chat;

/// <summary>What the signed-in person may do in a conversation.</summary>
public sealed record ChatAccess(Conversation Conversation, ConversationMember Member, bool CanWrite);

/// <summary>
/// Who is in which conversation. Direct and group members are saved when the conversation starts. Squad and class
/// conversations follow the squads and classes: a person joins theirs when they open the chat and leaves it when they are no
/// longer in the squad or class. Every admin is in every support and broadcast conversation, and everyone else in the
/// broadcasts of their role.
/// A person's page asks for the chat button and the conversation list at the same moment, so two requests can add the same
/// member or start the same conversation together; the one that loses the race reads again and keeps the other's row.
/// </summary>
public sealed class ChatMembership(
    IChatRepository chat,
    IInternsRepository interns,
    ITeachingRepository teaching,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    /// <summary>Brings the person's squad, class, broadcast and support memberships up to date.</summary>
    public async Task SyncAsync(Guid userId, UserRole role, CancellationToken cancellationToken)
    {
        // Once more after losing a race; a second loss is left to the next call (this only keeps memberships current).
        for (var attempt = 0; attempt < 2; attempt++)
            if (await TrySyncAsync(userId, role, cancellationToken)) return;
    }

    private async Task<bool> TrySyncAsync(Guid userId, UserRole role, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var memberships = (await chat.GetMembershipsAsync(userId, cancellationToken)).ToDictionary(m => m.ConversationId);
        var conversations = (await chat.GetConversationsAsync(memberships.Keys, cancellationToken)).ToDictionary(c => c.Id);
        var wanted = new HashSet<Guid>();

        foreach (var squadId in await SquadsOfAsync(userId, role, cancellationToken))
            if (await SquadConversationAsync(squadId, now, cancellationToken) is { } c) wanted.Add(c.Id);
        foreach (var (classId, title) in await ClassesOfAsync(userId, role, cancellationToken))
            wanted.Add((await ClassConversationAsync(classId, title, now, cancellationToken)).Id);
        foreach (var audience in ChatNames.AudiencesOf(role))
            if (await FindBroadcastAsync(audience, cancellationToken) is { } c) wanted.Add(c.Id);
        if (role == UserRole.Admin)
            foreach (var c in await chat.GetConversationsAsync(ConversationKind.Support, cancellationToken)) wanted.Add(c.Id);

        foreach (var id in wanted)
        {
            if (memberships.TryGetValue(id, out var member)) member.LeftUtc = null;
            else chat.Add(new ConversationMember { ConversationId = id, UserId = userId, JoinedUtc = now, LastReadUtc = now });
        }

        // Out of a squad or class they left; a broadcast or support for a role they no longer have.
        foreach (var member in memberships.Values.Where(m => m.IsActive && !wanted.Contains(m.ConversationId)))
        {
            if (!conversations.TryGetValue(member.ConversationId, out var c)) continue;
            var follows = c.Kind is ConversationKind.Squad or ConversationKind.Class or ConversationKind.Broadcast;
            if (follows || (c.Kind == ConversationKind.Support && c.SupportUserId != userId)) member.LeftUtc = now;
        }

        return await unitOfWork.TrySaveChangesAsync(cancellationToken);
    }

    /// <summary>The person's way into a conversation, or null when they may not see it.</summary>
    public async Task<ChatAccess?> AccessAsync(Guid conversationId, Guid userId, UserRole role, CancellationToken cancellationToken)
    {
        var (saved, access) = await TryAccessAsync(conversationId, userId, role, cancellationToken);
        return saved ? access : (await TryAccessAsync(conversationId, userId, role, cancellationToken)).Access;
    }

    private async Task<(bool Saved, ChatAccess? Access)> TryAccessAsync(Guid conversationId, Guid userId, UserRole role, CancellationToken cancellationToken)
    {
        if (await chat.FindConversationAsync(conversationId, cancellationToken) is not { } conversation) return (true, null);
        var members = await chat.GetMembersAsync(conversationId, cancellationToken);
        var member = members.FirstOrDefault(m => m.UserId == userId);

        var allowed = conversation.Kind switch
        {
            ConversationKind.Support => role == UserRole.Admin || conversation.SupportUserId == userId,
            ConversationKind.Broadcast => conversation.Audience is { } a && ChatNames.Reaches(a, role),
            _ => member is { IsActive: true },
        };
        if (!allowed) return (true, null);

        if (member is null)
        {
            member = new ConversationMember { ConversationId = conversationId, UserId = userId, JoinedUtc = clock.GetUtcNow().UtcDateTime };
            chat.Add(member);
            if (!await unitOfWork.TrySaveChangesAsync(cancellationToken)) return (false, null);
        }
        else if (!member.IsActive)
        {
            member.LeftUtc = null;
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return (true, new ChatAccess(conversation, member, conversation.Kind != ConversationKind.Broadcast || role == UserRole.Admin));
    }

    /// <summary>
    /// Everyone a new message goes to, the sender too. A squad's and a class's members are brought up to date first, so
    /// someone who never opened the chat still hears it; they join having read what came before <paramref name="sentUtc"/>.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> AudienceAsync(Conversation conversation, DateTime sentUtc, CancellationToken cancellationToken)
    {
        var now = sentUtc.AddTicks(-1);
        switch (conversation.Kind)
        {
            case ConversationKind.Broadcast when conversation.Audience is { } audience:
                // Everyone it reaches joins now, so the message waits unread for them.
                var readers = await chat.GetActiveUserIdsAsync(ChatNames.RoleOf(audience), cancellationToken);
                var admins = await chat.GetActiveUserIdsAsync(UserRole.Admin, cancellationToken);
                var everyone = readers.Concat(admins).Distinct().ToList();
                await SetMembersAsync(conversation.Id, everyone, _ => false, now, cancellationToken);
                return everyone;
            case ConversationKind.Support:
                var support = (await chat.GetActiveUserIdsAsync(UserRole.Admin, cancellationToken))
                    .Append(conversation.SupportUserId ?? Guid.Empty).Where(id => id != Guid.Empty).Distinct().ToList();
                await SetMembersAsync(conversation.Id, support, _ => false, now, cancellationToken);
                return support;
            case ConversationKind.Squad when conversation.SquadId is { } squadId:
                var squad = await interns.GetSquadEntityAsync(squadId, cancellationToken);
                var students = (await interns.GetCurrentMembersAsync(squadId, cancellationToken)).Select(m => m.StudentId);
                await SetMembersAsync(conversation.Id, squad?.MonitorId is { } monitor ? students.Append(monitor) : students, _ => true, now, cancellationToken);
                break;
            case ConversationKind.Class when conversation.ClassId is { } classId:
                if (await teaching.FindClassAsync(classId, cancellationToken) is { } schoolClass)
                {
                    // The teachers join when they open the chat; only students follow the roster.
                    var roster = (await teaching.GetRosterAsync([ClassKey.Of(schoolClass)], cancellationToken)).Select(r => r.StudentId).ToList();
                    var current = (await chat.GetMembersAsync(conversation.Id, cancellationToken)).Select(m => m.UserId).ToList();
                    var people = await chat.GetPeopleAsync(current, cancellationToken);
                    await SetMembersAsync(conversation.Id, roster,
                        id => !people.TryGetValue(id, out var p) || p.Role == UserRole.Student, now, cancellationToken);
                }

                break;
        }

        return (await chat.GetMembersAsync(conversation.Id, cancellationToken)).Where(m => m.IsActive).Select(m => m.UserId).ToList();
    }

    /// <summary>The direct conversation of two people, started when missing.</summary>
    public async Task<Conversation> DirectAsync(Guid me, Guid other, CancellationToken cancellationToken)
    {
        var key = Conversation.DirectKeyOf(me, other);
        if (await chat.FindDirectAsync(key, cancellationToken) is { } existing) return existing;
        var now = clock.GetUtcNow().UtcDateTime;
        var conversation = new Conversation { Kind = ConversationKind.Direct, DirectKey = key, CreatedById = me, CreatedUtc = now, LastMessageUtc = now };
        chat.Add(conversation);
        chat.Add(new ConversationMember { ConversationId = conversation.Id, UserId = me, JoinedUtc = now, LastReadUtc = now });
        if (other != me) chat.Add(new ConversationMember { ConversationId = conversation.Id, UserId = other, JoinedUtc = now });
        if (await unitOfWork.TrySaveChangesAsync(cancellationToken)) return conversation;
        return await chat.FindDirectAsync(key, cancellationToken) ?? throw new InvalidOperationException("The direct conversation was not saved.");
    }

    /// <summary>The person's conversation with the admins, started when missing.</summary>
    public async Task<Conversation> SupportAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await chat.FindSupportAsync(userId, cancellationToken) is { } existing) return existing;
        var now = clock.GetUtcNow().UtcDateTime;
        var conversation = new Conversation
        {
            Kind = ConversationKind.Support, Title = "Technical support", SupportUserId = userId, CreatedById = userId, CreatedUtc = now, LastMessageUtc = now,
        };
        chat.Add(conversation);
        chat.Add(new ConversationMember { ConversationId = conversation.Id, UserId = userId, JoinedUtc = now, LastReadUtc = now });
        if (await unitOfWork.TrySaveChangesAsync(cancellationToken)) return conversation;
        return await chat.FindSupportAsync(userId, cancellationToken) ?? throw new InvalidOperationException("The support conversation was not saved.");
    }

    /// <summary>The broadcast conversation of an audience, started when missing.</summary>
    public async Task<Conversation> BroadcastAsync(BroadcastAudience audience, Guid adminId, CancellationToken cancellationToken)
    {
        if (await FindBroadcastAsync(audience, cancellationToken) is { } existing) return existing;
        var now = clock.GetUtcNow().UtcDateTime;
        var conversation = new Conversation
        {
            Kind = ConversationKind.Broadcast, Audience = audience, Title = BroadcastTitle(audience), CreatedById = adminId, CreatedUtc = now, LastMessageUtc = now,
        };
        chat.Add(conversation);
        if (await unitOfWork.TrySaveChangesAsync(cancellationToken)) return conversation;
        return await FindBroadcastAsync(audience, cancellationToken) ?? throw new InvalidOperationException("The broadcast conversation was not saved.");
    }

    public static string BroadcastTitle(BroadcastAudience audience) => audience switch
    {
        BroadcastAudience.Students => "Announcements for students",
        BroadcastAudience.Mentors => "Announcements for mentors",
        BroadcastAudience.Teachers => "Announcements for teachers",
        _ => "Announcements",
    };

    private async Task<Conversation?> FindBroadcastAsync(BroadcastAudience audience, CancellationToken cancellationToken) =>
        (await chat.GetConversationsAsync(ConversationKind.Broadcast, cancellationToken)).FirstOrDefault(c => c.Audience == audience);

    private async Task<IReadOnlyList<Guid>> SquadsOfAsync(Guid userId, UserRole role, CancellationToken cancellationToken) => role switch
    {
        UserRole.Student => await interns.GetSquadAsync(userId, cancellationToken) is { } squad ? [squad.Id] : [],
        UserRole.Mentor => await interns.GetMonitoredSquadIdsAsync(userId, cancellationToken),
        _ => [],
    };

    private async Task<IReadOnlyList<(Guid ClassId, string Title)>> ClassesOfAsync(Guid userId, UserRole role, CancellationToken cancellationToken)
    {
        if (role == UserRole.Student)
            return (await teaching.GetStudentClassesAsync(userId, cancellationToken))
                .Where(x => x.Status == ClassMembershipStatus.Active).Select(x => (x.Class.Id, x.Class.Name)).ToList();
        if (role == UserRole.Teacher && await teaching.GetTeacherAsync(userId, cancellationToken) is { } teacher)
            return (await teaching.GetClassesAsync(teacher.SchoolId, teacher.GradeList(), cancellationToken)).Select(c => (c.Id, c.Name)).ToList();
        return [];
    }

    private async Task<Conversation?> SquadConversationAsync(Guid squadId, DateTime now, CancellationToken cancellationToken)
    {
        if (await chat.FindSquadConversationAsync(squadId, cancellationToken) is { } existing) return existing;
        if (await interns.GetSquadEntityAsync(squadId, cancellationToken) is not { } squad) return null;
        var conversation = new Conversation { Kind = ConversationKind.Squad, SquadId = squadId, Title = squad.Name, CreatedUtc = now, LastMessageUtc = now };
        chat.Add(conversation);
        return conversation;
    }

    private async Task<Conversation> ClassConversationAsync(Guid classId, string title, DateTime now, CancellationToken cancellationToken)
    {
        if (await chat.FindClassConversationAsync(classId, cancellationToken) is { } existing) return existing;
        var conversation = new Conversation { Kind = ConversationKind.Class, ClassId = classId, Title = title, CreatedUtc = now, LastMessageUtc = now };
        chat.Add(conversation);
        return conversation;
    }

    /// <summary>The conversation's members become these people; others leave when <paramref name="mayLeave"/> says so.</summary>
    private async Task SetMembersAsync(
        Guid conversationId, IEnumerable<Guid> userIds, Func<Guid, bool> mayLeave, DateTime now, CancellationToken cancellationToken)
    {
        var wanted = userIds.ToHashSet();
        // Two messages sent at once can add the same new members; the second sender reads again.
        if (!await TrySetMembersAsync(conversationId, wanted, mayLeave, now, cancellationToken))
            await TrySetMembersAsync(conversationId, wanted, mayLeave, now, cancellationToken);
    }

    private async Task<bool> TrySetMembersAsync(
        Guid conversationId, HashSet<Guid> wanted, Func<Guid, bool> mayLeave, DateTime now, CancellationToken cancellationToken)
    {
        var members = (await chat.GetMembersAsync(conversationId, cancellationToken)).ToDictionary(m => m.UserId);
        var changed = false;
        foreach (var id in wanted)
        {
            if (members.TryGetValue(id, out var member))
            {
                if (member.IsActive) continue;
                member.LeftUtc = null;
            }
            else chat.Add(new ConversationMember { ConversationId = conversationId, UserId = id, JoinedUtc = now, LastReadUtc = now });
            changed = true;
        }

        foreach (var member in members.Values.Where(m => m.IsActive && !wanted.Contains(m.UserId) && mayLeave(m.UserId)))
        {
            member.LeftUtc = now;
            changed = true;
        }

        return !changed || await unitOfWork.TrySaveChangesAsync(cancellationToken);
    }
}
