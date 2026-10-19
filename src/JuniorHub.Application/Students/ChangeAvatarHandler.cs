using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;

namespace JuniorHub.Application.Students;

/// <summary>
/// The student picks one of the platform's cartoon avatars. Only catalogue avatars are accepted, so a profile
/// photo is never an outside link (students are minors, JH-DCS §8).
/// </summary>
public sealed class ChangeAvatarHandler(ICurrentStudent currentStudent, IStudentRepository students, IUnitOfWork unitOfWork, GetMeHandler me)
{
    /// <summary>The avatars under /images/avatars on the frontend.</summary>
    public static readonly IReadOnlyList<string> Avatars =
        ["boy-laughing", "boy-blue-cap", "girl-orange", "boy-thinking", "girl-purple-cap", "girl-dumbbells", "boy-reading"];

    public static string PathOf(string avatar) => $"/images/avatars/{avatar}.png";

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
