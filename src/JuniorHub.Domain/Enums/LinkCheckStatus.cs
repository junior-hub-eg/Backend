namespace JuniorHub.Domain.Enums;

/// <summary>The last check of a work link (design M3 "Work links"): never checked, opens, gone (404/410) or does not answer.</summary>
public enum LinkCheckStatus
{
    Unknown,
    Reachable,
    Expired,
    NotReachable,
}
