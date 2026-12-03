using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;

namespace JuniorHub.Application.MentorArea;

/*
 * Decision of 3 Dec 2026: the mentor controls their own squads like the admin: the project and use cases, tasks,
 * sprints, project links and members. Creating or deleting a squad, choosing its mentor and moving a student to another
 * squad stay with the admin. The mentor's endpoints check the squad is theirs, then run the admin's handlers.
 */

/// <summary>Which squad a task, sprint, use case or project link belongs to.</summary>
public interface IMonitorSquadLookup
{
    Task<(bool Exists, Guid? MonitorId)> GetMonitorAsync(Guid squadId, CancellationToken cancellationToken);
    Task<Guid?> SquadOfTaskAsync(Guid taskId, CancellationToken cancellationToken);
    Task<Guid?> SquadOfSprintAsync(Guid sprintId, CancellationToken cancellationToken);
    Task<Guid?> SquadOfUseCaseAsync(Guid useCaseId, CancellationToken cancellationToken);
    Task<Guid?> SquadOfLinkAsync(Guid linkId, CancellationToken cancellationToken);
}

/// <summary>Null when the signed-in mentor monitors the squad; otherwise why not (404 or 403 NOT_YOUR_SQUAD).</summary>
public sealed class MonitorSquadGuard(ICurrentMentor currentMentor, IMonitorSquadLookup lookup)
{
    public async Task<Error?> CheckSquadAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var (exists, monitor) = await lookup.GetMonitorAsync(squadId, cancellationToken);
        if (!exists) return MentorAreaErrors.SquadNotFound;
        return monitor == currentMentor.Id ? null : MentorAreaErrors.NotYourSquad;
    }

    public Task<Error?> CheckTaskAsync(Guid taskId, CancellationToken cancellationToken) =>
        CheckAsync(lookup.SquadOfTaskAsync(taskId, cancellationToken), cancellationToken);

    public Task<Error?> CheckSprintAsync(Guid sprintId, CancellationToken cancellationToken) =>
        CheckAsync(lookup.SquadOfSprintAsync(sprintId, cancellationToken), cancellationToken);

    public Task<Error?> CheckUseCaseAsync(Guid useCaseId, CancellationToken cancellationToken) =>
        CheckAsync(lookup.SquadOfUseCaseAsync(useCaseId, cancellationToken), cancellationToken);

    public Task<Error?> CheckLinkAsync(Guid linkId, CancellationToken cancellationToken) =>
        CheckAsync(lookup.SquadOfLinkAsync(linkId, cancellationToken), cancellationToken);

    private async Task<Error?> CheckAsync(Task<Guid?> squadOf, CancellationToken cancellationToken) =>
        await squadOf is { } squadId ? await CheckSquadAsync(squadId, cancellationToken) : MentorAreaErrors.SquadNotFound;
}
