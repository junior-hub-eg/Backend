using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;

namespace JuniorHub.Application.Mentorship;

public interface IMentorshipRepository
{
    /// <summary>Active mentors with their track code, optionally of one track, by rating then name.</summary>
    Task<IReadOnlyList<MentorInfo>> GetMentorsAsync(Guid? trackId, CancellationToken cancellationToken);

    Task<MentorInfo?> GetMentorAsync(Guid mentorId, CancellationToken cancellationToken);

    Task<int> CountCurrentStudentsAsync(Guid mentorId, CancellationToken cancellationToken);

    /// <summary>The student's assignments, newest first, tracked.</summary>
    Task<IReadOnlyList<MentorAssignment>> GetAssignmentsAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>The track id for a code (any case), or null.</summary>
    Task<Guid?> GetTrackIdAsync(string code, CancellationToken cancellationToken);

    void Add(MentorAssignment assignment);
    void Add(ActivityEvent activity);
}

public sealed record MentorInfo(
    Guid Id, string FullName, string Title, string TrackCode, string PhotoUrl, int YearsOfExperience, decimal Rating,
    string Languages, string Availability, string Bio, string Skills);

/// <summary>FR-MEN-01: active mentors of the track in focus by default, another track with ?track=, or all with ?all=true.</summary>
public sealed class GetMentorsHandler(ICurrentStudent currentStudent, IMentorshipRepository mentorship, IStudentRepository students)
{
    public async Task<Result<IReadOnlyList<MentorDto>>> HandleAsync(string? track, bool all, CancellationToken cancellationToken)
    {
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        Guid? trackId = null;
        if (!all && !string.IsNullOrWhiteSpace(track))
        {
            trackId = await mentorship.GetTrackIdAsync(track, cancellationToken);
            if (trackId is null) return MentorshipErrors.TrackNotFound;
        }
        else if (!all)
        {
            trackId = student.ActiveTrackId;
        }

        var current = (await mentorship.GetAssignmentsAsync(student.Id, cancellationToken)).FirstOrDefault(a => a.IsCurrent)?.MentorId;
        return (await mentorship.GetMentorsAsync(trackId, cancellationToken)).Select(m => MentorDto.From(m, m.Id == current)).ToList();
    }
}

/// <summary>FR-MEN-02: a mentor's profile with how many students they mentor now.</summary>
public sealed class GetMentorHandler(ICurrentStudent currentStudent, IMentorshipRepository mentorship)
{
    public async Task<Result<MentorProfileDto>> HandleAsync(Guid mentorId, CancellationToken cancellationToken)
    {
        var mentor = await mentorship.GetMentorAsync(mentorId, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;

        var current = (await mentorship.GetAssignmentsAsync(currentStudent.Id, cancellationToken)).FirstOrDefault(a => a.IsCurrent)?.MentorId;
        return new MentorProfileDto(MentorDto.From(mentor, mentor.Id == current), await mentorship.CountCurrentStudentsAsync(mentor.Id, cancellationToken));
    }
}

/// <summary>FR-MEN-04: the current mentor and the history of assignments.</summary>
public sealed class GetMyMentorHandler(ICurrentStudent currentStudent, IMentorshipRepository mentorship)
{
    public async Task<Result<MyMentorDto>> HandleAsync(CancellationToken cancellationToken) =>
        await MyMentor.LoadAsync(mentorship, currentStudent.Id, cancellationToken);
}

/// <summary>
/// FR-MEN-03 (BR-10): close the open assignment and open a new one in one transaction, and record MentorChosen.
/// Choosing the current mentor again is a conflict.
/// </summary>
public sealed class ChooseMentorHandler(
    ICurrentStudent currentStudent,
    IMentorshipRepository mentorship,
    IStudentRepository students,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<MyMentorDto>> HandleAsync(ChooseMentorRequest request, CancellationToken cancellationToken)
    {
        var mentor = await mentorship.GetMentorAsync(request.MentorId, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        var open = (await mentorship.GetAssignmentsAsync(student.Id, cancellationToken)).FirstOrDefault(a => a.IsCurrent);
        if (open?.MentorId == mentor.Id) return MentorshipErrors.AlreadyYourMentor;

        var now = clock.GetUtcNow().UtcDateTime;
        open?.End(now);
        mentorship.Add(new MentorAssignment(student.Id, mentor.Id, now));
        mentorship.Add(new ActivityEvent(student.Id, student.SchoolId, ActivityType.MentorChosen, $"Chose {mentor.FullName} as mentor", mentor.Id, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await MyMentor.LoadAsync(mentorship, student.Id, cancellationToken);
    }
}

internal static class MyMentor
{
    public static async Task<MyMentorDto> LoadAsync(IMentorshipRepository mentorship, Guid studentId, CancellationToken cancellationToken)
    {
        var assignments = await mentorship.GetAssignmentsAsync(studentId, cancellationToken);
        var history = new List<MentorAssignmentDto>();
        foreach (var a in assignments)
        {
            var mentor = await mentorship.GetMentorAsync(a.MentorId, cancellationToken);
            if (mentor is not null) history.Add(new MentorAssignmentDto(MentorDto.From(mentor, a.IsCurrent), a.StartedUtc, a.EndedUtc));
        }
        return new MyMentorDto(history.FirstOrDefault(h => h.EndedUtc is null), history);
    }
}

public static class MentorshipErrors
{
    public static readonly Error MentorNotFound = new("MENTOR_NOT_FOUND", "We could not find this mentor.", ErrorType.NotFound);
    public static readonly Error TrackNotFound = new("TRACK_NOT_FOUND", "We could not find this track.", ErrorType.NotFound);
    public static readonly Error AlreadyYourMentor = new("ALREADY_YOUR_MENTOR", "This mentor is already your mentor.", ErrorType.Conflict);
}

/// <param name="IsMyMentor">The student's current mentor.</param>
public sealed record MentorDto(
    Guid Id, string FullName, string Title, string TrackCode, string PhotoUrl, int YearsOfExperience, decimal Rating,
    IReadOnlyList<string> Languages, string Availability, string Bio, IReadOnlyList<string> Skills, bool IsMyMentor)
{
    internal static MentorDto From(MentorInfo m, bool isMine) => new(m.Id, m.FullName, m.Title, m.TrackCode, m.PhotoUrl, m.YearsOfExperience,
        m.Rating, Split(m.Languages), m.Availability, m.Bio, Split(m.Skills), isMine);

    private static string[] Split(string list) => list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed record MentorProfileDto(MentorDto Mentor, int CurrentStudents)
{
    public Guid Id => Mentor.Id;
    public string Bio => Mentor.Bio;
}

/// <param name="Current">The open assignment, or null.</param>
/// <param name="History">Every assignment, newest first.</param>
public sealed record MyMentorDto(MentorAssignmentDto? Current, IReadOnlyList<MentorAssignmentDto> History);
public sealed record MentorAssignmentDto(MentorDto Mentor, DateTime StartedUtc, DateTime? EndedUtc);

public sealed record ChooseMentorRequest(Guid MentorId);
