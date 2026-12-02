using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Learning;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Domain.People;

/// <summary>
/// The learner profile of a user. Shares its Id with <see cref="User"/>. A school student has a school, grade and
/// class from the school (BR-02); an independent student who registered alone has none of them.
/// </summary>
public sealed class Student : Entity
{
    private Student() { }

    public Student(Guid userId, Guid schoolId, int grade, string className, Guid studentRef)
    {
        if (grade is < 1 or > 12) throw new ArgumentOutOfRangeException(nameof(grade), "Grade must be 1 to 12.");
        if (string.IsNullOrWhiteSpace(className)) throw new ArgumentException("Class name is required.", nameof(className));

        Id = userId;
        SchoolId = schoolId;
        Grade = grade;
        ClassName = className.Trim();
        StudentRef = studentRef;
    }

    /// <summary>A student who registered alone, without a school (product decision of 15 Oct 2026).</summary>
    public static Student CreateIndependent(Guid userId, Guid studentRef) => new() { Id = userId, StudentRef = studentRef };

    public User User { get; private set; } = null!;
    public Guid? SchoolId { get; private set; }
    public School? School { get; private set; }
    public int? Grade { get; private set; }
    public string? ClassName { get; private set; }

    public bool IsIndependent => SchoolId is null;
    public string? PhotoUrl { get; set; }

    /// <summary>Boy or girl; empty for a student from before the question, who is asked once.</summary>
    public Gender? Gender { get; private set; }

    /// <summary>Set once (sign-up, activation or the one-time question).</summary>
    public void SetGender(Gender gender)
    {
        if (Gender is not null && Gender != gender) throw new InvalidOperationException("The gender is already set.");
        Gender = gender;
    }

    /// <summary>The only identifier sent to the AI service (BR-15).</summary>
    public Guid StudentRef { get; private set; }

    /// <summary>The track in focus, among the student's active tracks: the one Courses opens.</summary>
    public Guid? ActiveTrackId { get; private set; }
    public Track? ActiveTrack { get; private set; }

    /// <summary>Always the sum of the student's XP transactions (DR-12).</summary>
    public int TotalXp { get; private set; }
    public int StreakDays { get; private set; }
    public DateOnly? LastActiveDate { get; private set; }

    public void SetActiveTrack(Guid trackId) => ActiveTrackId = trackId;

    public const int GithubUsernameMaxLength = 39;
    public const int FigmaEmailMaxLength = 256;

    /// <summary>The student's GitHub account, for the invite to the project's repository (2 Dec 2026).</summary>
    public string? GithubUsername { get; private set; }

    /// <summary>The e-mail of the student's Figma account, for the admin to share the Figma file with.</summary>
    public string? FigmaEmail { get; private set; }

    /// <summary>GitHub's rule: letters, digits and single hyphens, not at the start or end, up to 39 characters.</summary>
    public static bool IsValidGithubUsername(string value) =>
        value.Length <= GithubUsernameMaxLength && System.Text.RegularExpressions.Regex.IsMatch(value, "^[A-Za-z0-9](?:[A-Za-z0-9]|-(?=[A-Za-z0-9]))*$");

    public void SetAccounts(string? githubUsername, string? figmaEmail) => (GithubUsername, FigmaEmail) = (githubUsername, figmaEmail);

    public const int PortfolioSlugLength = 16;

    /// <summary>
    /// The public portfolio (phase E, 3 Dec 2026): off until the student turns it on. The link holds a random slug, made the
    /// first time and kept, so turning it back on revives the same link. It never shows the school, class or e-mail.
    /// </summary>
    public bool PortfolioPublic { get; private set; }
    public string? PortfolioSlug { get; private set; }

    public void SetPortfolio(bool isPublic, Func<string> newSlug)
    {
        PortfolioPublic = isPublic;
        if (isPublic) PortfolioSlug ??= newSlug();
    }

    /// <summary>
    /// Creates the XP transaction and adds its points in one step, so TotalXp stays equal to the
    /// sum of transactions (DR-12). "Once per source" is enforced by the unique index (DR-04).
    /// </summary>
    public XpTransaction AwardXp(XpReason reason, Guid sourceId, int points, DateTime nowUtc)
    {
        if (points <= 0) throw new ArgumentOutOfRangeException(nameof(points), "XP points must be positive.");
        TotalXp += points;
        return new XpTransaction(Id, reason, sourceId, points, nowUtc);
    }

    /// <summary>
    /// The streak to show today: the stored streak while it is still alive (last active today or yesterday),
    /// otherwise 0, because a missed day has broken it.
    /// </summary>
    public int CurrentStreak(DateOnly today) =>
        LastActiveDate is { } last && last >= today.AddDays(-1) ? StreakDays : 0;

    /// <summary>FR-HUB-02: +1 if the last active day was yesterday, otherwise restart at 1.</summary>
    public void RecordLearningDay(DateOnly today)
    {
        if (LastActiveDate == today) return;
        StreakDays = LastActiveDate == today.AddDays(-1) ? StreakDays + 1 : 1;
        LastActiveDate = today;
    }
}
