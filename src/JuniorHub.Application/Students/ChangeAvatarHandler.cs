using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;

namespace JuniorHub.Application.Students;

/// <summary>
/// The student picks one of the platform's cartoon avatars. Only catalogue avatars are accepted, so a profile
/// photo is never an outside link (students are minors, JH-DCS §8).
/// </summary>
public sealed class ChangeAvatarHandler(ICurrentStudent currentStudent, IStudentRepository students, IUnitOfWork unitOfWork, GetMeHandler me)
{
    /// <summary>The young characters of the avatar pack (frontend lib/avatars.ts).</summary>
    public static readonly IReadOnlyList<string> Characters =
        ["boy-1", "boy-2", "boy-3", "boy-4", "girl-1", "girl-2", "girl-3", "girl-4"];

    /// <summary>Every character comes with each of these faces.</summary>
    public static readonly IReadOnlyList<string> Emotions =
    [
        "smile", "happy", "laughs", "good", "ok", "in-love", "reading", "thinking",
        "listening", "texting", "strong", "surprised", "neutral", "sad", "scared", "crying",
    ];

    /// <summary>The avatars under /images/avatars on the frontend: "{character}-{emotion}", e.g. "girl-1-strong".</summary>
    public static readonly IReadOnlyList<string> Avatars =
        [.. Characters.SelectMany(character => Emotions.Select(emotion => $"{character}-{emotion}"))];

    public static string PathOf(string avatar) => $"/images/avatars/{avatar}.webp";

    public async Task<Result<MeResponse>> HandleAsync(ChangeAvatarRequest request, CancellationToken cancellationToken)
    {
        var avatar = request.Avatar?.Trim().ToLowerInvariant();
        if (avatar is null || !Avatars.Contains(avatar)) return AvatarErrors.Unknown;

        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        student.PhotoUrl = PathOf(avatar);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await me.HandleAsync(cancellationToken);
    }
}

public sealed record ChangeAvatarRequest(string? Avatar);

public static class AvatarErrors
{
    public static readonly Error Unknown = new("AVATAR_UNKNOWN", "Choose one of the avatars on the list.", ErrorType.Validation);
}
