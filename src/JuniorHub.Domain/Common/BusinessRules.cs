namespace JuniorHub.Domain.Common;

/// <summary>
/// Fixed rules from JH-BRD §7 and JH-SRS §4. XP amounts are configurable (BR-14),
/// so they live in configuration and are passed in, not defined here.
/// </summary>
public static class BusinessRules
{
    // FR-AUTH-04
    public const int MaxFailedLogins = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(5);

    // BR-04, FR-DISC-07
    public const int DiscoveryMaxQuestions = 10;
    public const int DiscoveryMinAnswersToFinishEarly = 5;
    public const int DiscoveryRecommendationCount = 3;

    // FR-TRK-03, FR-TRK-04
    public const int VideoCompletedPercent = 90;
    public const int TrackQuizPassScore = 2;

    // BR-13
    public const int RecruitmentQuestionCount = 5;
    public const int RecruitmentPassPercent = 60;
}
