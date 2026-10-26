using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Admin;

// The project catalog (27 Oct 2026): projects live apart from the squads. The admin writes each one in full on the
// Projects page (name, description, logo, level, team by role and duration); a new squad of the level gets one at random.

internal static class AdminProjectErrors
{
    public static readonly Error NotFound = new("PROJECT_NOT_FOUND", "We could not find this project.", ErrorType.NotFound);

    public static readonly Error InUse = new(
        "PROJECT_IN_USE", "A squad is building this project, so its level and team cannot change until it is done.", ErrorType.Conflict);

    public static readonly Error HasSquads = new(
        "PROJECT_HAS_SQUADS", "Squads have worked on this project, so it cannot be deleted.", ErrorType.Conflict);
}

/// <param name="Seats">The team by role, for example "Frontend:2,Backend:1"; TeamSize is their sum.</param>
/// <param name="Squads">Every squad that got the project; ActiveSquads are still building it.</param>
/// <param name="Links">The links prepared for its squads: chat, meeting, Figma, ...</param>
public sealed record AdminProjectDto(
    Guid Id, string Title, string Description, string? LogoUrl, TrackLevel Level, string Seats, int TeamSize, int DurationWeeks,
    int Squads, int ActiveSquads, DateTime CreatedUtc, IReadOnlyList<ProjectLinkDto> Links, ProjectBriefFields Brief,
    IReadOnlyList<RequiredLinksDto> RequiredLinks)
{
    public static AdminProjectDto From(ProjectRow row)
    {
        var p = row.Project;
        return new(
            p.Id, p.Title, p.Description, p.LogoUrl, p.Level, p.Seats, p.TeamSize, p.DurationWeeks, row.Squads, row.ActiveSquads,
            p.CreatedUtc, ProjectLinkDto.From(p.Links),
            new ProjectBriefFields(p.Problem, p.Goals, p.TargetUsers, p.UseCases, p.Requirements, p.Deliverables, p.AcceptanceCriteria),
            Squad.ParseSeats(p.Seats).Keys.Select(role => new RequiredLinksDto(role, p.RequiredLinksFor(role))).ToList());
    }
}

/// <summary>The PRD of a project (27 Oct 2026); the list fields have one item per line.</summary>
/// <param name="Problem">The problem it solves and what it is.</param>
/// <param name="Requirements">User stories, for example "As a student I can post a lost item".</param>
public sealed record ProjectBriefFields(
    string? Problem, string? Goals, string? TargetUsers, string? UseCases, string? Requirements, string? Deliverables,
    string? AcceptanceCriteria);

/// <summary>The links a member of the role submits: Figma, GitHub, LiveSite, Api, Demo, TestReport or Other.</summary>
public sealed record RequiredLinksDto(SquadRole Role, IReadOnlyList<WorkLinkKind> Kinds);

/// <param name="LogoUrl">A link, a site path or a data:image URL (PNG, JPEG, WebP or GIF); empty for none.</param>
/// <param name="Links">Every link of the project, in order; they replace the ones it had.</param>
/// <param name="Brief">The PRD sections; null leaves them empty.</param>
/// <param name="RequiredLinks">The links each role submits; a role left out submits its usual links.</param>
public sealed record SaveProjectRequest(
    string? Title, string? Description, string? LogoUrl, TrackLevel Level, string? Seats, int DurationWeeks,
    IReadOnlyList<ProjectLinkInput>? Links = null, ProjectBriefFields? Brief = null, IReadOnlyList<RequiredLinksDto>? RequiredLinks = null);

/// <param name="Kind">Chat, Meeting, Figma, GitHub, Drive, Docs or Other (the default).</param>
public sealed record ProjectLinkInput(ProjectLinkKind? Kind, string? Label, string? Url);

public sealed class SaveProjectRequestValidator : AbstractValidator<SaveProjectRequest>
{
    public const int MaxTeamSize = 30;
    public const int MaxDurationWeeks = 52;

    private static readonly string[] ImageTypes = ["png", "jpeg", "webp", "gif"];

