using JuniorHub.Application.Mentorship;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class MonitorDashboardRepository(JuniorHubDbContext db) : IMonitorDashboardRepository
{
    public async Task<IReadOnlyList<MentorSession>> GetMonitorSessionsAsync(Guid mentorId, MentorSessionStatus? status, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var query = db.MentorSessions.AsNoTracking().Where(s => s.MentorId == mentorId);
        if (status is not null)
        {
            if (status == MentorSessionStatus.Cancelled)
                query = query.Where(s => s.CancelledUtc != null);
            else if (status == MentorSessionStatus.Upcoming)
                query = query.Where(s => s.CancelledUtc == null && s.StartsUtc > nowUtc);
            else if (status == MentorSessionStatus.NoShow)
                query = query.Where(s => s.CancelledUtc == null && s.IsNoShow);
            else if (status == MentorSessionStatus.Completed)
                query = query.Where(s => s.CancelledUtc == null && s.StartsUtc <= nowUtc && !s.IsNoShow);
        }

        return await query.OrderByDescending(s => s.StartsUtc).ToListAsync(cancellationToken);
    }

    public Task<MentorSession?> GetMonitorSessionAsync(Guid sessionId, Guid mentorId, CancellationToken cancellationToken)
    {
        var query = db.MentorSessions.Where(s => s.Id == sessionId);
        if (mentorId != Guid.Empty)
            query = query.Where(s => s.MentorId == mentorId);
        return query.SingleOrDefaultAsync(cancellationToken);
    }

    public Task<Mentor?> GetMentorTrackedAsync(Guid mentorId, CancellationToken cancellationToken) =>
        db.Mentors.Include(m => m.Track).SingleOrDefaultAsync(m => m.Id == mentorId, cancellationToken);

    public async Task<IReadOnlyList<ActivityEvent>> GetMentorStudentActivityAsync(Guid mentorId, int days, CancellationToken cancellationToken)
    {
        var studentIds = await db.MentorAssignments
            .Where(a => a.MentorId == mentorId && a.EndedUtc == null)
            .Select(a => a.StudentId)
            .ToListAsync(cancellationToken);

        var cutoff = DateTime.UtcNow.AddDays(-days);
        return await db.ActivityEvents.AsNoTracking()
            .Where(e => studentIds.Contains(e.StudentId) && e.CreatedUtc >= cutoff)
            .OrderByDescending(e => e.CreatedUtc)
            .Take(50)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MentorSession>> GetUpcomingSessionsAsync(Guid mentorId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken) =>
        await db.MentorSessions.AsNoTracking()
            .Where(s => s.MentorId == mentorId && s.CancelledUtc == null && s.StartsUtc >= fromUtc && s.StartsUtc <= toUtc)
            .OrderBy(s => s.StartsUtc)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetStudentNamesAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken)
    {
        var ids = studentIds.Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<Guid, string>();
        return await db.Students.AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .Select(s => new { s.Id, s.User.FullName })
            .ToDictionaryAsync(x => x.Id, x => x.FullName, cancellationToken);
    }

    public Task<int> CountUnreadMessagesForMentorAsync(Guid mentorId, CancellationToken cancellationToken) =>
        db.DirectMessages.CountAsync(m => m.RecipientId == mentorId && m.ReadUtc == null, cancellationToken);

    public Task<int> CountUnreadMessagesForStudentAsync(Guid studentId, CancellationToken cancellationToken) =>
        db.DirectMessages.CountAsync(m => m.RecipientId == studentId && m.ReadUtc == null, cancellationToken);

    public async Task<IReadOnlyList<MonitorStudentDto>> GetMonitorStudentsAsync(Guid mentorId, CancellationToken cancellationToken)
    {
        var assignments = await db.MentorAssignments.AsNoTracking()
            .Where(a => a.MentorId == mentorId && a.EndedUtc == null)
            .ToListAsync(cancellationToken);

        var trackIds = assignments.Select(a => a.TrackId).Distinct().ToList();
        var tracks = await db.Tracks.AsNoTracking()
            .Where(t => trackIds.Contains(t.Id))
            .ToListAsync(cancellationToken);

        var studentIds = assignments.Select(a => a.StudentId).Distinct().ToList();
        var students = await db.Students.AsNoTracking()
            .Include(s => s.User)
            .Where(s => studentIds.Contains(s.Id))
            .ToListAsync(cancellationToken);

        var progressList = await db.LessonProgress.AsNoTracking()
            .Where(p => studentIds.Contains(p.StudentId))
            .ToListAsync(cancellationToken);

        var badges = await db.StudentBadges.AsNoTracking()
            .Include(b => b.Badge)
            .Where(b => studentIds.Contains(b.StudentId))
            .ToListAsync(cancellationToken);

        var recentActivities = await db.ActivityEvents.AsNoTracking()
            .Where(e => studentIds.Contains(e.StudentId))
            .OrderByDescending(e => e.CreatedUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        var result = new List<MonitorStudentDto>();
        foreach (var a in assignments)
        {
            var st = students.FirstOrDefault(s => s.Id == a.StudentId);
            if (st is null) continue;

            var name = st.User?.FullName ?? "Student";
            var initials = string.Join("", name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => x[0])).ToUpperInvariant();
            if (initials.Length > 2) initials = initials[..2];

            var trackName = tracks.FirstOrDefault(t => t.Id == a.TrackId)?.Name ?? "General";

            var stProgress = progressList.Where(p => p.StudentId == st.Id).ToList();
            var completedCount = stProgress.Count(p => p.IsDone);
            var pct = Math.Min(100, completedCount * 10);

            var stRecent = recentActivities
                .Where(e => e.StudentId == st.Id)
                .Take(3)
                .Select(e => new MonitorStudentRecentDto(e.Text, e.CreatedUtc.ToString("d MMM"), true))
                .ToList();

            var stBadges = badges.Where(b => b.StudentId == st.Id).Select(b => b.Badge.Name).ToList();

            result.Add(new MonitorStudentDto(
                st.Id,
                name,
                initials,
                trackName,
                "Course Progress",
                pct,
                completedCount,
                0,
                stRecent,
                ["Continue next lesson", "Schedule follow-up session"],
                stBadges));
        }

        return result;
    }

    public async Task<MonitorStudentDto?> GetMonitorStudentDetailAsync(Guid mentorId, Guid studentId, CancellationToken cancellationToken)
    {
        var assignment = await db.MentorAssignments.AsNoTracking()
            .Where(a => a.MentorId == mentorId && a.StudentId == studentId && a.EndedUtc == null)
            .FirstOrDefaultAsync(cancellationToken);

        string? trackName = null;
        if (assignment is not null)
        {
            var track = await db.Tracks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == assignment.TrackId, cancellationToken);
            trackName = track?.Name;
        }

        var student = await db.Students.AsNoTracking()
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.Id == studentId, cancellationToken);

        if (student is null) return null;

        var name = student.User?.FullName ?? "Student";
        var initials = string.Join("", name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => x[0])).ToUpperInvariant();
        if (initials.Length > 2) initials = initials[..2];

        var stProgress = await db.LessonProgress.AsNoTracking().Where(p => p.StudentId == studentId).ToListAsync(cancellationToken);
        var completedCount = stProgress.Count(p => p.IsDone);
        var pct = Math.Min(100, completedCount * 10);

        var recentActivities = await db.ActivityEvents.AsNoTracking()
            .Where(e => e.StudentId == studentId)
            .OrderByDescending(e => e.CreatedUtc)
            .Take(5)
            .Select(e => new MonitorStudentRecentDto(e.Text, e.CreatedUtc.ToString("d MMM"), true))
            .ToListAsync(cancellationToken);

        var badges = await db.StudentBadges.AsNoTracking()
            .Include(b => b.Badge)
            .Where(b => b.StudentId == studentId)
            .Select(b => b.Badge.Name)
            .ToListAsync(cancellationToken);

        return new MonitorStudentDto(
            student.Id,
            name,
            initials,
            trackName ?? "General",
            "Course Progress",
            pct,
            completedCount,
            0,
            recentActivities,
            ["Finish homework assignment", "Review latest feedback"],
            badges);
    }

    public async Task<IReadOnlyList<SessionFeedback>> GetMentorFeedbackAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await db.SessionFeedbacks.AsNoTracking()
            .Where(f => f.MentorId == mentorId)
            .OrderByDescending(f => f.CreatedUtc)
            .ToListAsync(cancellationToken);

    public void AddSessionFeedback(SessionFeedback feedback) => db.SessionFeedbacks.Add(feedback);

    public async Task<IReadOnlyList<DirectMessage>> GetConversationsForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.DirectMessages.AsNoTracking()
            .Where(m => m.SenderId == userId || m.RecipientId == userId)
            .OrderByDescending(m => m.CreatedUtc)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DirectMessage>> GetMessagesBetweenAsync(Guid userA, Guid userB, CancellationToken cancellationToken) =>
        await db.DirectMessages.AsNoTracking()
            .Where(m => (m.SenderId == userA && m.RecipientId == userB) || (m.SenderId == userB && m.RecipientId == userA))
            .OrderBy(m => m.CreatedUtc)
            .ToListAsync(cancellationToken);

    public void AddDirectMessage(DirectMessage message) => db.DirectMessages.Add(message);

    public async Task MarkMessagesReadAsync(Guid recipientId, Guid senderId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var unread = await db.DirectMessages
            .Where(m => m.RecipientId == recipientId && m.SenderId == senderId && m.ReadUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var m in unread)
            m.MarkRead(nowUtc);

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MentorSlot>> GetMentorSlotsAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await db.MentorSlots.AsNoTracking()
            .Where(s => s.MentorId == mentorId)
            .ToListAsync(cancellationToken);

    public async Task SetMentorSlotsAsync(Guid mentorId, IReadOnlyList<MentorSlot> slots, CancellationToken cancellationToken)
    {
        var existing = await db.MentorSlots.Where(s => s.MentorId == mentorId).ToListAsync(cancellationToken);
        db.MentorSlots.RemoveRange(existing);
        db.MentorSlots.AddRange(slots);
    }
}
