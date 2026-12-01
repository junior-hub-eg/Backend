using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.People;

/// <summary>
/// A login account: a student, a mentor (who also monitors squads), or the admin. Password hashing is done outside the Domain;
/// this entity only stores the hash.
/// </summary>
public sealed class User : Entity
{
    private User() { }

    /// <summary>An active account with a password, as loaded by the demo seed.</summary>
    public User(Guid id, string email, string passwordHash, string fullName, DateTime createdUtc)
        : this(id, email, fullName, createdUtc)
    {
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ArgumentException("Password hash is required.", nameof(passwordHash));
        PasswordHash = passwordHash;
        Status = UserStatus.Active;
    }

    private User(Guid id, string email, string fullName, DateTime createdUtc)
    {
        if (string.IsNullOrWhiteSpace(email)) throw new ArgumentException("Email is required.", nameof(email));
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("Full name is required.", nameof(fullName));

        Id = id;
        Email = NormalizeEmail(email);
        FullName = fullName.Trim();
        Role = UserRole.Student;
        CreatedUtc = createdUtc;
    }

    /// <summary>A mentor's account (decision of 21 Oct 2026); its id is the mentor's id.</summary>
    public static User CreateMentor(Guid mentorId, string email, string passwordHash, string fullName, DateTime createdUtc) =>
        new(mentorId, email, passwordHash, fullName, createdUtc) { Role = UserRole.Mentor };

    /// <summary>The admin account (23 Oct 2026), seeded from the server settings. It has no student or mentor profile.</summary>
    public static User CreateAdmin(Guid id, string email, string passwordHash, string fullName, DateTime createdUtc) =>
        new(id, email, passwordHash, fullName, createdUtc) { Role = UserRole.Admin };

    /// <summary>An account the school created. It has no password until the student activates it.</summary>
    public static User CreateForSchool(Guid id, string email, string fullName, DateTime createdUtc) =>
        new(id, email, fullName, createdUtc) { Status = UserStatus.PendingActivation };

    /// <summary>
    /// A self-registered account: a student, a mentor or a teacher (23 Oct 2026). A student becomes active when the email
    /// code is confirmed; a mentor or teacher then waits for the admin's approval.
    /// </summary>
    public static User Register(
        Guid id, string email, string passwordHash, string fullName, string phone, DateTime createdUtc, UserRole role = UserRole.Student)
    {
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ArgumentException("Password hash is required.", nameof(passwordHash));
        if (role is not (UserRole.Student or UserRole.Mentor or UserRole.Teacher))
            throw new ArgumentOutOfRangeException(nameof(role), "Only students, mentors and teachers can sign up.");
        return new User(id, email, fullName, createdUtc)
        {
            PasswordHash = passwordHash,
            Phone = phone.Trim(),
            Role = role,
            Status = UserStatus.PendingEmailConfirmation,
        };
    }

    /// <summary>Stored normalised (trimmed, lower case) so the unique index works (DR-01).</summary>
    public string Email { get; private set; } = "";

    /// <summary>Empty while a school-created account waits for activation.</summary>
    public string? PasswordHash { get; private set; }
    public UserRole Role { get; private set; }
    public Guid? CustomRoleId { get; set; }
    public string FullName { get; private set; } = "";

    /// <summary>Given at self-registration. Not in JH-DCS §8; kept by product decision of 15 Oct 2026.</summary>
    public string? Phone { get; private set; }
    public UserStatus Status { get; private set; }
    public int FailedLoginCount { get; private set; }
    public DateTime? LockoutEndUtc { get; private set; }
    public DateTime? LastLoginUtc { get; private set; }
    public DateTime CreatedUtc { get; private set; }

    public bool IsActive => Status == UserStatus.Active;

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public bool IsLockedOut(DateTime nowUtc) => LockoutEndUtc > nowUtc;

    /// <summary>The student activates a school-created account by choosing a password.</summary>
    public void Activate(string passwordHash)
    {
        if (Status != UserStatus.PendingActivation)
            throw new DomainException("ALREADY_ACTIVATED", "This account is already active. Please sign in.");
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ArgumentException("Password hash is required.", nameof(passwordHash));
        PasswordHash = passwordHash;
        Status = UserStatus.Active;
    }

    /// <summary>A self-registered account confirmed its email code. A mentor or teacher then waits for the admin.</summary>
    public void ConfirmEmail()
    {
        if (Status != UserStatus.PendingEmailConfirmation)
            throw new DomainException("EMAIL_ALREADY_CONFIRMED", "This email is already confirmed. Please sign in.");
        Status = Role == UserRole.Student ? UserStatus.Active : UserStatus.PendingApproval;
    }

    /// <summary>The admin accepts a mentor or teacher who signed up.</summary>
    public void Approve()
    {
        if (Status != UserStatus.PendingApproval) throw NotWaiting();
        Status = UserStatus.Active;
    }

    /// <summary>The admin turns down a mentor or teacher who signed up. The account can no longer sign in.</summary>
    public void Reject()
    {
        if (Status != UserStatus.PendingApproval) throw NotWaiting();
        Status = UserStatus.Rejected;
    }

    /// <summary>The admin turns an active account off; it can no longer sign in (27 Oct 2026).</summary>
    public void Suspend()
    {
        if (Status != UserStatus.Active) throw new DomainException("ACCOUNT_NOT_ACTIVE", "Only an active account can be deactivated.");
        Status = UserStatus.Suspended;
    }

    /// <summary>The admin turns a deactivated account on again.</summary>
    public void Reinstate()
    {
        if (Status != UserStatus.Suspended) throw new DomainException("ACCOUNT_NOT_SUSPENDED", "This account is not deactivated.");
        Status = UserStatus.Active;
    }

    public void Rename(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("Full name is required.", nameof(fullName));
        FullName = fullName.Trim();
    }

    private static DomainException NotWaiting() =>
        new("NOT_WAITING_FOR_APPROVAL", "This account is not waiting for approval.");

    /// <summary>A new password after "Forgot password". It also lifts any lockout.</summary>
    /// <summary>When the password was last changed (26 Oct 2026, "Last changed 2 months ago"); null before that.</summary>
    public DateTime? PasswordChangedUtc { get; private set; }

    public void MarkPasswordChanged(DateTime nowUtc) => PasswordChangedUtc = nowUtc;

    public void ChangePassword(string passwordHash)
    {
        if (!IsActive) throw new DomainException("ACCOUNT_NOT_ACTIVE", "This account is not active yet.");
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ArgumentException("Password hash is required.", nameof(passwordHash));
        PasswordHash = passwordHash;
        FailedLoginCount = 0;
        LockoutEndUtc = null;
    }

    /// <summary>
    /// FR-AUTH-04: the 5th failed attempt locks the account for 5 minutes.
    /// JH-DCS stores only a count, so "within 10 minutes" is not tracked.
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

    public void ChangeRole(UserRole role) => Role = role;
}
