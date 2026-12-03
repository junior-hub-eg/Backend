using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Interns;
using JuniorHub.Application.Platform;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Admin;

/// <summary>
/// "Finish project" (decision of 3 Dec 2026), next to "Complete Sprint": when the squad is done early, the admin or the
/// squad's mentor ends the project instead of opening another sprint. It goes straight to review, without waiting for
/// each member to submit; the admin or the mentor then approves it, or requests changes (revision tasks land in the
/// sprint, which stays open until the project is approved).
/// </summary>
public sealed class FinishSquadProjectHandler(
    IAdminSquadsRepository squads, IUnitOfWork unitOfWork, NotificationService notifications, TimeProvider clock)
{
    public static readonly Error NotInProgress =
        new("PROJECT_NOT_IN_PROGRESS", "This project is already in review or completed.", ErrorType.Conflict);
    public static readonly Error NotStarted = new("PROJECT_NOT_STARTED", "This squad has not started its project yet.", ErrorType.Conflict);

    public async Task<Result<AdminSquadFullDto>> HandleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var squad = await squads.FindSquadAsync(squadId, cancellationToken);
        if (squad is null) return AdminErrors.SquadNotFound;
        if (squad.ProjectStatus != ProjectStatus.InProgress) return NotInProgress;
        if (squad.ProjectRevealedUtc is null || squad.Members.Count == 0) return NotStarted;

        var now = clock.GetUtcNow().UtcDateTime;
        squad.ProjectStatus = ProjectStatus.InReview;
        foreach (var member in squad.Members) member.SubmittedUtc ??= now;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var member in squad.Members)
            await notifications.SendAsync(member.StudentId, NotificationType.ProjectSubmitted, "/learner/internship", squad.Name,
                $"تم إنهاء مشروع {squad.ProjectTitle} وهو الآن قيد المراجعة.",
                $"{squad.ProjectTitle} was finished and is now in review.", cancellationToken);
        if (squad.MonitorId is { } monitorId)
            await notifications.SendAsync(monitorId, NotificationType.ProjectSubmitted, $"/mentor/reviews", squad.Name,
                $"مشروع {squad.ProjectTitle} لفريق {squad.Name} في انتظار مراجعتك.",
                $"{squad.ProjectTitle} of {squad.Name} is waiting for your review.", cancellationToken);
        return (await squads.GetSquadDetailAsync(squadId, cancellationToken))!;
    }
}
