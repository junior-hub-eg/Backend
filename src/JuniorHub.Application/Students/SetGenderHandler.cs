using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Students;

/// <summary>
/// A student from before the gender question (or a school student) says once whether they are a boy or a girl.
/// It cannot be changed afterwards from the app.
/// </summary>
public sealed class SetGenderHandler(
    IValidator<SetGenderRequest> validator, ICurrentStudent currentStudent, IStudentRepository students, IUnitOfWork unitOfWork, GetMeHandler me)
{
    public async Task<Result<MeResponse>> HandleAsync(SetGenderRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;

        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;
        if (student.Gender is not null) return GenderErrors.AlreadySet;

        StudentGender.Apply(student, request.Gender!.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await me.HandleAsync(cancellationToken);
    }
}

public sealed record SetGenderRequest(Gender? Gender);

public sealed class SetGenderRequestValidator : AbstractValidator<SetGenderRequest>
{
    public SetGenderRequestValidator() => RuleFor(x => x.Gender).ChooseGender();
}

public static class GenderRules
{
    /// <summary>Boy or girl must be chosen (sign-up, activation, the one-time question).</summary>
    public static IRuleBuilderOptions<T, Gender?> ChooseGender<T>(this IRuleBuilder<T, Gender?> rule) =>
        rule.NotNull().WithMessage("Choose boy or girl.").IsInEnum().WithMessage("Choose boy or girl.");
}

/// <summary>Saves the gender and makes sure the avatar is one of that gender's.</summary>
public static class StudentGender
{
    public static void Apply(Student student, Gender gender)
    {
        student.SetGender(gender);
        if (!ChangeAvatarHandler.IsFor(student.PhotoUrl, gender))
            student.PhotoUrl = ChangeAvatarHandler.PathOf(ChangeAvatarHandler.DefaultFor(gender));
    }
}

public static class GenderErrors
{
    public static readonly Error AlreadySet = new("GENDER_ALREADY_SET", "You have already chosen boy or girl.", ErrorType.Conflict);
}
