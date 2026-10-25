using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Mentorship;

/// <summary>
/// A mentor reports a problem to the admin, about a squad or one of its students (design M3, 26 Oct 2026); the admin
/// answers it and the mentor sees the reply ("Admin replied to your report").
/// </summary>
public sealed class MentorReport : Entity
{
    public const int TextMaxLength = 2000;

    private MentorReport() { }

    public MentorReport(Guid mentorId, Guid? squadId, Guid? studentId, MentorReportCategory category, string message, DateTime createdUtc)
    {
        message = message?.Trim() ?? "";
        if (message.Length is 0 or > TextMaxLength) throw new DomainException("MESSAGE_REQUIRED", "Write what happened.");
        MentorId = mentorId;
        SquadId = squadId;
        StudentId = studentId;
        Category = category;
        Message = message;
        CreatedUtc = createdUtc;
    }

    public Guid MentorId { get; private set; }
    public Guid? SquadId { get; private set; }
    public Guid? StudentId { get; private set; }
    public MentorReportCategory Category { get; private set; }
    public string Message { get; private set; } = "";
    public DateTime CreatedUtc { get; private set; }
    public string? AdminReply { get; private set; }
    public Guid? RepliedById { get; private set; }
    public DateTime? RepliedUtc { get; private set; }

    public bool IsAnswered => RepliedUtc is not null;

    public void Reply(Guid adminId, string reply, DateTime nowUtc)
    {
        reply = reply?.Trim() ?? "";
        if (reply.Length is 0 or > TextMaxLength) throw new DomainException("REPLY_REQUIRED", "Write your reply.");
        AdminReply = reply;
        RepliedById = adminId;
        RepliedUtc = nowUtc;
    }
}
