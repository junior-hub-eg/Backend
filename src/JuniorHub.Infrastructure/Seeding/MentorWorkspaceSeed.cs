using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Infrastructure.Mentorship;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// Demo data for the mentor workspace (review notes of 25 Oct 2026): a fixed meeting link and a level, the weekly times
/// as editable availability, notes and student feedback on past sessions, and a short conversation with some students.
/// It only fills what is empty, so it runs on a new database and on one loaded before without touching live data.
/// With <paramref name="onlyMentors"/> it fills those mentors only, and without <paramref name="fillProfile"/> it leaves
/// their meeting link, level and weekly times as they are (a real mentor on the live server, 26 Oct 2026).
/// </summary>
internal sealed class MentorWorkspaceSeed(
    JuniorHubDbContext db, TimeProvider clock, IReadOnlyCollection<Guid>? onlyMentors = null, bool fillProfile = true)
{
    private static readonly string[] Comments =
    [
        "Very clear explanations, thank you!",
        "The examples helped me a lot.",
        "I finally understood how to plan my week.",
        "Great session, I want another one soon.",
        "Patient and kind. I learned a lot.",
    ];

    private static readonly (string Topic, string Agenda, string Notes, string Goals, string FollowUp)[] Plans =
    [
        ("Weekly check-in", "Go over the lessons of the week and the next steps.", "Good progress this week. Keeps a steady routine.",
            "Finish the current level", "Book the next session"),
        ("Project help", "Look at the squad tasks and plan the next ones.", "Split the big task into three small ones.",
            "Ship the first feature", "Share the link with the squad"),
        ("Quiz review", "Review the mistakes of the last quiz.", "Mixed up two ideas; we practised them again.",
            "Pass the level exam", "Redo the practice questions"),
    ];

    private static readonly (bool FromStudent, string Text)[] Conversation =
    [
        (true, "Hi! Can you check my last task when you have time?"),
        (false, "Of course. Share the link and I will look at it today."),
        (true, "Done, thank you! Can we talk about it in our next session?"),
    ];

    /// <summary>Fills the workspace, then copies its messages into the one chat (27 Oct 2026).</summary>
    public async Task FillAsync(CancellationToken cancellationToken)
    {
        await FillRowsAsync(cancellationToken);
        await ChatHistoryImport.EnsureAsync(db, cancellationToken);
    }

    private async Task FillRowsAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var schedules = new MentorSchedules();
        var mentors = await db.Mentors.Where(m => onlyMentors == null || onlyMentors.Contains(m.Id))
            .OrderBy(m => m.FullName).ToListAsync(cancellationToken);
        var withSlots = (await db.MentorSlots.Select(s => s.MentorId).Distinct().ToListAsync(cancellationToken)).ToHashSet();

        for (var i = 0; i < mentors.Count && fillProfile; i++)
        {
            var mentor = mentors[i];
            if (string.IsNullOrWhiteSpace(mentor.MeetingLink))
                mentor.MeetingLink = $"https://meet.juniorhub.demo/{Slug(mentor.FullName)}";
            mentor.MentoringLevel ??= (MentoringLevel)(i % 3);
            if (!withSlots.Contains(mentor.Id))
                db.MentorSlots.AddRange(schedules.For(mentor.Id).Select(t => new MentorSlot(mentor.Id, t.Day, t.Time.ToString("HH:mm"))));
        }

        // Notes on past sessions without any, and feedback on two of every three completed ones.
        var past = await db.MentorSessions
            .Where(s => s.CancelledUtc == null && s.StartsUtc < now && s.MentorNotes == null
                && (onlyMentors == null || onlyMentors.Contains(s.MentorId)))
            .OrderBy(s => s.StartsUtc).ToListAsync(cancellationToken);
        var rated = (await db.SessionFeedbacks.Select(f => f.SessionId).ToListAsync(cancellationToken)).ToHashSet();
        for (var i = 0; i < past.Count; i++)
        {
            var session = past[i];
            var plan = Plans[i % Plans.Length];
            session.UpdateDetails(session.Topic ?? plan.Topic, session.Agenda ?? plan.Agenda, session.MeetingLink, plan.Notes, plan.FollowUp, plan.Goals);
            if (i % 3 != 2 && !session.IsNoShow && !rated.Contains(session.Id))
                db.SessionFeedbacks.Add(new SessionFeedback(session.Id, session.StudentId, session.MentorId, i % 4 == 3 ? 4 : 5,
                    Comments[i % Comments.Length], session.StartsUtc.AddHours(2)));
        }

        // A short conversation with the first two students of each mentor who never wrote to each other.
        var assignments = await db.MentorAssignments
            .Where(a => a.EndedUtc == null && (onlyMentors == null || onlyMentors.Contains(a.MentorId)))
            .OrderBy(a => a.StartedUtc).Select(a => new { a.MentorId, a.StudentId }).ToListAsync(cancellationToken);
        var talked = (await db.DirectMessages.Select(m => new { m.SenderId, m.RecipientId }).Distinct().ToListAsync(cancellationToken))
            .SelectMany(m => new[] { (m.SenderId, m.RecipientId), (m.RecipientId, m.SenderId) }).ToHashSet();
        foreach (var group in assignments.GroupBy(a => a.MentorId))
        {
            var day = 0;
            foreach (var a in group.Take(2))
            {
                if (talked.Contains((a.MentorId, a.StudentId))) continue;
                var start = now.AddDays(-2 - day++).AddHours(-3);
                for (var m = 0; m < Conversation.Length; m++)
                {
                    var (fromStudent, text) = Conversation[m];
                    var message = fromStudent
                        ? new DirectMessage(a.StudentId, a.MentorId, "Student", text, start.AddMinutes(m * 20))
                        : new DirectMessage(a.MentorId, a.StudentId, "Mentor", text, start.AddMinutes(m * 20));
                    // The student's last message stays unread, so the mentor has something to answer.
                    if (m < Conversation.Length - 1) message.MarkRead(start.AddMinutes(m * 20 + 5));
                    db.DirectMessages.Add(message);
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static string Slug(string name) =>
        string.Join("-", name.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)).Replace("'", "");
}
