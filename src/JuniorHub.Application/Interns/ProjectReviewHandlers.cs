using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Learning;
using JuniorHub.Application.Mentorship;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using Microsoft.Extensions.Options;

namespace JuniorHub.Application.Interns;

/*
 * Decision of 21 Oct 2026: a project is done when every member submitted their work (their links shared and their
 * tasks Done) and the squad's monitor approved it. The monitor can also send it back with what to change.
 */

internal static class ProjectViews
{
    public static async Task<ProjectStatusDto> StatusAsync(IInternsRepository interns, SquadInfo squad, Guid? me, CancellationToken cancellationToken)
    {
        var reviews = await interns.GetReviewsAsync(squad.Id, cancellationToken);
        return new ProjectStatusDto(squad.Id, squad.Name, squad.ProjectTitle, squad.Level.ToString(), squad.ProjectStatus.ToString(),
            squad.Members.Count(m => m.SubmittedUtc is not null), squad.Members.Count,
            me is { } id ? squad.Members.FirstOrDefault(m => m.StudentId == id)?.SubmittedUtc : null,
            reviews.Select(r => new ReviewDto(r.Decision.ToString(), r.Feedback, r.MonitorName, r.CreatedUtc)).ToList());
    }
}

/// <summary>The student's project: its status, who submitted, and the monitor's reviews.</summary>
public sealed class GetProjectStatusHandler(ICurrentStudent currentStudent, IInternsRepository interns)
{
    public async Task<Result<ProjectStatusDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        if (!squad.IsProjectRevealed) return InternsErrors.ProjectNotReady;
        return await ProjectViews.StatusAsync(interns, squad, currentStudent.Id, cancellationToken);
    }
}

/// <summary>
/// "I submitted my work": the student shared at least one link and every task they own in the sprint is Done. When the
/// last member submits, the project goes to the monitor (InReview).
/// </summary>
public sealed class SubmitWorkHandler(
    ICurrentStudent currentStudent, IInternsRepository interns, IStudentRepository students, IUnitOfWork unitOfWork, TimeProvider clock,
    MentorArea.SquadSubmittedNotifier? monitorNotifier = null)
{
    public async Task<Result<ProjectStatusDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var info = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (info is null) return InternsErrors.NoSquad;
        if (!info.IsProjectRevealed) return InternsErrors.ProjectNotReady;
        var squad = (await interns.GetSquadEntityAsync(info.Id, cancellationToken))!;
        if (squad.ProjectStatus != ProjectStatus.InProgress) return InternsErrors.ProjectNotInProgress;

        // Since 2 Dec 2026 the admin writes the project's links, so they no longer block a submit.
        var sprint = await interns.GetActiveSprintAsync(squad.Id, cancellationToken);
        var mine = sprint?.Tasks.Where(t => t.AssigneeStudentId == currentStudent.Id).ToList() ?? [];
        // A task locked as late (2 Dec 2026) counts as late and does not hold the submit back.
        var lateAt = clock.GetUtcNow().UtcDateTime;
        if (mine.Count == 0 || mine.Any(t => t.Status != SquadTaskStatus.Done && !t.IsLate(lateAt))) return InternsErrors.SubmitTasksOpen;
        // Phase E (3 Dec 2026): the squad's demo video comes first.
        if (squad.DemoVideoUrl is null) return SubmissionErrors.DemoMissing;

        var now = clock.GetUtcNow().UtcDateTime;
        var members = await interns.GetCurrentMembersAsync(squad.Id, cancellationToken);
        members.Single(m => m.StudentId == currentStudent.Id).SubmittedUtc ??= now;
        if (members.All(m => m.SubmittedUtc is not null)) squad.ProjectStatus = ProjectStatus.InReview;

        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        interns.AddActivity(new ActivityEvent(currentStudent.Id, student?.SchoolId, ActivityType.ProjectSubmitted,
            $"Submitted their work on {squad.ProjectTitle}", squad.Id, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (squad.ProjectStatus == ProjectStatus.InReview && squad.MonitorId is { } monitor && monitorNotifier is not null)
            await monitorNotifier.NotifyAsync(monitor, squad.Id, squad.Name, cancellationToken);

        return await ProjectViews.StatusAsync(interns, (await interns.GetSquadByIdAsync(squad.Id, cancellationToken))!, currentStudent.Id, cancellationToken);
    }
}

/// <summary>Takes the student's submission back while the squad is still working (to add or fix something).</summary>
public sealed class WithdrawSubmissionHandler(ICurrentStudent currentStudent, IInternsRepository interns, IUnitOfWork unitOfWork)
{
    public async Task<Result<ProjectStatusDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var info = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (info is null) return InternsErrors.NoSquad;
        if (!info.IsProjectRevealed) return InternsErrors.ProjectNotReady;
        var squad = (await interns.GetSquadEntityAsync(info.Id, cancellationToken))!;
        if (squad.ProjectStatus != ProjectStatus.InProgress) return InternsErrors.ProjectNotInProgress;

        (await interns.GetCurrentMembersAsync(squad.Id, cancellationToken)).Single(m => m.StudentId == currentStudent.Id).SubmittedUtc = null;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ProjectViews.StatusAsync(interns, (await interns.GetSquadByIdAsync(squad.Id, cancellationToken))!, currentStudent.Id, cancellationToken);
    }
}

