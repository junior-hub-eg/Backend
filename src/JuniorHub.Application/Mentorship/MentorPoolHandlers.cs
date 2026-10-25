using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Platform;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;

namespace JuniorHub.Application.Mentorship;

/// <summary>
/// Students who learn a track but have no mentor in it (review notes of 25 Oct 2026): the admin sees them all, a mentor
/// sees those of their track and can take them on, for example right after signing up.
/// </summary>
public interface IMentorPoolRepository
{
    /// <summary>Oldest first. <paramref name="trackIds"/> null: every track.</summary>
    Task<IReadOnlyList<UnassignedStudentDto>> GetUnassignedAsync(IReadOnlyCollection<Guid>? trackIds, int limit, CancellationToken cancellationToken);
}

/// <param name="SinceUtc">When the student started the track.</param>
public sealed record UnassignedStudentDto(
    Guid StudentId, string FullName, string? PhotoUrl, Gender? Gender, Guid TrackId, string TrackCode, string TrackName, TrackLevel Level, DateTime SinceUtc);

public static class MentorPoolErrors
{
    public static readonly Error StudentNotInTrack = new(
        "STUDENT_NOT_IN_YOUR_TRACK", "This student is not learning your track.", ErrorType.NotFound);
    public static readonly Error StudentHasMentor = new(
        "STUDENT_HAS_MENTOR", "This student already has a mentor in your track.", ErrorType.Conflict);
    public static readonly Error MentorNotActive = new(
        "MENTOR_NOT_ACTIVE", "Your mentor account is not active.", ErrorType.Forbidden);
}

/// <summary>GET /admin/students/without-mentor.</summary>
public sealed class GetStudentsWithoutMentorHandler(IMentorPoolRepository pool)
{
    public const int MaxRows = 500;

    public async Task<Result<IReadOnlyList<UnassignedStudentDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await pool.GetUnassignedAsync(null, MaxRows, cancellationToken)).ToList();
}

/// <summary>GET /monitor/unassigned-students: the students of the mentor's track without a mentor.</summary>
public sealed class GetUnassignedForMentorHandler(ICurrentMentor currentMentor, IMentorshipRepository mentorship, IMentorPoolRepository pool)
{
    public async Task<Result<IReadOnlyList<UnassignedStudentDto>>> HandleAsync(int? limit, CancellationToken cancellationToken)
    {
        var mentor = await mentorship.GetMentorAsync(currentMentor.Id, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;
        var take = Math.Clamp(limit ?? 50, 1, 200);
        return (await pool.GetUnassignedAsync(mentor.AllTracks.Select(t => t.TrackId).ToList(), take, cancellationToken)).ToList();
    }
}

/// <summary>POST /monitor/unassigned-students/{id}/claim: the mentor becomes the student's mentor in their track.</summary>
public sealed class ClaimStudentHandler(
    ICurrentMentor currentMentor,
    IMonitorDashboardRepository monitor,
    IMentorshipRepository mentorship,
    IMentorPoolRepository pool,
    IStudentRepository students,
    IUnitOfWork unitOfWork,
    NotificationService notifications,
    TimeProvider clock)
{
    public async Task<Result<UnassignedStudentDto>> HandleAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var mentor = await monitor.GetMentorTrackedAsync(currentMentor.Id, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;
        if (!mentor.IsActive) return MentorPoolErrors.MentorNotActive;
        var trackIds = ((await mentorship.GetMentorAsync(mentor.Id, cancellationToken))?.AllTracks.Select(t => t.TrackId) ?? [mentor.TrackId]).ToList();

        var row = (await pool.GetUnassignedAsync(trackIds, GetStudentsWithoutMentorHandler.MaxRows, cancellationToken))
            .FirstOrDefault(s => s.StudentId == studentId);
        if (row is null)
        {
            var hasMentor = (await mentorship.GetAssignmentsAsync(studentId, cancellationToken)).Any(a => a.IsCurrent && trackIds.Contains(a.TrackId));
            return hasMentor ? MentorPoolErrors.StudentHasMentor : MentorPoolErrors.StudentNotInTrack;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var student = await students.GetWithUserAndSchoolAsync(studentId, cancellationToken);
        mentorship.Add(new MentorAssignment(studentId, mentor.Id, row.TrackId, now));
        mentorship.Add(new ActivityEvent(studentId, student?.SchoolId, ActivityType.MentorChosen, $"Matched with {mentor.FullName} as mentor", mentor.Id, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notifications.SendAsync(studentId, NotificationType.MentorAssigned, "/learner/mentorship", mentor.FullName,
            $"{mentor.FullName} أصبح مرشدك", $"{mentor.FullName} is now your mentor", cancellationToken);
        return row;
    }
}
