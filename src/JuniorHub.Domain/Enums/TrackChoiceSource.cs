namespace JuniorHub.Domain.Enums;

/// <summary>Why the student chose a track.</summary>
public enum TrackChoiceSource
{
    Recommended,
    ManualChoice,

    /// <summary>Chosen by the student, with the level from the placement test (decision of 21 Oct 2026).</summary>
    PlacementTest
}
