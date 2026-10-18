namespace JuniorHub.Domain.Enums;

/// <summary>
/// How the student starts Track Discovery, chosen on the intro screen (decision of 16 Oct 2026; not in JH-DCS v0.1).
/// </summary>
public enum DiscoveryPath
{
    /// <summary>Knows the track they want: a short check of their level in it. That track comes first in the result.</summary>
    KnowsTrack,

    /// <summary>Has some ideas: the normal interview about interests, subjects and experience.</summary>
    Unsure,

    /// <summary>Has no idea: a short intro to the tracks and scenario mini-challenges. Every level in the result is Beginner.</summary>
    Exploring,
}
