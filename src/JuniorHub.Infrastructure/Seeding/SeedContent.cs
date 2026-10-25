using System.Text.Json;
using System.Text.Json.Serialization;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>The editable seed content in Seeding/Content/*.json, owned by Product Management (JH-DCS §9).</summary>
internal sealed record SeedContent(
    SchoolFile School,
    TracksFile Tracks,
    LearningFile Learning,
    MentorsFile Mentors,
    SquadsFile Squads,
    JobsFile Jobs)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static SeedContent Load() => new(
        Read<SchoolFile>("school.json"),
        Read<TracksFile>("tracks.json"),
        Read<LearningFile>("learning.json"),
        Read<MentorsFile>("mentors.json"),
        Read<SquadsFile>("squads.json"),
        Read<JobsFile>("jobs.json"));

    internal static T Read<T>(string fileName)
    {
        using var stream = typeof(SeedContent).Assembly.GetManifestResourceStream($"seed/{fileName}")
            ?? throw new InvalidOperationException($"Seed file {fileName} is not embedded.");
        return JsonSerializer.Deserialize<T>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"Seed file {fileName} is empty.");
    }
}

internal sealed record SchoolFile(
    SchoolContent School, string DemoStudentEmail, List<StudentContent> Students,
    List<PendingStudentContent> PendingStudents, int ActivationDaysValid);
internal sealed record SchoolContent(string Key, string Name, string? City, Country Country);
internal sealed record StudentContent(string FullName, string ClassName, ParentContent Parent, Gender? Gender = null);
internal sealed record ParentContent(string FullName, ParentRelation Relation);

/// <summary>A student the school has registered who has not activated the account yet.</summary>
internal sealed record PendingStudentContent(string FullName, string ClassName, string ActivationCode, ParentContent Parent);

internal sealed record TracksFile(List<TrackContent> Tracks);
internal sealed record TrackContent(
    string Code, string Name, string IconKey, bool HasLessons, string ShortDescription, string DiscoveryProfile,
    List<TrackVideoContent> Videos, List<QuizQuestionContent> Quiz);
internal sealed record TrackVideoContent(string Title, string FileUrl, string? PosterUrl, int DurationSeconds);
internal sealed record QuizQuestionContent(string Prompt, List<string> Options, int CorrectOptionIndex, string Explanation);

internal sealed record LearningFile(List<ModuleContent> Modules);
/// <summary>A course of a track (decision of 21 Oct 2026): lessons in 3 levels, and an exam per level.</summary>
internal sealed record ModuleContent(
    string Key, string TrackCode, string Title, List<LessonContent> Lessons, string? Summary = null, string? IconKey = null,
    List<LevelExamContent>? Exams = null);
internal sealed record LevelExamContent(TrackLevel Level, List<ExamQuestionContent> Questions);
internal sealed record ExamQuestionContent(string Prompt, List<string> Options, int CorrectOptionIndex, string Explanation);
internal sealed record LessonContent(
    string Key, string Title, string Concept, TrackLevel Level, string VideoUrl, int DurationSeconds,
    string? TryItStarterCode, string? TryItExpectedOutput, List<LessonQuestionContent> Questions, LessonLinkContent? Link);
internal sealed record LessonQuestionContent(string Prompt, List<string> Options, int CorrectOptionIndex, string HelpIfWrong, bool IsSchoolLinked);
internal sealed record LessonLinkContent(
    SchoolSubject Subject, int Grade, string Unit, string Title, string CardHeadline, string SchoolExample, string BridgeText,
    JsonElement? GraphSpec, BadgeContent Badge);
internal sealed record BadgeContent(string Code, string Name, string IconKey);

internal sealed record MentorsFile(List<MentorContent> Mentors);
internal sealed record MentorContent(
    string Key, string FullName, string Title, string TrackCode, string PhotoUrl, int YearsOfExperience, decimal Rating,
    string Languages, string Availability, string Skills, string Bio, Dictionary<DayOfWeek, List<string>>? Schedule = null);

internal sealed record SquadsFile(
    string SprintName, int SprintStartDaysAgo, int SprintLengthDays, string DemoSquadKey,
    List<SquadContent> Squads, List<GenericTaskContent> GenericTasks, List<PastProjectContent>? PastProjects = null);

/// <summary>A completed project of an earlier squad with the same members as <paramref name="MembersOf"/> (for My Projects).</summary>
internal sealed record PastProjectContent(
    string Key, string Name, string ProjectTitle, string ProjectDescription, string MembersOf, int EndedDaysAgo, int LengthDays);
/// <param name="Submitted">Every member has submitted, so the project waits for the monitor's review (26 Oct 2026).</param>
/// <param name="SubmittedHoursAgo">When the last member submitted (default 30 hours ago).</param>
/// <param name="Late">The monitor marked the squad late in this sprint.</param>
/// <param name="ChangesRequestedBefore">A first review round asked for changes before this submission.</param>
internal sealed record SquadContent(
    string Key, string Name, string ProjectTitle, string ProjectDescription, List<SquadMemberContent> Members,
    List<SquadTaskContent>? Tasks, int? DoneTasks, TrackLevel? Level = null, bool Submitted = false, int? SubmittedHoursAgo = null,
    bool Late = false, bool ChangesRequestedBefore = false);
internal sealed record SquadMemberContent(string FullName, SquadRole Role);
internal sealed record SquadTaskContent(string Title, int StoryPoints, string Assignee, SquadTaskStatus Status);
internal sealed record GenericTaskContent(string Title, int StoryPoints);

internal sealed record JobsFile(string Disclaimer, List<RecruitmentQuestionContent> CommonQuestions, List<JobContent> Jobs);
internal sealed record JobContent(
    string Key, string CompanyName, string Role, string TrackCode, JobLevel Level, string Skills, string Description,
    List<RecruitmentQuestionContent> Questions);
internal sealed record RecruitmentQuestionContent(string Prompt, List<string> Options, int CorrectOptionIndex, string Feedback);

/// <summary>team-accounts.json: real accounts placed in a demo squad at start-up.</summary>
internal sealed record TeamAccountsFile(List<TeamAccount> Accounts);
internal sealed record TeamAccount(string Email, string SquadKey, SquadRole Role);
