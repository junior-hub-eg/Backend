namespace JuniorHub.Domain.Enums;

/// <summary>
/// Role of a login account: students, mentors who also monitor squads (decision of 21 Oct 2026), the admin who runs the
/// admin pages, and school teachers (23 Oct 2026). Students, mentors and teachers can sign up; nobody can sign up as admin.
/// </summary>
public enum UserRole
{
    Student,
    Mentor,
    Admin,
    Teacher
}
