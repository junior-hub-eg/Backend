using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Learning;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;

namespace JuniorHub.Application.Mentorship;

/// <summary>A mentor's weekly session times in Cairo time (decision of 21 Oct 2026).</summary>
public interface IMentorSchedules
{
    IReadOnlyList<WeeklyTime> For(Guid mentorId);
}

public sealed record WeeklyTime(DayOfWeek Day, TimeOnly Time);

internal static class SessionSlots
{
    /// <summary>How far ahead a student can book.</summary>
    public const int DaysAhead = 14;

    /// <summary>The mentor's session times from tomorrow (Cairo) for <see cref="DaysAhead"/> days, as UTC.</summary>
    public static IReadOnlyList<DateTime> Upcoming(IMentorSchedules schedules, Guid mentorId, TimeProvider clock)
    {
        var times = schedules.For(mentorId);
        var tomorrow = SchoolCalendar.Today(clock).AddDays(1);
        return Enumerable.Range(0, DaysAhead).Select(tomorrow.AddDays)
            .SelectMany(day => times.Where(t => t.Day == day.DayOfWeek).Select(t => SchoolCalendar.ToUtc(day, t.Time)))
            .ToList();
    }
}

/// <summary>The mentor's times for the next two weeks: whether a 1:1 session is free and how many group places are left.</summary>
public sealed class GetMentorSlotsHandler(
    ICurrentStudent currentStudent,
    IMentorshipRepository mentorship,
    IMentorSchedules schedules,
    IMonitorDashboardRepository monitorRepo,
    TimeProvider clock,
    MentorArea.IMentorAreaRepository2? mentorArea = null)
{
    public async Task<Result<MentorSlotsDto>> HandleAsync(Guid mentorId, CancellationToken cancellationToken)
    {
        var mentor = await mentorship.GetMentorAsync(mentorId, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;

        var dbSlots = await monitorRepo.GetMentorSlotsAsync(mentorId, cancellationToken);
        IReadOnlyList<DateTime> slots;
        if (dbSlots.Count > 0)
        {
            var tracked = await monitorRepo.GetMentorTrackedAsync(mentorId, cancellationToken);
            var daysAhead = (tracked?.BookingWindowWeeks ?? 2) * 7;
            var tomorrow = SchoolCalendar.Today(clock).AddDays(1);
            slots = Enumerable.Range(0, daysAhead).Select(tomorrow.AddDays)
                .SelectMany(day => dbSlots.Where(s => s.DayOfWeek == day.DayOfWeek)
                    .Select(s =>
                    {
                        var time = TimeOnly.Parse(s.StartTime);
                        return SchoolCalendar.ToUtc(day, time);
                    }))
                .OrderBy(t => t)
                .ToList();
        }
        else
        {
            slots = SessionSlots.Upcoming(schedules, mentor.Id, clock);
        }

        // No times on the mentor's days off (26 Oct 2026).
        if (mentorArea is not null && await mentorArea.GetTimeOffAsync(mentor.Id, cancellationToken) is { Count: > 0 } off)
            slots = slots.Where(t => !off.Any(o => o.Covers(SchoolCalendar.FromUtc(t).Day))).ToList();
        if (slots.Count == 0) return new MentorSlotsDto(mentor.Id, MentorSession.DurationMinutes, MentorSession.GroupCapacity, []);

        var booked = (await mentorship.GetMentorSessionsAsync(mentor.Id, slots[0], slots[^1].AddMinutes(1), cancellationToken)).ToLookup(s => s.StartsUtc);
        return new MentorSlotsDto(mentor.Id, MentorSession.DurationMinutes, MentorSession.GroupCapacity, slots.Select(start =>
        {
            var at = booked[start].ToList();
            var oneToOne = at.Any(s => s.Type == MentorSessionType.OneToOne);
            var group = at.Count(s => s.Type == MentorSessionType.Group);
            return new SlotDto(start, !oneToOne && group == 0, oneToOne ? 0 : MentorSession.GroupCapacity - group,
                at.FirstOrDefault(s => s.StudentId == currentStudent.Id)?.Type.ToString());
        }).ToList());
    }
}

/// <summary>
/// Books a session with a mentor of one of the student's tracks at one of the mentor's times: 1:1 needs the time free;
/// a group session needs no 1:1 there and a place left. The student cannot be in two sessions at the same time.
/// </summary>
public sealed class BookSessionHandler(
    ICurrentStudent currentStudent,
    IMentorshipRepository mentorship,
    ILearningRepository learning,
    IStudentRepository students,
    IMentorSchedules schedules,
    IMonitorDashboardRepository monitorRepo,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    MentorArea.IMentorAreaRepository2? mentorArea = null)
{
    public async Task<Result<MentorSessionDto>> HandleAsync(BookSessionRequest request, CancellationToken cancellationToken)
    {
        if (request.Type is not { } type || request.StartsUtc is not { } requested) return MentorshipErrors.SessionInvalid;
        var mentor = await mentorship.GetMentorAsync(request.MentorId, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;
        if (!(await MyTracks.IdsAsync(learning, student.Id, cancellationToken)).Any(mentor.Teaches)) return MentorshipErrors.NotInYourTracks;

        var start = DateTime.SpecifyKind(requested.ToUniversalTime(), DateTimeKind.Utc);
        var dbSlots = await monitorRepo.GetMentorSlotsAsync(mentor.Id, cancellationToken);
        if (dbSlots.Count == 0 && !SessionSlots.Upcoming(schedules, mentor.Id, clock).Contains(start))
            return MentorshipErrors.NotAMentorTime;
        if (mentorArea is not null && (await mentorArea.GetTimeOffAsync(mentor.Id, cancellationToken)).Any(o => o.Covers(SchoolCalendar.FromUtc(start).Day)))
            return MentorArea.MentorAreaErrors2.OnTimeOff;

        var at = await mentorship.GetMentorSessionsAsync(mentor.Id, start, start.AddMinutes(1), cancellationToken);
        var free = type == MentorSessionType.OneToOne
            ? at.Count == 0
            : at.All(s => s.Type == MentorSessionType.Group) && at.Count < MentorSession.GroupCapacity;
        if (!free) return MentorshipErrors.TimeTaken;
        if ((await mentorship.GetStudentSessionsAsync(student.Id, start.AddMinutes(-MentorSession.DurationMinutes + 1), cancellationToken))
            .Any(s => s.StartsUtc < start.AddMinutes(MentorSession.DurationMinutes)))
            return MentorshipErrors.YouAreBusy;

        var now = clock.GetUtcNow().UtcDateTime;
        var session = new MentorSession(mentor.Id, student.Id, type, start, now);
        session.UpdateDetails(request.Topic, request.Agenda, null, null, null, null);
        mentorship.Add(session);
        mentorship.Add(new ActivityEvent(student.Id, student.SchoolId, ActivityType.MentorSessionBooked,
            $"Booked a session with {mentor.FullName}", mentor.Id, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return MentorSessionDto.From(session, mentor);
    }
}

/// <summary>The student's booked sessions that have not ended yet, soonest first.</summary>
public sealed class GetMySessionsHandler(ICurrentStudent currentStudent, IMentorshipRepository mentorship, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<MentorSessionDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var from = clock.GetUtcNow().UtcDateTime.AddMinutes(-MentorSession.DurationMinutes);
        return (await mentorship.GetStudentSessionsAsync(currentStudent.Id, from, cancellationToken)).Select(MentorSessionDto.From).ToList();
    }
}

/// <summary>Cancels one of the student's sessions that has not started yet.</summary>
public sealed class CancelSessionHandler(ICurrentStudent currentStudent, IMentorshipRepository mentorship, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<MentorSessionDto>> HandleAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var session = await mentorship.GetStudentSessionAsync(sessionId, currentStudent.Id, cancellationToken);
        if (session is null || !session.IsBooked) return MentorshipErrors.SessionNotFound;
        var now = clock.GetUtcNow().UtcDateTime;
        if (session.StartsUtc <= now) return MentorshipErrors.SessionStarted;

        session.Cancel(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return MentorSessionDto.From(session);
    }
}

/// <param name="Type">OneToOne or Group.</param>
public sealed record BookSessionRequest(Guid MentorId, DateTime? StartsUtc, MentorSessionType? Type, string? Topic = null, string? Agenda = null);

/// <param name="Slots">From tomorrow for two weeks.</param>
public sealed record MentorSlotsDto(Guid MentorId, int DurationMinutes, int GroupCapacity, IReadOnlyList<SlotDto> Slots);

/// <param name="OneToOneAvailable">Nobody booked this time.</param>
/// <param name="GroupSpotsLeft">Places left in a group session (0 when a 1:1 session took the time).</param>
/// <param name="BookedByMe">OneToOne or Group when the student booked this time, else null.</param>
public sealed record SlotDto(DateTime StartsUtc, bool OneToOneAvailable, int GroupSpotsLeft, string? BookedByMe);

public sealed record SessionMentorDto(Guid Id, string FullName, string Title, string TrackCode, string PhotoUrl);

/// <param name="Type">OneToOne or Group.</param>
public sealed record MentorSessionDto(Guid Id, SessionMentorDto Mentor, string Type, DateTime StartsUtc, int DurationMinutes)
{
    internal static MentorSessionDto From(MentorSession s) =>
        new(s.Id, new SessionMentorDto(s.MentorId, s.Mentor.FullName, s.Mentor.Title, s.Mentor.Track.Code, s.Mentor.PhotoUrl),
            s.Type.ToString(), s.StartsUtc, MentorSession.DurationMinutes);

    internal static MentorSessionDto From(MentorSession s, MentorInfo m) =>
        new(s.Id, new SessionMentorDto(m.Id, m.FullName, m.Title, m.TrackCode, m.PhotoUrl), s.Type.ToString(), s.StartsUtc, MentorSession.DurationMinutes);
}