    public SaveProjectRequestValidator()
    {
        RuleFor(x => x.Title).Must(v => v?.Trim().Length is > 0 and <= Project.TitleMaxLength)
            .WithMessage($"Use 1 to {Project.TitleMaxLength} characters.");
        RuleFor(x => x.Description).Must(v => v?.Trim().Length is > 0 and <= Project.DescriptionMaxLength)
            .WithMessage($"Use 1 to {Project.DescriptionMaxLength} characters.");
        RuleFor(x => x.Level).IsInEnum();
        RuleFor(x => x.Seats)
            .Must(v => !string.IsNullOrWhiteSpace(v) && AdminSquadSeats.IsValid(v)).WithMessage("Use a format such as Frontend:2,Backend:1.");
        RuleFor(x => x.Seats)
            .Must(v => AdminSquadSeats.Parse(AdminSquadSeats.Normalize(v)).Values.Sum() <= MaxTeamSize)
            .When(x => AdminSquadSeats.IsValid(x.Seats))
            .WithMessage($"A team has at most {MaxTeamSize} students.");
        RuleFor(x => x.DurationWeeks).InclusiveBetween(1, MaxDurationWeeks).WithMessage($"Use 1 to {MaxDurationWeeks} weeks.");
        RuleFor(x => x.LogoUrl).Must(IsLogo).WithMessage("Use an image link or a PNG, JPEG, WebP or GIF of up to 100 KB.");
        RuleFor(x => x.Brief!.Problem).MaximumLength(Project.TextMaxLength).When(x => x.Brief is not null);
        RuleFor(x => x.Brief!.Goals).MaximumLength(Project.TextMaxLength).When(x => x.Brief is not null);
        RuleFor(x => x.Brief!.TargetUsers).MaximumLength(Project.TextMaxLength).When(x => x.Brief is not null);
        RuleFor(x => x.Brief!.UseCases).MaximumLength(Project.ListMaxLength).When(x => x.Brief is not null);
        RuleFor(x => x.Brief!.Requirements).MaximumLength(Project.ListMaxLength).When(x => x.Brief is not null);
        RuleFor(x => x.Brief!.Deliverables).MaximumLength(Project.TextMaxLength).When(x => x.Brief is not null);
        RuleFor(x => x.Brief!.AcceptanceCriteria).MaximumLength(Project.TextMaxLength).When(x => x.Brief is not null);
        RuleForEach(x => x.RequiredLinks).ChildRules(link =>
        {
            link.RuleFor(l => l.Role).IsInEnum();
            link.RuleForEach(l => l.Kinds).IsInEnum();
        });
        RuleFor(x => x.Links).Must(l => l is null || l.Count <= ProjectLink.MaxPerProject)
            .WithMessage($"A project has at most {ProjectLink.MaxPerProject} links.");
        RuleForEach(x => x.Links).ChildRules(link =>
        {
            link.RuleFor(l => l.Kind).IsInEnum().When(l => l.Kind is not null);
            link.RuleFor(l => l.Label).Must(v => (v?.Trim().Length ?? 0) <= ProjectLink.LabelMaxLength)
                .WithMessage($"Use up to {ProjectLink.LabelMaxLength} characters.");
            link.RuleFor(l => l.Url).Must((l, url) => ProjectLink.IsValid(l.Kind ?? ProjectLinkKind.Other, url))
                .WithMessage("Use an https link; Figma and GitHub links are on figma.com and github.com.");
        });
    }

