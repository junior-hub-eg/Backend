using System.Text;
using System.Text.RegularExpressions;

namespace JuniorHub.Application.Chat;

/// <summary>The hosts whose links the chat lets through, besides the site's own (AllowedOrigins).</summary>
public sealed class ChatSafetyOptions
{
    public const string SectionName = "ChatSafety";

    public string[] AllowedHosts { get; set; } = [];
}

/// <summary>
/// The chat's safety check (27 Oct 2026): the students are 12 to 18, so a message with a phone number, an e-mail address
/// or a link outside the platform is flagged for the admins (an automatic report) as soon as it is sent.
/// </summary>
public sealed partial class ChatSafety(IEnumerable<string> allowedHosts)
{
    public const string Phone = "phone";
    public const string Email = "email";
    public const string Link = "link";

    /// <summary>The reporter of the automatic reports.</summary>
    public static readonly Guid AutoReporterId = Guid.Empty;

    public const string AutoReporterName = "Auto-check";

    private readonly string[] hosts = allowedHosts
        .Select(h => Uri.TryCreate(h, UriKind.Absolute, out var uri) ? uri.Host : h.Trim().TrimEnd('/'))
        .Where(h => h.Length > 0)
        .Select(h => h.ToLowerInvariant())
        .Distinct()
        .ToArray();

    // 10 to 15 digits with up to two spaces, dashes, dots or brackets between them: mobiles (11 in Egypt) and landlines,
    // also written one digit at a time; dates, times, scores and prices have fewer.
    [GeneratedRegex(@"(?<!\d)\+?\(?\d(?:[\s\-.()]{0,2}\d){9,14}(?!\d)")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"[\w.+-]+@[\w-]+(?:\.[\w-]+)*\.[a-z]{2,}", RegexOptions.IgnoreCase)]
    private static partial Regex EmailPattern();

    // A link with its scheme or www., or a bare address on a common ending (so file names such as main.py pass).
    [GeneratedRegex(
        @"\b(?:https?://|www\.)[^\s<>""']+|\b(?:[a-z0-9](?:[a-z0-9-]*[a-z0-9])?\.)+(?:com|net|org|me|io|gg|ly|app|link|co|tv|xyz|info|site|online|live|eg|sa|ae|uk|us|ru|be|to|cc|ws)\b(?:[/?#][^\s<>""']*)?",
        RegexOptions.IgnoreCase)]
    private static partial Regex LinkPattern();

    /// <summary>What the text has that the admins should see: phone, link, email (each once, in this order).</summary>
    public IReadOnlyList<string> Scan(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        var plain = AsciiDigits(text);
        var found = new List<string>();

        if (PhonePattern().IsMatch(plain)) found.Add(Phone);

        var emails = EmailPattern().Matches(plain);
        var withoutEmails = emails.Count == 0 ? plain : EmailPattern().Replace(plain, " ");
        if (LinkPattern().Matches(withoutEmails).Any(m => !IsAllowed(m.Value))) found.Add(Link);
        if (emails.Count > 0) found.Add(Email);
        return found;
    }

    /// <summary>The report's reason, e.g. "Phone number, outside link".</summary>
    public static string Describe(IReadOnlyList<string> found)
    {
        var text = string.Join(", ", found.Select(f => f switch
        {
            Phone => "phone number",
            Email => "e-mail address",
            _ => "outside link",
        }));
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }

    private bool IsAllowed(string link)
    {
        var address = link.Contains("://", StringComparison.Ordinal) ? link : "http://" + link;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)) return false;
        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal)) host = host[4..];
        return hosts.Any(h => host == h || host.EndsWith("." + h, StringComparison.Ordinal));
    }

    /// <summary>Arabic-Indic and Persian digits as 0–9, so ٠١٠١٢٣٤٥٦٧٨ is found as well.</summary>
    private static string AsciiDigits(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
            builder.Append(c switch
            {
                >= '٠' and <= '٩' => (char)('0' + (c - '٠')),
                >= '۰' and <= '۹' => (char)('0' + (c - '۰')),
                _ => c,
            });
        return builder.ToString();
    }
}
