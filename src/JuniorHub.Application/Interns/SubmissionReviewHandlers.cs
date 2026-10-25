using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Interns;

/// <summary>
/// Review notes of 25 Oct 2026: the mentor reviews the squad submissions of the squads they monitor (review with
/// POST /monitor/squads/{id}/review); the admin only sees how each track is doing.
/// </summary>
public interface ISubmissionsReader
{
    Task<IReadOnlyList<MentorSubmissionRowDto>> GetForMonitorAsync(Guid mentorId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TrackSubmissionsDto>> GetByTrackAsync(CancellationToken cancellationToken);
}

/// <param name="Status">Submitted (squad still working), InReview (waiting for the mentor), Approved (project completed).</param>
public sealed record MentorSubmissionRowDto(
    Guid SquadId, string SquadName, string ProjectTitle, Guid StudentId, string Student, string? PhotoUrl, SquadRole Role,
    string Status, DateTime SubmittedUtc);

public sealed record MentorSubmissionsStatsDto(int Total, int Submitted, int InReview, int Approved);

public sealed record MentorSubmissionsDto(MentorSubmissionsStatsDto Stats, IReadOnlyList<MentorSubmissionRowDto> Rows);

/// <param name="Squads">Squads with a current member in the track's role.</param>
/// <param name="Submitted">Members of the role who submitted while their squad still works.</param>
/// <param name="InReview">Members of the role whose squad waits for the mentor's review.</param>
/// <param name="Approved">Members of the role whose project was approved.</param>
public sealed record TrackSubmissionsDto(string TrackCode, string TrackName, int Squads, int Submitted, int InReview, int Approved);

public sealed class GetMentorSubmissionsHandler(ICurrentMentor currentMentor, ISubmissionsReader submissions)
{
    public async Task<Result<MentorSubmissionsDto>> HandleAsync(string? status, CancellationToken cancellationToken)
    {
        var rows = await submissions.GetForMonitorAsync(currentMentor.Id, cancellationToken);
        var stats = new MentorSubmissionsStatsDto(rows.Count, rows.Count(r => r.Status == "Submitted"),
            rows.Count(r => r.Status == "InReview"), rows.Count(r => r.Status == "Approved"));
        var shown = string.IsNullOrWhiteSpace(status) ? rows : rows.Where(r => r.Status.Equals(status, StringComparison.OrdinalIgnoreCase)).ToList();
        return new MentorSubmissionsDto(stats, shown);
    }
}

public sealed class GetSubmissionsByTrackHandler(ISubmissionsReader submissions)
{
    public async Task<Result<IReadOnlyList<TrackSubmissionsDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await submissions.GetByTrackAsync(cancellationToken)).ToList();
}

/// <summary>The squad role of a track's students.</summary>
public static class SquadRoles
{
    public static SquadRole ForTrack(string trackCode) => LevelProgress.RoleFor(trackCode);
}
