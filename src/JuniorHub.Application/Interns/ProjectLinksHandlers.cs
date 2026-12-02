using System.Net.Mail;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Interns;

// ---------- The admin's project links (decisions of 2 Dec 2026) ----------

/// <param name="Kind">GitHub, Figma, LiveSite, Api, Demo, TestReport, Standup, Grooming or Other.</param>
public sealed record SquadLinkInput(Guid? StudentId, WorkLinkKind? Kind, string? Url);
public sealed record SaveProjectLinksRequest(List<SquadLinkInput>? Links);
public sealed record MarkLinkAccessRequest(bool? Granted);

/// <param name="Access">None, Pending, Invited, Granted, ReadOnly or Failed.</param>
public sealed record AdminLinkDto(Guid Id, string Kind, string Url, string Access, string? AccessNote, DateTime? AccessUpdatedUtc);

/// <param name="Current">Still in the squad (members leave it when the project is completed).</param>
public sealed record AdminMemberLinksDto(
    Guid StudentId, string FullName, string? PhotoUrl, string Role, bool Current, string? GithubUsername, string? FigmaEmail,
    IReadOnlyList<AdminLinkDto> Links);

public sealed record AdminSquadLinksDto(Guid SquadId, string SquadName, string ProjectStatus, IReadOnlyList<AdminMemberLinksDto> Members);

/// <summary>A member of the squad (now or before), with their accounts, for the admin's links page.</summary>
public sealed record SquadLinkPerson(Guid StudentId, string FullName, string? PhotoUrl, SquadRole Role, bool Current, string? GithubUsername, string? FigmaEmail);

public static class ProjectLinkErrors
{
    public static readonly Error LinksByAdmin = new(
        "LINKS_BY_ADMIN", "The admin adds the project's links. Add your GitHub and Figma accounts instead.", ErrorType.Forbidden);
    public static readonly Error AccessByInvite = new(
        "ACCESS_BY_INVITE", "GitHub access comes from the invite. Use Sync to send it again.", ErrorType.Conflict);
    public static readonly Error LinkNotFound = new("LINK_NOT_FOUND", "We could not find this link.", ErrorType.NotFound);
    public static readonly Error SquadNotFound = new("SQUAD_NOT_FOUND", "We could not find this squad.", ErrorType.NotFound);
    public static readonly Error NotAMember = new("NOT_A_SQUAD_MEMBER", "Choose a student of this squad.", ErrorType.Validation);
}

internal static class ProjectLinksView
{
    public static async Task<AdminSquadLinksDto> BuildAsync(IInternsRepository interns, Squad squad, CancellationToken cancellationToken)
    {
        var people = await interns.GetSquadLinkPeopleAsync(squad.Id, cancellationToken);
        var links = (await interns.GetWorkLinksAsync(squad.Id, cancellationToken)).ToLookup(l => l.StudentId);
        var shown = people.Where(p => p.Current || links[p.StudentId].Any()).ToList();
        return new AdminSquadLinksDto(squad.Id, squad.Name, squad.ProjectStatus.ToString(), shown.Select(p => new AdminMemberLinksDto(
            p.StudentId, p.FullName, p.PhotoUrl, p.Role.ToString(), p.Current, p.GithubUsername, p.FigmaEmail,
            links[p.StudentId].OrderBy(l => l.UpdatedUtc).ThenBy(l => l.Id)
                .Select(l => new AdminLinkDto(l.Id, l.Kind.ToString(), l.Url, l.Access.ToString(), l.AccessNote, l.AccessUpdatedUtc)).ToList())).ToList());
    }

    public static RepoPermission PermissionFor(Squad squad) =>
        squad.ProjectStatus == ProjectStatus.Completed ? RepoPermission.Read : RepoPermission.Write;
}

