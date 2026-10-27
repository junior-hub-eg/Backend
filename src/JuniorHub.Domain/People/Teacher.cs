using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.People;

/// <summary>
/// A school teacher's profile (23 Oct 2026). Shares its Id with <see cref="User"/>. The teacher picks the school, the
/// subjects and the grades at sign-up; the admin approves the account and links the classes later.
/// </summary>
public sealed class Teacher : Entity
{
    private Teacher() { }

    public Teacher(Guid userId, Guid schoolId, IEnumerable<SchoolSubject> subjects, IEnumerable<int> grades)
    {
        var subjectList = subjects.Distinct().Order().ToList();
        var gradeList = grades.Distinct().Order().ToList();
        if (subjectList.Count == 0) throw new ArgumentException("Choose at least one subject.", nameof(subjects));
        if (gradeList.Count == 0 || gradeList.Any(g => g is < 1 or > 12)) throw new ArgumentException("Grades are 1 to 12.", nameof(grades));

        Id = userId;
        SchoolId = schoolId;
        Subjects = string.Join(",", subjectList);
        Grades = string.Join(",", gradeList);
    }

    public User User { get; private set; } = null!;
    public Guid SchoolId { get; private set; }
    public School School { get; private set; } = null!;

    /// <summary>Comma separated, for example "Math,Physics".</summary>
    public string Subjects { get; private set; } = "";

    /// <summary>Comma separated, for example "9,10".</summary>
    public string Grades { get; private set; } = "";

    /// <summary>The admin moves the teacher to another school, or changes the subjects and grades (27 Oct 2026).</summary>
    public void Update(Guid schoolId, IEnumerable<SchoolSubject> subjects, IEnumerable<int> grades)
    {
        var subjectList = subjects.Distinct().Order().ToList();
        var gradeList = grades.Distinct().Order().ToList();
        if (subjectList.Count == 0) throw new ArgumentException("Choose at least one subject.", nameof(subjects));
        if (gradeList.Count == 0 || gradeList.Any(g => g is < 1 or > 12)) throw new ArgumentException("Grades are 1 to 12.", nameof(grades));

        SchoolId = schoolId;
        Subjects = string.Join(",", subjectList);
        Grades = string.Join(",", gradeList);
    }

    public IReadOnlyList<SchoolSubject> SubjectList() =>
        Subjects.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<SchoolSubject>).ToList();

    public IReadOnlyList<int> GradeList() =>
        Grades.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
}
