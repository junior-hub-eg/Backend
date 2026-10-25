using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Learning;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;

namespace JuniorHub.Application.Mentorship;

public interface IMentorshipRepository
{
    /// <summary>Active mentors, of the given tracks only when trackIds is not null, by rating then name.</summary>
    Task<IReadOnlyList<MentorInfo>> GetMentorsAsync(IReadOnlyCollection<Guid>? trackIds, CancellationToken cancellationToken);

    Task<MentorInfo?> GetMentorAsync(Guid mentorId, CancellationToken cancellationToken);

    Task<int> CountCurrentStudentsAsync(Guid mentorId, CancellationToken cancellationToken);

    /// <summary>The student's assignments, newest first, tracked.</summary>
    Task<IReadOnlyList<MentorAssignment>> GetAssignmentsAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>The track id for a code (any case), or null.</summary>
    Task<Guid?> GetTrackIdAsync(string code, CancellationToken cancellationToken);

    /// <summary>Booked sessions of a mentor that start in [fromUtc, toUtc).</summary>
    Task<IReadOnlyList<MentorSession>> GetMentorSessionsAsync(Guid mentorId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);

    /// <summary>The student's booked sessions that start at or after fromUtc, soonest first, with their mentor.</summary>
    Task<IReadOnlyList<MentorSession>> GetStudentSessionsAsync(Guid studentId, DateTime fromUtc, CancellationToken cancellationToken);

    /// <summary>One of the student's sessions, tracked, or null.</summary>
    Task<MentorSession?> GetStudentSessionAsync(Guid sessionId, Guid studentId, CancellationToken cancellationToken);

    /// <summary>Pending mentor change requests, oldest first: one student's, or everyone's when null.</summary>
    Task<IReadOnlyList<MentorChangeRequest>> GetPendingChangeRequestsAsync(Guid? studentId, CancellationToken cancellationToken);

    /// <summary>One request, tracked.</summary>
    Task<MentorChangeRequest?> FindChangeRequestAsync(Guid requestId, CancellationToken cancellationToken);

    void Add(MentorChangeRequest request);
    void Add(MentorAssignment assignment);
    void Add(MentorSession session);
    void Add(ActivityEvent activity);
}

/// <param name="TrackId">The mentor's own track, or the track they are shown in (see <see cref="ForTrack"/>).</param>
/// <param name="OtherTracks">Tracks the admin added for the mentor (review notes of 25 Oct 2026).</param>
public sealed record MentorInfo(
    Guid Id, string FullName, string Title, Guid TrackId, string TrackCode, string PhotoUrl, int YearsOfExperience, decimal Rating,
    string Languages, string Availability, string Bio, string Skills, IReadOnlyList<MentorTrackRef>? OtherTracks = null)
{
    /// <summary>Every track the mentor teaches, their own first.</summary>
    public IReadOnlyList<MentorTrackRef> AllTracks =>
        [new MentorTrackRef(TrackId, TrackCode), .. (OtherTracks ?? []).Where(t => t.TrackId != TrackId)];

    public bool Teaches(Guid trackId) => AllTracks.Any(t => t.TrackId == trackId);

    /// <summary>The first of <paramref name="trackIds"/> the mentor teaches (their own track first), or null.</summary>
    public MentorTrackRef? FirstTaught(IEnumerable<Guid> trackIds)
    {
        var wanted = trackIds.ToHashSet();
        return AllTracks.FirstOrDefault(t => wanted.Contains(t.TrackId));
    }

    /// <summary>The first of <paramref name="trackIds"/>, in their order, that the mentor teaches.</summary>
    public MentorTrackRef? FirstTaughtInOrder(IEnumerable<Guid> trackIds) =>
        trackIds.Select(id => AllTracks.FirstOrDefault(t => t.TrackId == id)).FirstOrDefault(t => t is not null);

    /// <summary>The mentor as shown in one of their tracks: that track becomes TrackId and TrackCode.</summary>
    public MentorInfo ForTrack(MentorTrackRef track) => this with { TrackId = track.TrackId, TrackCode = track.Code };
}

public sealed record MentorTrackRef(Guid TrackId, string Code);

