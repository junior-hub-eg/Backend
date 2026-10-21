using JuniorHub.Application.Learning;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Seeding;

namespace JuniorHub.Infrastructure.Learning;

/// <summary>
/// The level exams from the embedded learning.json, read once and keyed by the course id the seed gives each module.
/// Options are turned by a fixed amount per question, like the placement test, so the answer is not always first.
/// </summary>
internal sealed class LevelExams : ILevelExams
{
    private readonly Lazy<IReadOnlyDictionary<(Guid, TrackLevel), IReadOnlyList<PlacementQuestion>>> _exams = new(Load);

    public IReadOnlyList<PlacementQuestion> For(Guid moduleId, TrackLevel level) =>
        _exams.Value.TryGetValue((moduleId, level), out var questions) ? questions : [];

    private static IReadOnlyDictionary<(Guid, TrackLevel), IReadOnlyList<PlacementQuestion>> Load()
    {
        var exams = new Dictionary<(Guid, TrackLevel), IReadOnlyList<PlacementQuestion>>();
        foreach (var module in SeedContent.Load().Learning.Modules)
            foreach (var exam in module.Exams ?? [])
                exams[(SeedIds.For("module", module.Key), exam.Level)] = exam.Questions
                    .Select((q, i) => PlacementQuestions.Turn($"{module.Key}-{exam.Level.ToString().ToLowerInvariant()}-{i + 1}",
                        exam.Level, q.Prompt, q.Options, q.CorrectOptionIndex, q.Explanation))
                    .ToList();
        return exams;
    }
}
