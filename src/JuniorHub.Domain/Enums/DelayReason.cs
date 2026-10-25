namespace JuniorHub.Domain.Enums;

/// <summary>Why the monitor marked a squad late (design M3 "Mark as late", M8 "Delays and reasons").</summary>
public enum DelayReason
{
    TechnicalBlock,
    MissingMember,
    ScopeTooBig,
    Other,
}