/// <summary>
/// FR-MEN-01 with a mentor per track (decision of 21 Oct 2026): by default the mentors of every track the student
/// learns; another track with ?track=, or all with ?all=true.
/// </summary>
public sealed class GetMentorsHandler(ICurrentStudent currentStudent, IMentorshipRepository mentorship, ILearningRepository learning)
{
    public async Task<Result<IReadOnlyList<MentorDto>>> HandleAsync(string? track, bool all, CancellationToken cancellationToken)
    {
        IReadOnlyCollection<Guid>? trackIds = null;
        if (!all && !string.IsNullOrWhiteSpace(track))
        {
            var trackId = await mentorship.GetTrackIdAsync(track, cancellationToken);
            if (trackId is null) return MentorshipErrors.TrackNotFound;
            trackIds = [trackId.Value];
        }
        else if (!all)
        {
            trackIds = await MyTracks.IdsAsync(learning, currentStudent.Id, cancellationToken);
        }

        var mine = await MyMentor.CurrentIdsAsync(mentorship, currentStudent.Id, cancellationToken);
        return (await mentorship.GetMentorsAsync(trackIds, cancellationToken)).Select(m => MentorDto.From(m, mine.Contains(m.Id))).ToList();
    }
}

/// <summary>Public mentor browse (Section 6): active mentors filtered by track, min experience, search term.</summary>
public sealed class GetPublicMentorsHandler(IMentorshipRepository mentorship)
{
    public async Task<Result<IReadOnlyList<MentorDto>>> HandleAsync(
        string? track,
        int? minExperience,
        string? search,
        CancellationToken cancellationToken)
    {
        IReadOnlyCollection<Guid>? trackIds = null;
        if (!string.IsNullOrWhiteSpace(track))
        {
            var trackId = await mentorship.GetTrackIdAsync(track, cancellationToken);
            if (trackId is null) return MentorshipErrors.TrackNotFound;
            trackIds = [trackId.Value];
        }

        var mentors = await mentorship.GetMentorsAsync(trackIds, cancellationToken);

        if (minExperience.HasValue)
        {
            mentors = mentors.Where(m => m.YearsOfExperience >= minExperience.Value).ToList();
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim();
            mentors = mentors.Where(m =>
                m.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.Skills.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.Bio.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return mentors.Select(m => MentorDto.From(m, isMine: false)).ToList();
    }
}

/// <summary>FR-MEN-02: a mentor's profile with how many students they mentor now.</summary>
public sealed class GetMentorHandler(ICurrentStudent currentStudent, IMentorshipRepository mentorship)
{
    public async Task<Result<MentorProfileDto>> HandleAsync(Guid mentorId, CancellationToken cancellationToken)
    {
        var mentor = await mentorship.GetMentorAsync(mentorId, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;

        var mine = await MyMentor.CurrentIdsAsync(mentorship, currentStudent.Id, cancellationToken);
        return new MentorProfileDto(MentorDto.From(mentor, mine.Contains(mentor.Id)), await mentorship.CountCurrentStudentsAsync(mentor.Id, cancellationToken));
    }
}

/// <summary>FR-MEN-04: the student's mentor in each track, the one of the track in focus, and the history.</summary>
public sealed class GetMyMentorHandler(ICurrentStudent currentStudent, IMentorshipRepository mentorship, ILearningRepository learning, IStudentRepository students)
{
    public async Task<Result<MyMentorDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;
        return await MyMentor.LoadAsync(mentorship, student.Id, student.ActiveTrackId,
            await MyTracks.IdsAsync(learning, student.Id, cancellationToken), cancellationToken);
    }
}

/// <summary>
/// FR-MEN-03 with a mentor per track: the mentor must teach one of the student's tracks. Without a mentor in that track
/// the choice applies at once (MentorChosen is recorded); with one, it becomes a request the admin approves (review notes
/// of 25 Oct 2026). Choosing the current mentor of the track again is a conflict.
/// </summary>
public sealed class ChooseMentorHandler(
    ICurrentStudent currentStudent,
    IMentorshipRepository mentorship,
    ILearningRepository learning,
    IStudentRepository students,
    IUnitOfWork unitOfWork,
    Admin.AdminNotifier admins,
    TimeProvider clock)
{
    public async Task<Result<MyMentorDto>> HandleAsync(ChooseMentorRequest request, CancellationToken cancellationToken)
    {
        var mentor = await mentorship.GetMentorAsync(request.MentorId, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;
        // The track the mentor would guide the student in: the one in focus first (a mentor can teach several tracks).
        var myTracks = await MyTracks.IdsAsync(learning, student.Id, cancellationToken);
        var preferred = student.ActiveTrackId is { } focus ? myTracks.OrderByDescending(t => t == focus).ToList() : myTracks.ToList();
        if (mentor.FirstTaughtInOrder(preferred) is not { } taught) return MentorshipErrors.NotInYourTracks;
        mentor = mentor.ForTrack(taught);

        var open = (await mentorship.GetAssignmentsAsync(student.Id, cancellationToken)).FirstOrDefault(a => a.IsCurrent && a.TrackId == mentor.TrackId);
        if (open?.MentorId == mentor.Id) return MentorshipErrors.AlreadyYourMentor;

        var now = clock.GetUtcNow().UtcDateTime;
        if (open is null)
        {
            // No mentor in this track yet: the choice applies at once.
            mentorship.Add(new MentorAssignment(student.Id, mentor.Id, mentor.TrackId, now));
            mentorship.Add(new ActivityEvent(student.Id, student.SchoolId, ActivityType.MentorChosen, $"Chose {mentor.FullName} as mentor", mentor.Id, now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        else
        {
            // Changing the mentor is a request the admin decides on (review notes of 25 Oct 2026); a new one replaces the pending one.
            foreach (var old in await mentorship.GetPendingChangeRequestsAsync(student.Id, cancellationToken))
            {
                if (old.TrackId != mentor.TrackId) continue;
                (await mentorship.FindChangeRequestAsync(old.Id, cancellationToken))?.Replace(now);
            }
            mentorship.Add(new MentorChangeRequest(student.Id, mentor.TrackId, open.MentorId, mentor.Id, now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await admins.NotifyAsync(NotificationType.MentorChangeRequested, "/admin/approvals", student.User?.FullName,
                $"طلب طالب تغيير مرشده إلى {mentor.FullName}", $"A student asked to change their mentor to {mentor.FullName}", cancellationToken);
        }

        return await MyMentor.LoadAsync(mentorship, student.Id, student.ActiveTrackId,
            await MyTracks.IdsAsync(learning, student.Id, cancellationToken), cancellationToken);
    }
}

internal static class MyTracks
{
    public static async Task<IReadOnlyCollection<Guid>> IdsAsync(ILearningRepository learning, Guid studentId, CancellationToken cancellationToken) =>
        (await learning.GetActiveStudentTracksAsync(studentId, cancellationToken)).Select(t => t.TrackId).ToHashSet();
}

internal static class MyMentor
{
    public static async Task<IReadOnlySet<Guid>> CurrentIdsAsync(IMentorshipRepository mentorship, Guid studentId, CancellationToken cancellationToken) =>
        (await mentorship.GetAssignmentsAsync(studentId, cancellationToken)).Where(a => a.IsCurrent).Select(a => a.MentorId).ToHashSet();

    /// <param name="myTrackIds">The tracks the student learns: a mentor of another track (an old assignment) is history only.</param>
    public static async Task<MyMentorDto> LoadAsync(
        IMentorshipRepository mentorship, Guid studentId, Guid? focusTrackId, IReadOnlyCollection<Guid> myTrackIds, CancellationToken cancellationToken)
    {
        var assignments = await mentorship.GetAssignmentsAsync(studentId, cancellationToken);
        var history = new List<(MentorAssignmentDto Dto, Guid TrackId)>();
        foreach (var a in assignments)
        {
            var mentor = await mentorship.GetMentorAsync(a.MentorId, cancellationToken);
            if (mentor is not null) history.Add((new MentorAssignmentDto(MentorDto.From(mentor, a.IsCurrent), a.StartedUtc, a.EndedUtc), a.TrackId));
        }

        var current = history.Where(h => h.Dto.EndedUtc is null && myTrackIds.Contains(h.TrackId)).ToList();
        var focus = current.FirstOrDefault(h => h.TrackId == focusTrackId).Dto ?? current.FirstOrDefault().Dto;

        var pending = new List<PendingMentorRequestDto>();
        foreach (var r in await mentorship.GetPendingChangeRequestsAsync(studentId, cancellationToken))
        {
            var mentor = await mentorship.GetMentorAsync(r.RequestedMentorId, cancellationToken);
            if (mentor is not null) pending.Add(new PendingMentorRequestDto(r.Id, mentor.TrackCode, MentorDto.From(mentor, false), r.CreatedUtc));
        }
        return new MyMentorDto(focus, current.Select(h => h.Dto).ToList(), history.Select(h => h.Dto).ToList(), pending);
    }
}

public static class MentorshipErrors
{
    public static readonly Error MentorNotFound = new("MENTOR_NOT_FOUND", "We could not find this mentor.", ErrorType.NotFound);
    public static readonly Error TrackNotFound = new("TRACK_NOT_FOUND", "We could not find this track.", ErrorType.NotFound);
    public static readonly Error AlreadyYourMentor = new("ALREADY_YOUR_MENTOR", "This mentor is already your mentor.", ErrorType.Conflict);
    public static readonly Error SessionInvalid = new("SESSION_INVALID", "Choose the session type and a time.", ErrorType.Validation);
    public static readonly Error NotAMentorTime = new("NOT_A_MENTOR_TIME", "Choose one of the mentor's times in the next two weeks.", ErrorType.Validation);
    public static readonly Error TimeTaken = new("SESSION_TIME_TAKEN", "This time was just booked. Please choose another one.", ErrorType.Conflict);
    public static readonly Error YouAreBusy = new("YOU_HAVE_A_SESSION", "You already have a session at this time.", ErrorType.Conflict);
    public static readonly Error SessionNotFound = new("SESSION_NOT_FOUND", "We could not find this session.", ErrorType.NotFound);
    public static readonly Error SessionStarted = new("SESSION_STARTED", "This session has already started.", ErrorType.Conflict);
    public static readonly Error NotYourMentor = new("NOT_YOUR_MENTOR", "You can message only your own mentor.", ErrorType.Forbidden);
    public static readonly Error StudentNotFound = new("STUDENT_NOT_FOUND", "We could not find this student.", ErrorType.NotFound);
    public static readonly Error NotInYourTracks = new(
        "MENTOR_NOT_IN_YOUR_TRACKS", "This mentor teaches a track you are not learning. Start that track first.", ErrorType.Conflict);
}

/// <param name="IsMyMentor">The student's current mentor in this mentor's track.</param>
public sealed record MentorDto(
    Guid Id, string FullName, string Title, string TrackCode, string PhotoUrl, int YearsOfExperience, decimal Rating,
    IReadOnlyList<string> Languages, string Availability, string Bio, IReadOnlyList<string> Skills, bool IsMyMentor)
{
    public static MentorDto From(MentorInfo m, bool isMine) => new(m.Id, m.FullName, m.Title, m.TrackCode, m.PhotoUrl, m.YearsOfExperience,
        m.Rating, Split(m.Languages), m.Availability, m.Bio, Split(m.Skills), isMine);

    private static string[] Split(string list) => list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

/// <param name="MeetingLink">The mentor's own fixed meeting link; only on /monitor/me.</param>
/// <param name="MentoringLevel">The level of students the mentor prefers; only on /monitor/me.</param>
/// <param name="BookingWindowWeeks">How far ahead students can book; only on /monitor/me.</param>
/// <param name="TrackCodes">Every track the mentor teaches, their own first; only on /monitor/me.</param>
public sealed record MentorProfileDto(
    MentorDto Mentor, int CurrentStudents, string? MeetingLink = null, Domain.Enums.MentoringLevel? MentoringLevel = null, int? BookingWindowWeeks = null,
    IReadOnlyList<string>? TrackCodes = null)
{
    public Guid Id => Mentor.Id;
    public string Bio => Mentor.Bio;
}

/// <param name="Current">The mentor of the track in focus (or another current one), or null.</param>
/// <param name="Currents">The student's mentor in each track they learn.</param>
/// <param name="History">Every assignment, newest first.</param>
/// <param name="PendingRequests">Mentor changes the student asked for, waiting for the admin.</param>
public sealed record MyMentorDto(
    MentorAssignmentDto? Current,
    IReadOnlyList<MentorAssignmentDto> Currents,
    IReadOnlyList<MentorAssignmentDto> History,
    IReadOnlyList<PendingMentorRequestDto> PendingRequests);

public sealed record PendingMentorRequestDto(Guid Id, string TrackCode, MentorDto RequestedMentor, DateTime CreatedUtc);
public sealed record MentorAssignmentDto(MentorDto Mentor, DateTime StartedUtc, DateTime? EndedUtc);

public sealed record ChooseMentorRequest(Guid MentorId);
