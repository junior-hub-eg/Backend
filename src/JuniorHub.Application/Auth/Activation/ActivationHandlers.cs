using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Auth.Activation;

/// <summary>Steps 1 and 2 of school activation: check the code or link and show the student's details.</summary>
public sealed class CheckActivationHandler(
    IValidator<CheckActivationRequest> validator,
    IActivationInviteRepository invites,
    TimeProvider clock)
{
    public async Task<Result<ActivationDetailsResponse>> HandleAsync(CheckActivationRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;

        var found = await ActivationLookup.FindUsableAsync(invites, request, clock.GetUtcNow().UtcDateTime, cancellationToken);
        if (!found.IsSuccess) return found.Error!;

        var student = found.Value!.Student;
        return new ActivationDetailsResponse(student.User.FullName, student.User.Email, student.School!.Name, student.Grade!.Value, student.ClassName!);
    }
}

/// <summary>Step 3 of school activation: choose a password. The account is then active and the student can sign in.</summary>
public sealed class CompleteActivationHandler(
    IValidator<CompleteActivationRequest> validator,
    IActivationInviteRepository invites,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<ActivationCompletedResponse>> HandleAsync(CompleteActivationRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;

        var now = clock.GetUtcNow().UtcDateTime;
        var found = await ActivationLookup.FindUsableAsync(invites, request, now, cancellationToken);
        if (!found.IsSuccess) return found.Error!;

        var invite = found.Value!;
        invite.Student.User.Activate(passwordHasher.Hash(request.Password!));
        if (invite.Student.Gender is null) StudentGender.Apply(invite.Student, request.Gender!.Value);
        invite.MarkUsed(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new ActivationCompletedResponse(invite.Student.User.Email);
    }
}

internal static class ActivationLookup
{
    public static async Task<Result<ActivationInvite>> FindUsableAsync(
        IActivationInviteRepository invites, ActivationKey key, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var invite = !string.IsNullOrWhiteSpace(key.Code)
            ? await invites.FindByCodeAsync(ActivationInvite.NormalizeCode(key.Code), cancellationToken)
            : await invites.FindByLinkTokenAsync(ActivationLinks.TokenFrom(key.Link!)!, cancellationToken);

        if (invite is null || invite.IsExpired(nowUtc) && !invite.IsUsed) return ActivationErrors.Invalid;
        if (invite.IsUsed || invite.Student.User.Status != UserStatus.PendingActivation) return ActivationErrors.AlreadyUsed;
        return invite;
    }
}
