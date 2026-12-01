namespace JuniorHub.Application.Auth;

public sealed record LoginRequest(string? Email, string? Password, bool RememberMe = false);

/// <summary>JH-SRS §5.3 "Log in".</summary>
/// <param name="Role">
/// Student, Mentor (decision of 21 Oct 2026) or Admin (23 Oct 2026): a student account has Student, a mentor account Mentor,
/// the admin account Admin.
/// </param>
public sealed record AuthResponse(
    string AccessToken, int ExpiresIn, StudentSummary? Student, string Role = "Student", MentorSummary? Mentor = null, AdminSummary? Admin = null,
    TeacherSummary? Teacher = null);

/// <summary>A school teacher's account (23 Oct 2026).</summary>
public sealed record TeacherSummary(Guid Id, string FirstName, string FullName, string SchoolName);

/// <summary>An admin account, which runs the admin pages. The owner (the admin from the server settings) also adds admins.</summary>
public sealed record AdminSummary(Guid Id, string FirstName, string FullName, bool IsOwner);

/// <summary>A mentor's account: the mentor who also monitors squads.</summary>
public sealed record MentorSummary(Guid Id, string FirstName, string FullName, string Title, string TrackCode);

/// <summary>Grade and class are empty for an independent student.</summary>
public sealed record StudentSummary(Guid Id, string FirstName, int? Grade, string? ClassName);

/// <summary>
/// What the Api needs after a login or refresh: the response body, plus the refresh token to put in
/// the cookie when the student asked to be remembered.
/// </summary>
public sealed record AuthSession(AuthResponse Response, Abstractions.RefreshToken? RefreshToken);

public static class AuthErrors
{
    // FR-AUTH-03: the same answer for an unknown email and a wrong password.
    public static readonly Common.Error InvalidCredentials =
        new("INVALID_CREDENTIALS", "Email or password is incorrect.", Common.ErrorType.Unauthorized);

    // US-02
    public static readonly Common.Error SessionExpired =
        new("SESSION_EXPIRED", "Your session has ended. Please sign in again.", Common.ErrorType.Unauthorized);

    public static readonly Common.Error EmailNotConfirmed =
        new("EMAIL_NOT_CONFIRMED", "Please confirm your email first with the code we sent you.", Common.ErrorType.Forbidden);

    // A mentor or teacher who signed up waits for the admin (23 Oct 2026).
    public static readonly Common.Error AccountPendingApproval = new("ACCOUNT_PENDING_APPROVAL",
        "Your account is waiting for the admin's approval. We will email you when it is ready.", Common.ErrorType.Forbidden);

    public static readonly Common.Error AccountRejected = new("ACCOUNT_REJECTED",
        "This sign-up was not approved. Please contact Junior Hub.", Common.ErrorType.Forbidden);

    public static readonly Common.Error AccountSuspended = new("ACCOUNT_SUSPENDED",
        "This account is turned off. Please contact Junior Hub.", Common.ErrorType.Forbidden);

    public static readonly Common.Error NotAStudent =
        new("NOT_A_STUDENT", "This account is not linked to a student.", Common.ErrorType.Forbidden);

    // The admin login (23 Oct 2026) is only for the admin; students and mentors sign in on the main login.
    public static readonly Common.Error NotAnAdmin =
        new("NOT_AN_ADMIN", "This sign-in is for admins only. Please use the main sign-in page.", Common.ErrorType.Forbidden);

    // FR-AUTH-04
    public static Common.Error AccountLocked(int minutesRemaining) => new(
        "ACCOUNT_LOCKED",
        $"Too many attempts. Try again in {minutesRemaining} minute{(minutesRemaining == 1 ? "" : "s")}.",
        Common.ErrorType.Locked,
        new Dictionary<string, object?> { ["minutesRemaining"] = minutesRemaining });
}
