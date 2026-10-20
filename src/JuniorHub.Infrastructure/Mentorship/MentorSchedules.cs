using JuniorHub.Application.Mentorship;
using JuniorHub.Infrastructure.Seeding;

namespace JuniorHub.Infrastructure.Mentorship;

/// <summary>Each mentor's weekly session times (Cairo time), from the schedule in the embedded seed/mentors.json.</summary>
internal sealed class MentorSchedules : IMentorSchedules
{
    private readonly Lazy<IReadOnlyDictionary<Guid, IReadOnlyList<WeeklyTime>>> _byMentor = new(() =>
        SeedContent.Read<MentorsFile>("mentors.json").Mentors.ToDictionary(
            m => SeedIds.For("mentor", m.Key),
            m => (IReadOnlyList<WeeklyTime>)(m.Schedule ?? [])
                .SelectMany(day => day.Value.Select(t => new WeeklyTime(day.Key, TimeOnly.Parse(t))))
                .OrderBy(w => w.Day).ThenBy(w => w.Time)
                .ToList()));

    public IReadOnlyList<WeeklyTime> For(Guid mentorId) => _byMentor.Value.TryGetValue(mentorId, out var times) ? times : [];
}
