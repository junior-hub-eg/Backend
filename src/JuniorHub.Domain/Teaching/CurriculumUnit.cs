using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Teaching;

/// <summary>
/// A unit in the school curriculum tree (Unit -> Lesson -> Problem) (T4-T5, 24 Oct 2026).
/// </summary>
public sealed class CurriculumUnit : Entity
{
    private CurriculumUnit() { }

    public CurriculumUnit(
        Guid? teacherId,
        string subject,
        int grade,
        string titleAr,
        string titleEn,
        string? descriptionAr,
        string? descriptionEn,
        int orderIndex,
        string status,
        DateTime createdUtc)
    {
        TeacherId = teacherId;
        Subject = subject.Trim();
        Grade = grade;
        TitleAr = titleAr.Trim();
        TitleEn = titleEn.Trim();
        DescriptionAr = descriptionAr?.Trim();
        DescriptionEn = descriptionEn?.Trim();
        OrderIndex = orderIndex;
        Status = status.Trim();
        CreatedUtc = createdUtc;
    }

    public Guid? TeacherId { get; private set; }
    public string Subject { get; private set; } = "";
    public int Grade { get; private set; }
    public string TitleAr { get; private set; } = "";
    public string TitleEn { get; private set; } = "";
    public string? DescriptionAr { get; private set; }
    public string? DescriptionEn { get; private set; }
    public int OrderIndex { get; private set; }
    public string Status { get; private set; } = "Published";
    public DateTime CreatedUtc { get; private set; }

    public void Update(string titleAr, string titleEn, string? descriptionAr, string? descriptionEn, int orderIndex, string status)
    {
        TitleAr = titleAr.Trim();
        TitleEn = titleEn.Trim();
        DescriptionAr = descriptionAr?.Trim();
        DescriptionEn = descriptionEn?.Trim();
        OrderIndex = orderIndex;
        Status = status.Trim();
    }
}
