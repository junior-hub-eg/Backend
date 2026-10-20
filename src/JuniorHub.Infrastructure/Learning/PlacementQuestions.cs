using System.Text.Json;
using System.Text.Json.Serialization;
using JuniorHub.Application.Learning;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Infrastructure.Learning;

/// <summary>
/// The placement questions from the embedded seed/placement.json, read once. Each question's options are turned by a
/// fixed amount (from its id), so the right answer is not always the first one but stays the same between runs.
/// </summary>
internal sealed class PlacementQuestions : IPlacementQuestions
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } };
    private readonly Lazy<IReadOnlyDictionary<string, IReadOnlyList<PlacementQuestion>>> _byTrack = new(Load);

    public IReadOnlyList<PlacementQuestion> For(string trackCode) =>
        _byTrack.Value.TryGetValue(trackCode.ToUpperInvariant(), out var questions) ? questions : [];

    private static IReadOnlyDictionary<string, IReadOnlyList<PlacementQuestion>> Load()
    {
        using var stream = typeof(PlacementQuestions).Assembly.GetManifestResourceStream("seed/placement.json")
            ?? throw new InvalidOperationException("seed/placement.json is not embedded.");
        var file = JsonSerializer.Deserialize<PlacementFile>(stream, JsonOptions) ?? throw new InvalidOperationException("placement.json is empty.");

        return file.Tracks.ToDictionary(
            t => t.TrackCode.ToUpperInvariant(),
            t => (IReadOnlyList<PlacementQuestion>)t.Questions.Select((q, i) => Turn($"{t.TrackCode.ToLowerInvariant()}-{i + 1}", q)).ToList());
    }

    private static PlacementQuestion Turn(string id, QuestionContent q)
    {
        var shift = id.Aggregate(0, (h, c) => (h * 31 + c) & 0x7fffffff) % q.Options.Count;
        var options = q.Options.Skip(shift).Concat(q.Options.Take(shift)).ToList();
        var correct = (q.CorrectOptionIndex - shift + q.Options.Count) % q.Options.Count;
        return new PlacementQuestion(id, q.Level, q.Prompt, options, correct, q.Explanation);
    }

    private sealed record PlacementFile(List<TrackContent> Tracks);
    private sealed record TrackContent(string TrackCode, List<QuestionContent> Questions);
    private sealed record QuestionContent(TrackLevel Level, string Prompt, List<string> Options, int CorrectOptionIndex, string Explanation);
}