/// <summary>The squads the signed-in mentor monitors, in review first.</summary>
public sealed class GetMonitoredSquadsHandler(ICurrentMentor currentMentor, IInternsRepository interns)
{
    public async Task<Result<IReadOnlyList<ProjectStatusDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var list = new List<ProjectStatusDto>();
        foreach (var id in await interns.GetMonitoredSquadIdsAsync(currentMentor.Id, cancellationToken))
            if (await interns.GetSquadByIdAsync(id, cancellationToken) is { } squad)
                list.Add(await ProjectViews.StatusAsync(interns, squad, null, cancellationToken));
        return list;
    }
}

/// <summary>One monitored squad: the project, each member's links, tasks and submission, and the reviews.</summary>
public sealed class GetMonitoredSquadHandler(ICurrentMentor currentMentor, IInternsRepository interns)
{
    public async Task<Result<MonitoredSquadDto>> HandleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadByIdAsync(squadId, cancellationToken);
        if (squad is null || squad.Monitor?.Id != currentMentor.Id) return InternsErrors.NotYourSquad;

        var links = (await interns.GetWorkLinksAsync(squad.Id, cancellationToken)).ToLookup(l => l.StudentId);
        var tasks = (await interns.GetActiveSprintAsync(squad.Id, cancellationToken))?.Tasks.ToLookup(t => t.AssigneeStudentId);
        var project = await ProjectViews.StatusAsync(interns, squad, null, cancellationToken);
        return new MonitoredSquadDto(project, squad.ProjectDescription, squad.Members.Select(m => new MonitoredMemberDto(
            m.StudentId, m.FullName, m.PhotoUrl, m.Role.ToString(), m.SubmittedUtc,
            links[m.StudentId].OrderBy(l => l.UpdatedUtc).Select(l => new WorkLinkDto(l.Kind.ToString(), l.Url)).ToList(),
            tasks?[m.StudentId].Select(t => new MonitoredTaskDto(t.Title, t.Status.ToString(), t.StoryPoints)).ToList() ?? [])).ToList());
    }
}