public sealed class GetProjectLinksHandler(IInternsRepository interns)
{
    public async Task<Result<AdminSquadLinksDto>> HandleAsync(Guid squadId, CancellationToken cancellationToken) =>
        await interns.GetSquadEntityAsync(squadId, cancellationToken) is { } squad
            ? await ProjectLinksView.BuildAsync(interns, squad, cancellationToken)
            : ProjectLinkErrors.SquadNotFound;
}

/// <summary>
/// The admin replaces the squad's links, each for one member. A GitHub link must be a repository; its member gets an
/// invite as soon as they gave their GitHub username. A link that stays (same member, kind and address) keeps its access.
/// </summary>
public sealed class SaveProjectLinksHandler(IInternsRepository interns, ProjectAccessSync access, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public const int MaxPerSquad = 60;

    public async Task<Result<AdminSquadLinksDto>> HandleAsync(Guid squadId, SaveProjectLinksRequest request, CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadEntityAsync(squadId, cancellationToken);
        if (squad is null) return ProjectLinkErrors.SquadNotFound;

        var input = (request.Links ?? []).Where(l => !string.IsNullOrWhiteSpace(l.Url)).ToList();
        var errors = new Dictionary<string, string[]>();
        if (input.Count > MaxPerSquad) errors["links"] = [$"Up to {MaxPerSquad} links."];
        foreach (var (link, i) in input.Select((l, i) => (l, i)))
        {
            var kind = link.Kind ?? WorkLinkKind.Other;
            if (kind == WorkLinkKind.GitHub ? !GitHubRepo.TryParse(link.Url, out _, out _) : !SquadWorkLink.IsValid(kind, link.Url))
                errors[$"links[{i}].url"] = [kind switch
                {
                    WorkLinkKind.GitHub => "Paste the repository's link (https://github.com/owner/repo).",
                    WorkLinkKind.Figma => "Paste a Figma link (https://www.figma.com/...).",
                    _ => "Paste a full link that starts with https://.",
                }];
        }
        if (errors.Count > 0) return Error.Validation(errors);
        var people = (await interns.GetSquadLinkPeopleAsync(squad.Id, cancellationToken)).Select(p => p.StudentId).ToHashSet();
        if (input.Any(l => l.StudentId is not { } id || !people.Contains(id))) return ProjectLinkErrors.NotAMember;

        var now = clock.GetUtcNow().UtcDateTime;
        var old = (await interns.GetWorkLinksAsync(squad.Id, cancellationToken)).ToList();
        var kept = new List<SquadWorkLink>();
        foreach (var (link, i) in input.Select((l, i) => (l, i)))
        {
            var kind = link.Kind ?? WorkLinkKind.Other;
            var same = old.FirstOrDefault(o => o.StudentId == link.StudentId && o.Kind == kind && o.Url == link.Url!.Trim());
            if (same is not null)
            {
                old.Remove(same);
                kept.Add(same);
                continue;
            }
            // One tick apart, so the links keep the order they were sent in.
            var added = new SquadWorkLink(squad.Id, link.StudentId!.Value, kind, link.Url!, now.AddTicks(i));
            interns.Add(added);
            kept.Add(added);
        }
        foreach (var gone in old) interns.Remove(gone);

        await access.SyncAsync(kept.Where(l => l.Access is not (LinkAccess.Granted or LinkAccess.ReadOnly)).ToList(),
            ProjectLinksView.PermissionFor(squad), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ProjectLinksView.BuildAsync(interns, squad, cancellationToken);
    }
}

/// <summary>Sends every GitHub invite of the squad again (after a failure, or once GitHub is connected).</summary>
public sealed class SyncProjectAccessHandler(IInternsRepository interns, ProjectAccessSync access, IUnitOfWork unitOfWork)
{
    public async Task<Result<AdminSquadLinksDto>> HandleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadEntityAsync(squadId, cancellationToken);
        if (squad is null) return ProjectLinkErrors.SquadNotFound;
        await access.SyncAsync(await interns.GetWorkLinksAsync(squad.Id, cancellationToken), ProjectLinksView.PermissionFor(squad), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ProjectLinksView.BuildAsync(interns, squad, cancellationToken);
    }
}

/// <summary>The admin shared the Figma file (or another link) by hand and marks it, or takes the mark back.</summary>
public sealed class MarkLinkAccessHandler(IInternsRepository interns, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AdminSquadLinksDto>> HandleAsync(Guid linkId, MarkLinkAccessRequest request, CancellationToken cancellationToken)
    {
        var link = await interns.FindWorkLinkAsync(linkId, cancellationToken);
        if (link is null) return ProjectLinkErrors.LinkNotFound;
        if (link.Kind == WorkLinkKind.GitHub) return ProjectLinkErrors.AccessByInvite;
        link.SetAccess(request.Granted == true ? LinkAccess.Granted : LinkAccess.None, null, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var squad = (await interns.GetSquadEntityAsync(link.SquadId, cancellationToken))!;
        return await ProjectLinksView.BuildAsync(interns, squad, cancellationToken);
    }
}

// ---------- The student's accounts ----------

/// <summary>Null keeps a value; an empty one removes it.</summary>
public sealed record SaveStudentAccountsRequest(string? GithubUsername, string? FigmaEmail);
public sealed record StudentAccountsDto(string? GithubUsername, string? FigmaEmail);

public sealed class GetStudentAccountsHandler(ICurrentStudent currentStudent, IStudentRepository students)
{
    public async Task<Result<StudentAccountsDto>> HandleAsync(CancellationToken cancellationToken) =>
        await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken) is { } student
            ? new StudentAccountsDto(student.GithubUsername, student.FigmaEmail)
            : InternsErrors.NoSquad;
}

/// <summary>
/// The student gives their GitHub username and Figma e-mail. A new GitHub username sends the invites of their squad's
/// repositories at once.
/// </summary>
public sealed class SaveStudentAccountsHandler(
    ICurrentStudent currentStudent, IStudentRepository students, IInternsRepository interns, ProjectAccessSync access, IUnitOfWork unitOfWork)
{
    public async Task<Result<StudentAccountsDto>> HandleAsync(SaveStudentAccountsRequest request, CancellationToken cancellationToken)
    {
        var github = request.GithubUsername?.Trim().TrimStart('@');
        var figma = request.FigmaEmail?.Trim();
        var errors = new Dictionary<string, string[]>();
        if (github is { Length: > 0 } && !Domain.People.Student.IsValidGithubUsername(github))
            errors["githubUsername"] = ["Write your GitHub username: letters, digits and hyphens, up to 39 characters."];
        if (figma is { Length: > 0 } && (figma.Length > Domain.People.Student.FigmaEmailMaxLength || !MailAddress.TryCreate(figma, out var mail) || mail.Address != figma))
            errors["figmaEmail"] = ["Write the e-mail of your Figma account."];
        if (errors.Count > 0) return Error.Validation(errors);

        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return InternsErrors.NoSquad;
        var newGithub = github is null ? student.GithubUsername : github.Length == 0 ? null : github;
        var newFigma = figma is null ? student.FigmaEmail : figma.Length == 0 ? null : figma;
        var githubChanged = !string.Equals(newGithub, student.GithubUsername, StringComparison.Ordinal);
        student.SetAccounts(newGithub, newFigma);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (githubChanged && newGithub is not null && await interns.GetSquadAsync(student.Id, cancellationToken) is { } squad
            && await interns.GetSquadEntityAsync(squad.Id, cancellationToken) is { } entity)
        {
            var mine = (await interns.GetWorkLinksAsync(squad.Id, cancellationToken)).Where(l => l.StudentId == student.Id).ToList();
            await access.SyncAsync(mine, ProjectLinksView.PermissionFor(entity), cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        return new StudentAccountsDto(student.GithubUsername, student.FigmaEmail);
    }
}
