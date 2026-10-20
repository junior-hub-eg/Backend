using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Tracks;

/// <summary>
/// The placement test's level rule (decision of 21 Oct 2026). Each track has 2 Beginner, 2 Intermediate and 2 Advanced
/// questions. Intermediate needs every Beginner question and at least one Intermediate question right; Advanced also
/// needs every Intermediate question and at least one Advanced question right. Otherwise Beginner.
/// </summary>
public static class PlacementLevel
{
    public static TrackLevel From(IEnumerable<(TrackLevel Level, bool Correct)> answers)
    {
        var byLevel = answers.GroupBy(a => a.Level).ToDictionary(g => g.Key, g => (Right: g.Count(a => a.Correct), Total: g.Count()));
        (int Right, int Total) Of(TrackLevel level) => byLevel.GetValueOrDefault(level);

        var beginner = Of(TrackLevel.Beginner);
        var intermediate = Of(TrackLevel.Intermediate);
        var advanced = Of(TrackLevel.Advanced);

        if (beginner.Right < beginner.Total || intermediate.Right == 0) return TrackLevel.Beginner;
        if (intermediate.Right < intermediate.Total || advanced.Right == 0) return TrackLevel.Intermediate;
        return TrackLevel.Advanced;
    }
}
