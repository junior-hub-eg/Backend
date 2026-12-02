using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Domain.Interns;

/// <summary>
/// A student in a squad with a role. One current squad per student (DR-10); when the project is completed the members
/// leave it (<see cref="LeftUtc"/>) and keep it as a past project.
/// </summary>
public sealed class SquadMember : Entity
{
    public Guid SquadId { get; set; }
    public Squad Squad { get; private set; } = null!;
    public Guid StudentId { get; set; }
    public Student Student { get; private set; } = null!;
    public SquadRole Role { get; set; }
    public DateTime JoinedUtc { get; set; }

    /// <summary>When the student submitted their work for the monitor's review; cleared when changes are requested.</summary>
    public DateTime? SubmittedUtc { get; set; }
    public DateTime? LeftUtc { get; set; }

    /// <summary>Inactivity alerts (phase D): the nudge to the student, then the alert to the monitor; sent again only after new activity.</summary>
    public DateTime? InactiveNudgedUtc { get; set; }
    public DateTime? InactiveAlertedUtc { get; set; }
}
