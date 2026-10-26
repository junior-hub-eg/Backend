using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Auth;
using JuniorHub.Application.Auth.Registration;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Admin;

/// <param name="Phone">Optional; the student can add it later.</param>
public sealed record AddStudentRequest(string? FullName, string? Email, string? Password, Gender? Gender, string? Phone = null);

public sealed class AddStudentRequestValidator : AbstractValidator<AddStudentRequest>
{
    public AddStudentRequestValidator()
    {
        RuleFor(x => x.FullName).Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length <= 100).WithMessage("Write the student's name, up to 100 characters.");
        RuleFor(x => x.Email).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(256).WithMessage("Email is too long.")
            .EmailAddress().WithMessage("Enter a valid email address.");
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.Gender).NotNull().WithMessage("Choose boy or girl.");
        RuleFor(x => x.Phone).MaximumLength(30);
    }
}

/// <summary>
/// "Add Student" on the admin's Student Management page: an independent student account that is active right away
/// (the admin sets the first password, so there is no email code), as if the student had signed up and confirmed.
/// </summary>
public sealed class AddStudentHandler(
    IValidator<AddStudentRequest> validator,
    IUserRepository users,
    IStudentRepository students,
    IPasswordHasher passwordHasher,
    IAdminRepository admin,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<AdminStudentDetailDto>> HandleAsync(AddStudentRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        if (await users.FindByEmailAsync(request.Email!, cancellationToken) is not null) return RegistrationErrors.EmailTaken;

        var now = clock.GetUtcNow().UtcDateTime;
        var user = User.Register(Guid.NewGuid(), request.Email!, passwordHasher.Hash(request.Password!), request.FullName!.Trim(),
            request.Phone ?? "", now);
        user.ConfirmEmail();
        users.Add(user);
        var student = Student.CreateIndependent(user.Id, Guid.NewGuid());
        StudentGender.Apply(student, request.Gender!.Value);
        students.Add(student);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return (await admin.GetStudentAsync(user.Id, now, cancellationToken))!;
    }
}
