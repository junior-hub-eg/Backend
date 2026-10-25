using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Auth;
using JuniorHub.Application.Common;

namespace JuniorHub.Application.Students;

public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword, string? ConfirmPassword);

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().WithMessage("Enter your current password.");
        RuleFor(x => x.NewPassword).StrongPassword();
        RuleFor(x => x.ConfirmPassword).Equal(x => x.NewPassword).WithMessage("Passwords don't match.");
    }
}

public static class ChangePasswordErrors
{
    public static readonly Error WrongPassword = new("CURRENT_PASSWORD_WRONG", "Your current password is not right.", ErrorType.Validation);
    public static readonly Error SamePassword = new("SAME_PASSWORD", "Choose a new password that is different from the current one.", ErrorType.Validation);
}

/// <summary>A new refresh token when this device stays signed in ("Remember me"), or null.</summary>
public sealed record PasswordChanged(RefreshToken? RefreshToken);

/// <summary>
/// Settings: change the password with the current one. Every other device is signed out (all refresh tokens are
/// revoked); this device keeps its session with a new refresh token when it had one.
/// </summary>
public sealed class ChangePasswordHandler(
    IValidator<ChangePasswordRequest> validator,
    ICurrentStudent currentStudent,
    IUserRepository users,
    IRefreshTokenStore refreshTokens,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<PasswordChanged>> HandleAsync(ChangePasswordRequest request, bool keepSignedIn, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var user = await users.FindByIdAsync(currentStudent.Id, cancellationToken);
        if (user?.PasswordHash is null || !passwordHasher.Verify(user.PasswordHash, request.CurrentPassword!)) return ChangePasswordErrors.WrongPassword;
        if (passwordHasher.Verify(user.PasswordHash, request.NewPassword!)) return ChangePasswordErrors.SamePassword;

        var now = clock.GetUtcNow().UtcDateTime;
        user.ChangePassword(passwordHasher.Hash(request.NewPassword!));
        user.MarkPasswordChanged(now);
        await refreshTokens.RevokeAllAsync(user.Id, now, cancellationToken);
        var refreshToken = keepSignedIn ? refreshTokens.Issue(user.Id, now) : null;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new PasswordChanged(refreshToken);
    }
}
