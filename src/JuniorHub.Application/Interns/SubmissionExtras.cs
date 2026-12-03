using System.Security.Cryptography;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Interns;

/*
 * Phase E (decisions of 3 Dec 2026): one demo video per squad, needed before anyone submits; an optional, anonymous peer
 * evaluation that only the monitor and the admin see; an opt-in public portfolio behind a secret link (no school, class
 * or e-mail); and the admin squads report.
 */

// ---------- DTOs ----------

public sealed record SetDemoVideoRequest(string? Url);
public sealed record DemoVideoDto(string? Url, string? SetByName, DateTime? SetUtc);

public sealed record RatePeerRequest(int? Teamwork, int? Communication, int? Delivery, string? Comment);

/// <summary>A teammate and the signed-in student's own evaluation of them (scores null until rated).</summary>
public sealed record MyPeerReviewDto(
    Guid StudentId, string FullName, string? PhotoUrl, string Role, int? Teamwork, int? Communication, int? Delivery, string? Comment,
    DateTime? UpdatedUtc);

/// <summary>What a member was given, averaged; comments without their authors, in no telling order.</summary>
public sealed record PeerSummaryDto(
    Guid StudentId, string FullName, string? PhotoUrl, string Role, int Count, double? Teamwork, double? Communication, double? Delivery,
    IReadOnlyList<string> Comments);

public sealed record SubmissionExtrasDto(
    string? DemoVideoUrl, string? DemoSetByName, DateTime? DemoSetUtc, int ReviewersDone, int ReviewersTotal, IReadOnlyList<PeerSummaryDto> PeerReviews);

public sealed record SetPortfolioRequest(bool? IsPublic);
public sealed record PortfolioSettingsDto(bool IsPublic, string? Slug);

public sealed record PortfolioDto(string FullName, string? PhotoUrl, string? TrackName, int TotalXp, IReadOnlyList<PortfolioProjectDto> Projects);

public sealed record PortfolioProjectDto(
    string Title, string Description, IReadOnlyList<string> TechStack, string Level, string SquadName, string Role, DateTime? CompletedUtc,
    string? DemoVideoUrl, string? RepoUrl, int TasksDone, int PointsDone);

public sealed record SquadReportRowDto(
    Guid SquadId, string Name, string ProjectTitle, string Level, string Status, string? MonitorName, int Members, int Submitted,
    int TasksDone, int TasksTotal, int Progress, int LateTasks, int BlockedTasks, bool AtRisk, IReadOnlyList<string> RiskReasons,
    bool HasDemo, int PeerReviewers, int ReviewRounds, string? LastDecision, decimal? AverageScore, DateTime? RevealedUtc, DateTime? CompletedUtc);

// ---------- Repository ----------

public sealed record SquadPerson(Guid StudentId, string FullName, string? PhotoUrl, SquadRole Role);

public sealed record PortfolioPerson(Guid StudentId, string FullName, string? PhotoUrl, string? TrackName, int TotalXp);

public interface ISubmissionExtrasRepository
{
    void AddPeerReview(PeerReview review);

