using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.People;

/// <summary>
/// The code and link a school gives a student to activate a school-created account. Either one
/// works, once, until it expires. Not in JH-DCS v0.1: added for the school activation pages.
/// </summary>
public sealed class ActivationInvite : Entity
{
    public const int CodeLength = 6;

    /// <summary>No 0/O or 1/I/L, so a code read from paper is not misread.</summary>
    public const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    private ActivationInvite() { }

    public ActivationInvite(Guid studentId, string code, string linkToken, DateTime expiresUtc)
    {
        code = NormalizeCode(code);
        if (code.Length != CodeLength || code.Any(c => !CodeAlphabet.Contains(c)))
            throw new ArgumentException($"An activation code is {CodeLength} characters from {CodeAlphabet}.", nameof(code));
        if (string.IsNullOrWhiteSpace(linkToken)) throw new ArgumentException("Link token is required.", nameof(linkToken));

        StudentId = studentId;
        Code = code;
        LinkToken = linkToken;
        ExpiresUtc = expiresUtc;
    }

    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;
    public string Code { get; private set; } = "";
    public string LinkToken { get; private set; } = "";
    public DateTime ExpiresUtc { get; private set; }
    public DateTime? UsedUtc { get; private set; }

    public bool IsUsed => UsedUtc is not null;

    public bool IsExpired(DateTime nowUtc) => ExpiresUtc <= nowUtc;

    public void MarkUsed(DateTime nowUtc)
    {
        if (IsUsed) throw new DomainException("ACTIVATION_USED", "This account is already active. Please sign in.");
        if (IsExpired(nowUtc)) throw new DomainException("ACTIVATION_INVALID", "The activation code you entered is incorrect or has expired.");
        UsedUtc = nowUtc;
    }

    /// <summary>Codes are typed by hand: ignore spaces and dashes, and case.</summary>
    public static string NormalizeCode(string code) =>
        new string(code.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();
}