/// <summary>
/// The monitor's review of a submitted project. Approved: the project is completed, the sprint closed, and each
/// member leaves the squad (keeping it as a past project), moves up a level in their track and gets XP once. Changes
/// requested: the project goes back to the squad with the feedback, and everyone submits again.
/// </summary>
public sealed class ReviewProjectHandler(
    ICurrentMentor currentMentor,
    IInternsRepository interns,
    ILearningRepository learning,
    IStudentRepository students,
    IUnitOfWork unitOfWork,
    IXpRules xpRules,
    TimeProvider clock,
    Certificates.TrackCertificateScanner? certificates = null,
    ProjectAccessSync? access = null)
{
    public const string RevisionPrefix = "Changes requested: ";
    private const int RevisionTitleMaxLength = 150;
    public const int RevisionDays = 3;
    private const int RevisionDescriptionMaxLength = 1000;

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";

    /// <param name="round">The review round (the mentor area's review sheet); by default the next one.</param>
    /// <param name="averageScore">The average of the students' scores of the round, when they were scored.</param>
    /// <param name="submittedUtc">When the last member submitted; by default read from the members.</param>
    public async Task<Result<ProjectStatusDto>> HandleAsync(
        Guid squadId, ReviewProjectRequest request, CancellationToken cancellationToken, int? round = null, decimal? averageScore = null,
        DateTime? submittedUtc = null, bool asAdmin = false)
    {
        var info = await interns.GetSquadByIdAsync(squadId, cancellationToken);
        if (info is null || (!asAdmin && info.Monitor?.Id != currentMentor.Id)) return InternsErrors.NotYourSquad;
        // 3 Dec 2026: the admin may decide too; the review stays the squad's mentor's round.
        if ((asAdmin ? info.Monitor?.Id : currentMentor.Id) is not { } reviewerId) return InternsErrors.NoMonitorToReview;
        if (request.Decision is not { } decision) return InternsErrors.ReviewInvalid;
        var feedback = request.Feedback?.Trim() ?? "";
        if (feedback.Length is 0 or > SquadReview.FeedbackMaxLength) return InternsErrors.ReviewInvalid;
        var squad = (await interns.GetSquadEntityAsync(squadId, cancellationToken))!;
        if (squad.ProjectStatus != ProjectStatus.InReview) return InternsErrors.ProjectNotInReview;

        var now = clock.GetUtcNow().UtcDateTime;
        var members = await interns.GetCurrentMembersAsync(squad.Id, cancellationToken);
        interns.Add(new SquadReview(squad.Id, reviewerId, decision, feedback, now)
        {
            Round = round ?? (await interns.GetReviewsAsync(squad.Id, cancellationToken)).Count + 1,
            AverageScore = averageScore,
            SubmittedUtc = submittedUtc ?? members.Max(m => m.SubmittedUtc),
        });

        if (decision == ReviewDecision.ChangesRequested)
        {
            squad.ProjectStatus = ProjectStatus.InProgress;
            foreach (var m in members) m.SubmittedUtc = null;

            // Decision of 1 Dec 2026: each member gets a revision task with the feedback, which must be Done before
            // they submit again (submitting needs every own task Done).
            if (await interns.GetActiveSprintEntityAsync(squad.Id, cancellationToken) is { } active)
            {
                var (_, total) = await interns.CountTasksAsync(active.Id, cancellationToken);
                foreach (var (m, i) in members.Select((m, i) => (m, i)))
                    interns.Add(new SquadTask
                    {
                        SprintId = active.Id,
                        AssigneeStudentId = m.StudentId,
                        Title = Truncate(RevisionPrefix + feedback, RevisionTitleMaxLength),
                        Description = Truncate(feedback, RevisionDescriptionMaxLength),
                        StoryPoints = 1,
                        // Decision of 2 Dec 2026: the revision task is due in three days.
                        DueUtc = SquadTask.EndOfDay(DateOnly.FromDateTime(now).AddDays(RevisionDays)),
                        SortOrder = total + i + 1,
                        UpdatedUtc = now,
                    });
            }
        }
        else
        {
            squad.ProjectStatus = ProjectStatus.Completed;
            squad.CompletedUtc = now;
            if (await interns.GetActiveSprintEntityAsync(squad.Id, cancellationToken) is { } sprint) sprint.Status = SprintStatus.Closed;

            var trackIds = (await learning.GetTracksAsync(cancellationToken)).ToDictionary(t => t.Code, t => t.Id);
            foreach (var member in members)
            {
                member.LeftUtc = now;
                var student = await students.GetWithUserAndSchoolAsync(member.StudentId, cancellationToken);
                if (student is null) continue;

                var trackId = trackIds.GetValueOrDefault(member.Role.ToString().ToUpperInvariant());
                (await learning.GetActiveStudentTracksAsync(student.Id, cancellationToken)).FirstOrDefault(t => t.TrackId == trackId)?.LevelUp();
                if (!await interns.HasXpAsync(student.Id, XpReason.ProjectCompleted, squad.Id, cancellationToken)
                    && await xpRules.PointsAsync(student.Id, XpReason.ProjectCompleted, cancellationToken) is > 0 and var projectXp)
                    interns.AddXp(student.AwardXp(XpReason.ProjectCompleted, squad.Id, projectXp, now));
                interns.AddActivity(new ActivityEvent(student.Id, student.SchoolId, ActivityType.ProjectCompleted,
                    $"Completed the project {squad.ProjectTitle}", squad.Id, now));
            }
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        // Decision of 2 Dec 2026: after the project the students keep read-only access to its repositories.
        if (decision == ReviewDecision.Approved && access is not null)
        {
            await access.SyncAsync(await interns.GetWorkLinksAsync(squad.Id, cancellationToken), RepoPermission.Read, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        // An approved project makes a capstone certificate wait for the admin's approval, for each member.
        if (decision == ReviewDecision.Approved && certificates is not null)
            foreach (var member in members) await certificates.TryScanAsync(member.StudentId, cancellationToken);

        return await ProjectViews.StatusAsync(interns, (await interns.GetSquadByIdAsync(squad.Id, cancellationToken))!, null, cancellationToken);
    }
}

/// <param name="Decision">Approved or ChangesRequested.</param>
public sealed record ReviewProjectRequest(ReviewDecision? Decision, string? Feedback);

/// <param name="Status">InProgress, InReview or Completed.</param>
/// <param name="MySubmittedUtc">When the signed-in student submitted, or null.</param>
/// <param name="Reviews">The monitor's reviews, newest first.</param>
public sealed record ProjectStatusDto(
    Guid SquadId, string SquadName, string ProjectTitle, string Level, string Status, int Submitted, int Members,
    DateTime? MySubmittedUtc, IReadOnlyList<ReviewDto> Reviews);

/// <param name="Decision">Approved or ChangesRequested.</param>
public sealed record ReviewDto(string Decision, string Feedback, string MonitorName, DateTime CreatedUtc);

public sealed record MonitoredSquadDto(ProjectStatusDto Project, string ProjectDescription, IReadOnlyList<MonitoredMemberDto> Members);

public sealed record MonitoredMemberDto(
    Guid StudentId, string FullName, string? PhotoUrl, string Role, DateTime? SubmittedUtc, IReadOnlyList<WorkLinkDto> Links,
    IReadOnlyList<MonitoredTaskDto> Tasks);

public sealed record MonitoredTaskDto(string Title, string Status, int StoryPoints);

/// <summary>
/// 3 Dec 2026: the admin approves a submitted project, or sends it back with changes, as the squad's mentor does. The
/// students and the mentor are told the admin decided.
/// </summary>
public sealed class AdminReviewProjectHandler(ReviewProjectHandler review, IInternsRepository interns, Platform.NotificationService notifications)
{
    public async Task<Result<ProjectStatusDto>> HandleAsync(Guid squadId, ReviewProjectRequest request, CancellationToken cancellationToken)
    {
        var info = await interns.GetSquadByIdAsync(squadId, cancellationToken);
        if (info is null) return InternsErrors.NotYourSquad;
        var members = info.Members.Select(m => m.StudentId).ToList();
        var result = await review.HandleAsync(squadId, request, cancellationToken, asAdmin: true);
        if (!result.IsSuccess) return result;

        var approved = request.Decision == ReviewDecision.Approved;
        foreach (var studentId in members)
            await notifications.SendAsync(studentId, NotificationType.ProjectReviewed, "/learner/internship", info.Name,
                approved ? $"الأدمن وافق على مشروع {info.ProjectTitle}." : $"الأدمن طلب تعديلات على مشروع {info.ProjectTitle}.",
                approved ? $"The admin approved {info.ProjectTitle}." : $"The admin asked for changes to {info.ProjectTitle}.", cancellationToken);
        if (info.Monitor?.Id is { } monitorId)
            await notifications.SendAsync(monitorId, NotificationType.ProjectReviewed, $"/mentor/squads/{squadId}", info.Name,
                approved ? $"الأدمن وافق على مشروع {info.ProjectTitle} لفريق {info.Name}." : $"الأدمن طلب تعديلات على مشروع {info.ProjectTitle} لفريق {info.Name}.",
                approved ? $"The admin approved {info.ProjectTitle} of {info.Name}." : $"The admin asked for changes to {info.ProjectTitle} of {info.Name}.",
                cancellationToken);
        return result;
    }
}
