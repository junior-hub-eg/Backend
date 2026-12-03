namespace JuniorHub.Domain.Enums;

/// <summary>
/// A member's access to a project link (decisions of 2 Dec 2026). GitHub access comes from an automatic invite; any
/// other link (the Figma file) is shared by the admin by hand and marked Granted.
/// </summary>
public enum LinkAccess
{
    /// <summary>Nothing to do or not given yet (the default for links other than GitHub).</summary>
    None,

    /// <summary>A GitHub invite waits: the student has no GitHub username yet, or GitHub is not connected.</summary>
    Pending,

    /// <summary>The GitHub invite was sent; the student accepts it on GitHub.</summary>
    Invited,

    /// <summary>The student can work on it.</summary>
    Granted,

    /// <summary>The project is completed: the student keeps read-only access to the repository.</summary>
    ReadOnly,

    /// <summary>The invite failed (see the note).</summary>
    Failed,
}
