using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Learning;

/// <summary>
/// One XP award. Created only by <see cref="People.Student.AwardXp"/> so that TotalXp stays in step (DR-12).
/// Unique on (StudentId, Reason, SourceId) so each award happens once (DR-04).
/// </summary>
public sealed class XpTransaction : Entity
{
    private XpTransaction() { }

    internal XpTransaction(Guid studentId, XpReason reason, Guid sourceId, int points, DateTime createdUtc)
    {
        StudentId = studentId;
        Reason = reason;
        SourceId = sourceId;
        Points = points;
        CreatedUtc = createdUtc;
    }

    public Guid StudentId { get; private set; }
    public int Points { get; private set; }
    public XpReason Reason { get; private set; }

    /// <summary>The video, track, lesson, task or job the XP was awarded for.</summary>
    public Guid SourceId { get; private set; }
    public DateTime CreatedUtc { get; private set; }
}
