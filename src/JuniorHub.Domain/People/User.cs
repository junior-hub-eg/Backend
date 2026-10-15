using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.People;

/// <summary>
/// A login account. Every user in the demo is a student. Password hashing is done
/// outside the Domain; this entity only stores the hash.
/// </summary>
public sealed class User : Entity
{
    private User() { }

    public User(Guid id, string email, string passwordHash, string fullName, DateTime createdUtc)
    {
        if (string.IsNullOrWhiteSpace(email)) throw new ArgumentException("Email is required.", nameof(email));
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ArgumentException("Password hash is required.", nameof(passwordHash));
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("Full name is required.", nameof(fullName));

        Id = id;
        Email = NormalizeEmail(email);
        PasswordHash = passwordHash;
        FullName = fullName.Trim();
        Role = UserRole.Student;
        IsActive = true;
        CreatedUtc = createdUtc;
    }

    /// <summary>Stored normalised (trimmed, lower case) so the unique index works (DR-01).</summary>
    public string Email { get; private set; } = "";
    public string PasswordHash { get; private set; } = "";
    public UserRole Role { get; private set; }
    public string FullName { get; private set; } = "";
    public bool IsActive { get; private set; }
    public int FailedLoginCount { get; private set; }
    public DateTime? LockoutEndUtc { get; private set; }
    public DateTime? LastLoginUtc { get; private set; }
    public DateTime CreatedUtc { get; private set; }

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public bool IsLockedOut(DateTime nowUtc) => LockoutEndUtc > nowUtc;

    /// <summary>
    /// FR-AUTH-04: the 5th failed attempt locks the account for 5 minutes.
    /// JH-DCS stores only a count, so "within 10 minutes" is not tracked; see the open item in the PR notes.
    /// </summary>
    public void RecordFailedLogin(DateTime nowUtc)
    {
        FailedLoginCount++;
        if (FailedLoginCount >= BusinessRules.MaxFailedLogins)
        {
            LockoutEndUtc = nowUtc + BusinessRules.LockoutDuration;
            FailedLoginCount = 0;
        }
    }

    public void RecordSuccessfulLogin(DateTime nowUtc)
    {
        FailedLoginCount = 0;
        LockoutEndUtc = null;
        LastLoginUtc = nowUtc;
    }
}