    /// <summary>Tracked.</summary>
    Task<PeerReview?> FindPeerReviewAsync(Guid squadId, Guid reviewerId, Guid revieweeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PeerReview>> GetPeerReviewsAsync(Guid squadId, CancellationToken cancellationToken);

    /// <summary>Everyone who was in the squad, current or past, in joining order.</summary>
    Task<IReadOnlyList<SquadPerson>> GetSquadPeopleAsync(Guid squadId, CancellationToken cancellationToken);

    Task<string?> GetStudentNameAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>Tracked.</summary>
    Task<Student?> GetStudentAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>The student whose portfolio is public under this slug, or null.</summary>
    Task<PortfolioPerson?> GetPublicPortfolioAsync(string slug, CancellationToken cancellationToken);

    /// <summary>The completed projects of the student, newest first.</summary>
    Task<IReadOnlyList<PortfolioProjectDto>> GetPortfolioProjectsAsync(Guid studentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<SquadReportRowDto>> GetSquadsReportAsync(DateTime nowUtc, CancellationToken cancellationToken);
}

public static class SubmissionErrors
{
    public static readonly Error DemoMissing = new(
        "DEMO_VIDEO_MISSING", "Add your squad's demo video before you submit.", ErrorType.Conflict);
    public static readonly Error PeerNotFound = new("PEER_NOT_FOUND", "This student is not in your squad.", ErrorType.NotFound);
    public static readonly Error PeerReviewClosed = new(
        "PEER_REVIEW_CLOSED", "You already submitted, so your evaluations are closed.", ErrorType.Conflict);
    public static readonly Error SquadNotFound = new("SQUAD_NOT_FOUND", "We could not find this squad.", ErrorType.NotFound);
    public static readonly Error PortfolioNotFound = new("PORTFOLIO_NOT_FOUND", "This portfolio is not public.", ErrorType.NotFound);

    public static Error Invalid(string field, string message) =>
        Error.Validation(new Dictionary<string, string[]> { [field] = [message] });
}

// ---------- Demo video ----------

/// <summary>The squad's demo video: any member sees it and sets it while the project is in progress.</summary>
public sealed class DemoVideoHandler(
    ICurrentStudent currentStudent, IInternsRepository interns, ISubmissionExtrasRepository repo, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<DemoVideoDto>> GetAsync(CancellationToken cancellationToken)
    {
        var info = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (info is null) return InternsErrors.NoSquad;
        var squad = (await interns.GetSquadEntityAsync(info.Id, cancellationToken))!;
        return await ViewAsync(squad, cancellationToken);
    }

    public async Task<Result<DemoVideoDto>> SetAsync(SetDemoVideoRequest request, CancellationToken cancellationToken)
    {
        var info = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (info is null) return InternsErrors.NoSquad;
        var squad = (await interns.GetSquadEntityAsync(info.Id, cancellationToken))!;
        if (squad.ProjectStatus != ProjectStatus.InProgress) return InternsErrors.ProjectNotInProgress;
        if (!Squad.IsValidDemoUrl(request.Url)) return SubmissionErrors.Invalid("url", "Give a https link to the demo video (YouTube, Google Drive, Loom...).");
        squad.SetDemoVideo(request.Url!, currentStudent.Id, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ViewAsync(squad, cancellationToken);
    }

    private async Task<DemoVideoDto> ViewAsync(Squad squad, CancellationToken cancellationToken) =>
        new(squad.DemoVideoUrl, squad.DemoVideoById is { } by ? await repo.GetStudentNameAsync(by, cancellationToken) : null, squad.DemoVideoUtc);
}

// ---------- Peer evaluation ----------

/// <summary>The student rates their teammates; they see only their own ratings, never what they were given.</summary>
public sealed class StudentPeerReviewHandler(
    ICurrentStudent currentStudent, IInternsRepository interns, ISubmissionExtrasRepository repo, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<MyPeerReviewDto>>> ListAsync(CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        var mine = (await repo.GetPeerReviewsAsync(squad.Id, cancellationToken))
            .Where(r => r.ReviewerId == currentStudent.Id).ToDictionary(r => r.RevieweeId);
        return squad.Members.Where(m => m.StudentId != currentStudent.Id)
            .Select(m => mine.GetValueOrDefault(m.StudentId) is { } r
                ? new MyPeerReviewDto(m.StudentId, m.FullName, m.PhotoUrl, m.Role.ToString(), r.Teamwork, r.Communication, r.Delivery, r.Comment, r.UpdatedUtc)
                : new MyPeerReviewDto(m.StudentId, m.FullName, m.PhotoUrl, m.Role.ToString(), null, null, null, null, null))
            .ToList();
    }

    public async Task<Result<MyPeerReviewDto>> RateAsync(Guid revieweeId, RatePeerRequest request, CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        if (revieweeId == currentStudent.Id) return SubmissionErrors.Invalid("studentId", "You cannot evaluate yourself.");
        var mate = squad.Members.FirstOrDefault(m => m.StudentId == revieweeId);
        if (mate is null) return SubmissionErrors.PeerNotFound;
        if (squad.ProjectStatus != ProjectStatus.InProgress) return InternsErrors.ProjectNotInProgress;
        if (squad.Members.First(m => m.StudentId == currentStudent.Id).SubmittedUtc is not null) return SubmissionErrors.PeerReviewClosed;
        if (!PeerReview.IsValidScore(request.Teamwork) || !PeerReview.IsValidScore(request.Communication) || !PeerReview.IsValidScore(request.Delivery))
            return SubmissionErrors.Invalid("scores", $"Give each score from {PeerReview.MinScore} to {PeerReview.MaxScore}.");
        if (request.Comment?.Trim() is { Length: > PeerReview.CommentMaxLength })
            return SubmissionErrors.Invalid("comment", $"Keep the comment under {PeerReview.CommentMaxLength} characters.");

        var now = clock.GetUtcNow().UtcDateTime;
        var review = await repo.FindPeerReviewAsync(squad.Id, currentStudent.Id, revieweeId, cancellationToken);
        if (review is null)
        {
            review = new PeerReview(squad.Id, currentStudent.Id, revieweeId, now);
            repo.AddPeerReview(review);
        }
        review.Rate(request.Teamwork!.Value, request.Communication!.Value, request.Delivery!.Value, request.Comment, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new MyPeerReviewDto(mate.StudentId, mate.FullName, mate.PhotoUrl, mate.Role.ToString(),
            review.Teamwork, review.Communication, review.Delivery, review.Comment, review.UpdatedUtc);
    }
}

/// <summary>The squad's demo and the anonymous peer evaluations, for its monitor (or any squad, for the admin).</summary>
public sealed class SubmissionExtrasHandler(ICurrentMentor currentMentor, IInternsRepository interns, ISubmissionExtrasRepository repo)
{
    public async Task<Result<SubmissionExtrasDto>> GetAsync(Guid squadId, bool asAdmin, CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadEntityAsync(squadId, cancellationToken);
        if (squad is null || (!asAdmin && squad.MonitorId != currentMentor.Id)) return SubmissionErrors.SquadNotFound;

        var people = await repo.GetSquadPeopleAsync(squadId, cancellationToken);
        var ids = people.Select(p => p.StudentId).ToHashSet();
        // Reviews by or about someone no longer in the squad are left out with them.
        var reviews = (await repo.GetPeerReviewsAsync(squadId, cancellationToken))
            .Where(r => ids.Contains(r.ReviewerId) && ids.Contains(r.RevieweeId)).ToList();
        var summaries = people.Select(p =>
        {
            var given = reviews.Where(r => r.RevieweeId == p.StudentId).ToList();
            double? Avg(Func<PeerReview, int> score) => given.Count == 0 ? null : Math.Round(given.Average(score), 1);
            return new PeerSummaryDto(p.StudentId, p.FullName, p.PhotoUrl, p.Role.ToString(), given.Count,
                Avg(r => r.Teamwork), Avg(r => r.Communication), Avg(r => r.Delivery),
                // Sorted by text, so their order does not tell who wrote them.
                given.Where(r => r.Comment is not null).Select(r => r.Comment!).Order(StringComparer.Ordinal).ToList());
        }).ToList();

        var setBy = squad.DemoVideoById is { } by ? await repo.GetStudentNameAsync(by, cancellationToken) : null;
        return new SubmissionExtrasDto(squad.DemoVideoUrl, setBy, squad.DemoVideoUtc,
            reviews.Select(r => r.ReviewerId).Distinct().Count(), people.Count, summaries);
    }
}

// ---------- Portfolio ----------

/// <summary>The student turns their public portfolio on or off; the link's slug is made once and kept.</summary>
public sealed class StudentPortfolioHandler(ICurrentStudent currentStudent, ISubmissionExtrasRepository repo, IUnitOfWork unitOfWork)
{
    private const string Alphabet = "abcdefghijkmnpqrstuvwxyz23456789";

    public async Task<Result<PortfolioSettingsDto>> GetAsync(CancellationToken cancellationToken)
    {
        var student = await repo.GetStudentAsync(currentStudent.Id, cancellationToken);
        if (student is null) return SubmissionErrors.PortfolioNotFound;
        return new PortfolioSettingsDto(student.PortfolioPublic, student.PortfolioPublic ? student.PortfolioSlug : null);
    }

    public async Task<Result<PortfolioSettingsDto>> SetAsync(SetPortfolioRequest request, CancellationToken cancellationToken)
    {
        if (request.IsPublic is not { } isPublic) return SubmissionErrors.Invalid("isPublic", "Say whether the portfolio is public.");
        var student = await repo.GetStudentAsync(currentStudent.Id, cancellationToken);
        if (student is null) return SubmissionErrors.PortfolioNotFound;
        student.SetPortfolio(isPublic, NewSlug);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new PortfolioSettingsDto(student.PortfolioPublic, student.PortfolioPublic ? student.PortfolioSlug : null);
    }

    /// <summary>16 characters from 32: 80 random bits, not guessable.</summary>
    public static string NewSlug() => RandomNumberGenerator.GetString(Alphabet, Student.PortfolioSlugLength);
}

/// <summary>Anyone with the link: the student's name, photo, track, XP and completed projects. Nothing that finds the child.</summary>
public sealed class PublicPortfolioHandler(ISubmissionExtrasRepository repo)
{
    public async Task<Result<PortfolioDto>> GetAsync(string slug, CancellationToken cancellationToken)
    {
        if (slug.Length != Student.PortfolioSlugLength || !slug.All(char.IsAsciiLetterOrDigit)) return SubmissionErrors.PortfolioNotFound;
        var person = await repo.GetPublicPortfolioAsync(slug, cancellationToken);
        if (person is null) return SubmissionErrors.PortfolioNotFound;
        var projects = await repo.GetPortfolioProjectsAsync(person.StudentId, cancellationToken);
        return new PortfolioDto(person.FullName, person.PhotoUrl, person.TrackName, person.TotalXp, projects);
    }
}

// ---------- Admin squads report ----------

public sealed class SquadsReportHandler(ISubmissionExtrasRepository repo, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<SquadReportRowDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await repo.GetSquadsReportAsync(clock.GetUtcNow().UtcDateTime, cancellationToken)).ToList();
}
