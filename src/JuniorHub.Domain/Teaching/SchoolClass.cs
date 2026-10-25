using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Teaching;

/// <summary>
/// A class of a school, for example Grade 9, "9A" (23 Oct 2026). Its students are the school's students with that grade
/// and class name, plus students who joined with the class code. The teachers of the school who teach the grade teach it.
/// </summary>
public sealed class SchoolClass : Entity
{
    private SchoolClass() { }

    public SchoolClass(Guid schoolId, int grade, string name, string joinCode, DateTime createdUtc)
    {
        if (grade is < 1 or > 12) throw new ArgumentOutOfRangeException(nameof(grade));
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Class name is required.", nameof(name));
        SchoolId = schoolId;
        Grade = grade;
        Name = name.Trim();
        JoinCode = joinCode;
        CreatedUtc = createdUtc;
    }

    public Guid SchoolId { get; private set; }
    public int Grade { get; private set; }

    /// <summary>For example "9A"; matches <see cref="People.Student.ClassName"/>.</summary>
    public string Name { get; private set; } = "";

    /// <summary>Six letters and digits a student types to join; unique.</summary>
    public string JoinCode { get; private set; } = "";

    /// <summary>When on, a student who types the code joins at once; otherwise the teacher accepts the request.</summary>
    public bool AutoAccept { get; set; }
    public DateTime CreatedUtc { get; private set; }

    public void ChangeCode(string joinCode) => JoinCode = joinCode;
}
