using JuniorHub.Domain.Enums;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>Boy or girl from a first name (first-names.json), for accounts that never said (21 Oct 2026).</summary>
internal static class FirstNames
{
    private sealed record FirstNamesFile(List<string> Male, List<string> Female);

    private static readonly Lazy<(HashSet<string> Male, HashSet<string> Female)> Lists = new(() =>
    {
        var file = SeedContent.Read<FirstNamesFile>("first-names.json");
        return (file.Male.ToHashSet(StringComparer.OrdinalIgnoreCase), file.Female.ToHashSet(StringComparer.OrdinalIgnoreCase));
    });

    /// <summary>The gender of the first name of <paramref name="fullName"/>, or null when the name is not on either list.</summary>
    public static Gender? GenderOf(string? fullName)
    {
        var first = fullName?.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (first is null) return null;
        var (male, female) = Lists.Value;
        if (male.Contains(first)) return Gender.Male;
        if (female.Contains(first)) return Gender.Female;
        return null;
    }
}