    public static bool IsLogo(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        var logo = value.Trim();
        if (logo.Length > Project.LogoMaxLength) return false;
        if (logo.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
            return ImageTypes.Any(t => logo.StartsWith($"data:image/{t};base64,", StringComparison.OrdinalIgnoreCase));
        if (logo.StartsWith('/') && !logo.StartsWith("//")) return true;
        return Uri.TryCreate(logo, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http";
    }
}

public sealed class GetAdminProjectsHandler(IProjectsRepository projects)
{
    public async Task<Result<IReadOnlyList<AdminProjectDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await projects.GetAllAsync(cancellationToken)).Select(AdminProjectDto.From).ToList();
}

public sealed class GetAdminProjectHandler(IProjectsRepository projects)
{
    public async Task<Result<AdminProjectDto>> HandleAsync(Guid id, CancellationToken cancellationToken) =>
        await projects.GetAsync(id, cancellationToken) is { } row ? AdminProjectDto.From(row) : AdminProjectErrors.NotFound;
}

public sealed class CreateAdminProjectHandler(
    IValidator<SaveProjectRequest> validator, IProjectsRepository projects, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AdminProjectDto>> HandleAsync(SaveProjectRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;

        var project = new Project
        {
            Title = request.Title!.Trim(),
            Description = request.Description!.Trim(),
            LogoUrl = string.IsNullOrWhiteSpace(request.LogoUrl) ? null : request.LogoUrl.Trim(),
            Level = request.Level,
            Seats = AdminSquadSeats.Normalize(request.Seats),
            DurationWeeks = request.DurationWeeks,
            CreatedUtc = clock.GetUtcNow().UtcDateTime,
        };
        ProjectLinks.Set(project, request.Links);
        ProjectBrief.Set(project, request);
        projects.Add(project);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return AdminProjectDto.From(new ProjectRow(project, 0, 0));
    }
}

/// <summary>
/// Edits a project. Its squads still in progress get the new title and description; the level and team stay while one of
/// them builds it, since its members were matched to them. Completed squads keep the project as they built it.
/// </summary>
public sealed class UpdateAdminProjectHandler(IValidator<SaveProjectRequest> validator, IProjectsRepository projects, IUnitOfWork unitOfWork)
{
    public async Task<Result<AdminProjectDto>> HandleAsync(Guid id, SaveProjectRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var project = await projects.FindAsync(id, cancellationToken);
        if (project is null) return AdminProjectErrors.NotFound;

        var seats = AdminSquadSeats.Normalize(request.Seats);
        var active = await projects.GetActiveSquadsAsync(id, cancellationToken);
        if (active.Count > 0 && (project.Level != request.Level || project.Seats != seats)) return AdminProjectErrors.InUse;

        project.Title = request.Title!.Trim();
        project.Description = request.Description!.Trim();
        project.LogoUrl = string.IsNullOrWhiteSpace(request.LogoUrl) ? null : request.LogoUrl.Trim();
        project.Level = request.Level;
        project.Seats = seats;
        project.DurationWeeks = request.DurationWeeks;
        projects.RemoveLinks(project);
        ProjectLinks.Set(project, request.Links);
        ProjectBrief.Set(project, request);
        foreach (var squad in active)
        {
            squad.ProjectTitle = project.Title;
            squad.ProjectDescription = project.Description;
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return AdminProjectDto.From((await projects.GetAsync(id, cancellationToken))!);
    }
}

internal static class ProjectBrief
{
    public static void Set(Project project, SaveProjectRequest request)
    {
        var brief = request.Brief;
        project.Problem = brief?.Problem?.Trim() ?? "";
        project.Goals = Clean(brief?.Goals);
        project.TargetUsers = Clean(brief?.TargetUsers);
        project.UseCases = Clean(brief?.UseCases);
        project.Requirements = Clean(brief?.Requirements);
        project.Deliverables = Clean(brief?.Deliverables);
        project.AcceptanceCriteria = Clean(brief?.AcceptanceCriteria);
        project.RequiredLinks = Project.FormatRequiredLinks(
            (request.RequiredLinks ?? []).GroupBy(l => l.Role).ToDictionary(g => g.Key, g => (IReadOnlyList<WorkLinkKind>)g.SelectMany(l => l.Kinds).ToList()));
    }

    /// <summary>One item per line, without empty lines.</summary>
    private static string Clean(string? list) => string.Join("\n", Project.Lines(list ?? ""));
}

internal static class ProjectLinks
{
    public static void Set(Project project, IReadOnlyList<ProjectLinkInput>? links)
    {
        project.Links.Clear();
        foreach (var (link, index) in (links ?? []).Select((l, i) => (l, i)))
            project.Links.Add(new ProjectLink
            {
                ProjectId = project.Id,
                Kind = link.Kind ?? ProjectLinkKind.Other,
                Label = link.Label?.Trim() ?? "",
                Url = link.Url!.Trim(),
                SortOrder = index + 1,
            });
    }
}

/// <summary>Deletes a project no squad has got yet; one with squads stays as their history.</summary>
public sealed class DeleteAdminProjectHandler(IProjectsRepository projects, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var project = await projects.FindAsync(id, cancellationToken);
        if (project is null) return AdminProjectErrors.NotFound;
        if ((await projects.GetAsync(id, cancellationToken))!.Squads > 0) return AdminProjectErrors.HasSquads;

        projects.RemoveLinks(project);
        projects.Remove(project);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
