namespace JuniorHub.Domain.Enums;

/// <summary>
/// A student's level in a track, judged by the Discovery AI from the interview, and the level of each lesson.
/// In order: a higher value is a higher level. Added on 16 Oct 2026; not in JH-DCS v0.1.
/// </summary>
public enum TrackLevel
{
    Beginner,
    Intermediate,
    Advanced,
}
