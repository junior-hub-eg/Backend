namespace JuniorHub.Domain.Enums;

/// <summary>
/// Role of a login account: students, mentors who also monitor squads (decision of 21 Oct 2026), and the admin who runs
/// the admin pages (23 Oct 2026). The admin is seeded from the server settings; nobody can sign up as one.
/// </summary>
public enum UserRole
{
    Student,
    Mentor,
    Admin
}
