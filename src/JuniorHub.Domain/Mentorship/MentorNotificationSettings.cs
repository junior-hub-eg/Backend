using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Mentorship;

/// <summary>Which notifications also reach the mentor by email (design M9 "Email notifications", 26 Oct 2026).</summary>
public sealed class MentorNotificationSettings : Entity
{
    private MentorNotificationSettings() { }

    public MentorNotificationSettings(Guid mentorId) => MentorId = mentorId;

    public Guid MentorId { get; private set; }
    public bool NewSquad { get; set; } = true;
    public bool Submission { get; set; } = true;
    public bool Warning { get; set; } = true;
    public bool ChatMessage { get; set; }
    public bool AdminReply { get; set; } = true;
}
