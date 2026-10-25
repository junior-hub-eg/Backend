using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Mentorship;

/// <summary>The mentor exported a report as PDF (design M8 "Reports exported", 26 Oct 2026).</summary>
public sealed class ReportExport : Entity
{
    private ReportExport() { }

    public ReportExport(Guid mentorId, Guid? squadId, Guid? studentId, string language, DateTime createdUtc)
    {
        MentorId = mentorId;
        SquadId = squadId;
        StudentId = studentId;
        Language = language == "ar" ? "ar" : "en";
        CreatedUtc = createdUtc;
    }

    public Guid MentorId { get; private set; }
    public Guid? SquadId { get; private set; }
    public Guid? StudentId { get; private set; }
    public string Language { get; private set; } = "en";
    public DateTime CreatedUtc { get; private set; }
}
