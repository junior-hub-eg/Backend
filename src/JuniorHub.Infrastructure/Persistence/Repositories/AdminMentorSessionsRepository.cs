using JuniorHub.Application.Admin;
using JuniorHub.Application.MentorArea;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>The admin's view of the mentors' sessions, availability and feedback (26 Oct 2026).</summary>
internal sealed class AdminMentorSessionsRepository(JuniorHubDbContext db) : IAdminMentorSessionsRepository
{
    public async Task<IReadOnlyList<AdminSessionRow>> GetSessionRowsAsync(
        Guid? mentorId, MentorSessionStatus? status, DateTime? fromUtc, DateTime? toUtc, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var sessions = db.MentorSessions.AsNoTracking();
        if (mentorId is { } mentor) sessions = sessions.Where(s => s.MentorId == mentor);
        if (fromUtc is { } from) sessions = sessions.Where(s => s.StartsUtc >= from);
        if (toUtc is { } to) sessions = sessions.Where(s => s.StartsUtc < to);
        sessions = status switch
        {
            MentorSessionStatus.Cancelled => sessions.Where(s => s.CancelledUtc != null),
            MentorSessionStatus.Upcoming => sessions.Where(s => s.CancelledUtc == null && s.StartsUtc > nowUtc),
            MentorSessionStatus.NoShow => sessions.Where(s => s.CancelledUtc == null && s.StartsUtc <= nowUtc && s.IsNoShow),
            MentorSessionStatus.Completed => sessions.Where(s => s.CancelledUtc == null && s.StartsUtc <= nowUtc && !s.IsNoShow),
            _ => sessions,
        };

        var rows = await (from s in sessions
                          join m in db.Mentors on s.MentorId equals m.Id
                          join st in db.Students on s.StudentId equals st.Id
                          select new
                          {
                              s.Id, s.MentorId, MentorName = m.FullName, MentorPhoto = m.PhotoUrl, MentorLink = m.MeetingLink, s.StudentId,
                              StudentName = st.User.FullName, st.PhotoUrl, s.Type, s.StartsUtc, s.CancelledUtc, s.IsNoShow, s.Topic, s.MeetingLink,
                          })
            .ToListAsync(cancellationToken);

        var students = rows.Select(r => r.StudentId).Distinct().ToList();
        var squads = await db.SquadMembers.AsNoTracking()
            .Where(x => students.Contains(x.StudentId) && x.LeftUtc == null && x.Squad.MonitorId != null)
            .Select(x => new { x.StudentId, MonitorId = x.Squad.MonitorId!.Value, x.Squad.Name })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new AdminSessionRow(
                r.Id, r.MentorId, r.MentorName, r.MentorPhoto, r.MentorLink, r.StudentId, r.StudentName, r.PhotoUrl, r.Type, r.StartsUtc, r.CancelledUtc,
                r.IsNoShow, r.Topic, r.MeetingLink,
                squads.FirstOrDefault(q => q.StudentId == r.StudentId && q.MonitorId == r.MentorId)?.Name))
            .ToList();
    }

    public async Task<AdminMentorProfileDto?> GetProfileAsync(Guid mentorId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (await db.Mentors.AsNoTracking().SingleOrDefaultAsync(m => m.Id == mentorId, cancellationToken) is not { } mentor) return null;
        var user = await db.Users.AsNoTracking().Where(u => u.Id == mentorId)
            .Select(u => new { u.Email, u.Phone, u.CreatedUtc }).SingleOrDefaultAsync(cancellationToken);

        var students = await db.MentorAssignments.AsNoTracking()
            .Where(a => a.MentorId == mentorId && a.EndedUtc == null).Select(a => a.StudentId).Distinct().CountAsync(cancellationToken);
        var squads = await db.Squads.AsNoTracking()
            .CountAsync(s => s.MonitorId == mentorId && s.ProjectStatus != ProjectStatus.Completed, cancellationToken);

        var slots = await db.MentorSlots.AsNoTracking().Where(s => s.MentorId == mentorId).ToListAsync(cancellationToken);
        var availability = slots
            .OrderBy(s => (int)s.DayOfWeek).ThenBy(s => s.StartTime)
            .Select(s => new AdminAvailabilitySlotDto((int)s.DayOfWeek, s.StartTime, EndOf(s.StartTime)))
            .ToList();

        var today = DateOnly.FromDateTime(nowUtc);
        var timeOff = (await db.MentorTimeOffs.AsNoTracking()
                .Where(t => t.MentorId == mentorId && t.RemovedUtc == null && t.EndDate >= today)
                .ToListAsync(cancellationToken))
            .OrderBy(t => t.StartDate)
            .Select(t => new TimeOffDto(t.Id, t.StartDate, t.EndDate, t.Reason))
            .ToList();

        var sessions = await db.MentorSessions.AsNoTracking().Where(s => s.MentorId == mentorId)
            .Select(s => new { s.Id, s.StartsUtc, s.CancelledUtc, s.IsNoShow }).ToListAsync(cancellationToken);
        var completed = sessions.Where(s => s.CancelledUtc == null && s.StartsUtc <= nowUtc && !s.IsNoShow).ToList();
        var upcoming = sessions.Count(s => s.CancelledUtc == null && s.StartsUtc > nowUtc);
        var noShow = sessions.Count(s => s.CancelledUtc == null && s.StartsUtc <= nowUtc && s.IsNoShow);
        var cancelled = sessions.Count(s => s.CancelledUtc != null);

        var ratings = await db.SessionFeedbacks.AsNoTracking().Where(f => f.MentorId == mentorId)
            .Select(f => new { f.SessionId, f.Rating }).ToListAsync(cancellationToken);
        var average = ratings.Count == 0 ? mentor.Rating : Math.Round((decimal)ratings.Average(r => r.Rating), 2, MidpointRounding.AwayFromZero);
        var breakdown = Enumerable.Range(1, 5).Reverse().Select(star => ratings.Count(r => r.Rating == star)).ToList();
        var completedIds = completed.Select(s => s.Id).ToHashSet();
        int? feedbackRate = completed.Count == 0
            ? null
            : (int)Math.Round(100.0 * ratings.Select(r => r.SessionId).Distinct().Count(completedIds.Contains) / completed.Count);

        return new AdminMentorProfileDto(
            mentor.Id, mentor.FullName, mentor.Bio, user?.Email, string.IsNullOrWhiteSpace(user?.Phone) ? null : user.Phone, user?.CreatedUtc,
            Split(mentor.Languages), Split(mentor.Skills), mentor.MeetingLink,
            mentor.MaxStudents, mentor.MaxSquads, students, squads,
            mentor.MaxStudents <= 0 ? 0 : (int)Math.Round(100.0 * students / mentor.MaxStudents),
            availability, Math.Round(availability.Count * MentorSession.DurationMinutes / 60.0, 2), timeOff,
            average, ratings.Count, breakdown, feedbackRate, await AverageReplyHoursAsync(mentorId, nowUtc, cancellationToken),
            completed.Count, upcoming, noShow, cancelled, Math.Round(completed.Count * MentorSession.DurationMinutes / 60.0, 2));
    }

    public async Task<AdminMentorFeedbackPageDto?> GetFeedbackAsync(Guid mentorId, int page, int pageSize, CancellationToken cancellationToken)
    {
        if (!await db.Mentors.AnyAsync(m => m.Id == mentorId, cancellationToken)) return null;
        var feedback = db.SessionFeedbacks.AsNoTracking().Where(f => f.MentorId == mentorId);
        var total = await feedback.CountAsync(cancellationToken);
        var average = total == 0 ? 0m : Math.Round((decimal)await feedback.AverageAsync(f => (double)f.Rating, cancellationToken), 2, MidpointRounding.AwayFromZero);
        var rows = await (from f in feedback
                          join st in db.Students on f.StudentId equals st.Id
                          orderby f.CreatedUtc descending
                          select new
                          {
                              f.Id, f.StudentId, st.User.FullName, st.PhotoUrl, f.Rating, f.Comment, f.CreatedUtc, f.SessionId,
                              Session = db.MentorSessions.Where(s => s.Id == f.SessionId).Select(s => new { s.StartsUtc, s.Topic }).FirstOrDefault(),
                          })
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return new AdminMentorFeedbackPageDto(
            rows.Select(r => new AdminFeedbackDto(r.Id, r.StudentId, r.FullName, r.PhotoUrl, r.Rating, r.Comment, r.CreatedUtc, r.SessionId,
                r.Session?.StartsUtc, r.Session?.Topic)).ToList(),
            total, page, pageSize, average);
    }

    public Task<MentorSession?> FindSessionAsync(Guid sessionId, CancellationToken cancellationToken) =>
        db.MentorSessions.SingleOrDefaultAsync(s => s.Id == sessionId, cancellationToken);

    /// <summary>For each student message to the mentor in the last 90 days, the time until the mentor's next message to that student.</summary>
    private async Task<double?> AverageReplyHoursAsync(Guid mentorId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var since = nowUtc.AddDays(-90);
        // The mentor's direct conversations of the one chat (27 Oct 2026).
        var mine = db.ConversationMembers.Where(m => m.UserId == mentorId).Select(m => m.ConversationId);
        var messages = await db.ChatMessages.AsNoTracking()
            .Where(m => mine.Contains(m.ConversationId) && m.CreatedUtc >= since)
            .Join(db.Conversations.Where(c => c.Kind == Domain.Chat.ConversationKind.Direct), m => m.ConversationId, c => c.Id,
                (m, _) => new { m.SenderId, m.ConversationId, m.CreatedUtc })
            .ToListAsync(cancellationToken);
        var waits = new List<double>();
        foreach (var thread in messages.GroupBy(m => m.ConversationId))
        {
            DateTime? waitingSince = null;
            foreach (var m in thread.OrderBy(m => m.CreatedUtc))
            {
                if (m.SenderId != mentorId) waitingSince ??= m.CreatedUtc;
                else if (waitingSince is { } asked)
                {
                    waits.Add((m.CreatedUtc - asked).TotalHours);
                    waitingSince = null;
                }
            }
        }
        return waits.Count == 0 ? null : Math.Round(waits.Average(), 1);
    }

    private static string EndOf(string startTime) =>
        TimeOnly.TryParse(startTime, out var start) ? start.AddMinutes(MentorSession.DurationMinutes).ToString("HH:mm") : startTime;

    private static List<string> Split(string? text) =>
        string.IsNullOrWhiteSpace(text) ? [] : text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
}
