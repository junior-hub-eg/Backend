using FluentValidation;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Auth.Registration;

/// <param name="Role">Student (the default), Mentor (a monitor) or Teacher (23 Oct 2026).</param>
/// <param name="TrackCode">Mentor only: the track they mentor.</param>
/// <param name="Title">Mentor only: job title, for example "Senior Frontend Engineer".</param>
/// <param name="SchoolId">Teacher only: their school.</param>
/// <param name="Subjects">Teacher only: the subjects they teach.</param>
/// <param name="Grades">Teacher only: the grades they teach, 1 to 12.</param>
public sealed record RegisterRequest(
    string? FullName,
    string? Phone,
    string? Email,
    string? Password,
    Gender? Gender,
    UserRole? Role = null,
    string? TrackCode = null,
    string? Title = null,
    int? YearsOfExperience = null,
    Guid? SchoolId = null,
    IReadOnlyList<SchoolSubject>? Subjects = null,
    IReadOnlyList<int>? Grades = null);

/// <summary>What the sign-up page offers: tracks for mentors, schools, subjects and grades for teachers.</summary>
public sealed record SignupOptionsDto(
    IReadOnlyList<SignupTrackDto> Tracks, IReadOnlyList<SignupSchoolDto> Schools, IReadOnlyList<SchoolSubject> Subjects, IReadOnlyList<int> Grades);

public sealed record SignupTrackDto(string Code, string Name);

public sealed record SignupSchoolDto(Guid Id, string Name, string? City);

/// <summary>Lookups and the profiles a mentor or teacher sign-up creates.</summary>
public interface ISignupRepository
{
    Task<Guid?> GetTrackIdAsync(string code, CancellationToken cancellationToken);
    Task<bool> SchoolExistsAsync(Guid schoolId, CancellationToken cancellationToken);
    Task<SignupOptionsDto> GetOptionsAsync(CancellationToken cancellationToken);
    void Add(object profile);
}

public sealed record ConfirmEmailRequest(string? Email, string? Code);

/// <summary>Which code to send again: after sign-up or after "Forgot password".</summary>
public sealed record ResendCodeRequest(string? Email, CodeFlow Flow);

public enum CodeFlow
{
    Signup,
    PasswordReset,
}

/// <summary>Where the code was sent, for the "Verify your email" page.</summary>
public sealed record CodeSentResponse(string Email);

public static class RegistrationErrors
{
    public static readonly Error EmailTaken = new("EMAIL_TAKEN",
        "An account with this email already exists. Please sign in.", ErrorType.Conflict);

    public static readonly Error TrackNotFound = new("TRACK_NOT_FOUND", "We could not find this track.", ErrorType.NotFound);

    public static readonly Error SchoolNotFound = new("SCHOOL_NOT_FOUND", "We could not find this school.", ErrorType.NotFound);
}

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.FullName).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Full name is required.")
            .Must(n => n!.Trim().Length >= 2).WithMessage("Full name is required.")
            .MaximumLength(150).WithMessage("Full name is too long.");

        // Same rule as the Register page.
        RuleFor(x => x.Phone).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Phone number is required.")
            .Matches(@"^\+?[0-9\s-]{8,15}$").WithMessage("Enter a valid phone number.");

        RuleFor(x => x.Email).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(256).WithMessage("Email is too long.")
            .EmailAddress().WithMessage("Enter a valid email address.");

        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.Gender).ChooseGender();

        RuleFor(x => x.Role)
            .Must(r => r is null or UserRole.Student or UserRole.Mentor or UserRole.Teacher)
            .WithMessage("Choose student, monitor or teacher.");

        When(x => x.Role == UserRole.Mentor, () =>
        {
            RuleFor(x => x.TrackCode).NotEmpty().WithMessage("Choose a track.");
            RuleFor(x => x.Title).NotEmpty().WithMessage("Title is required.").MaximumLength(100).WithMessage("Title is too long.");
            RuleFor(x => x.YearsOfExperience).NotNull().WithMessage("Years of experience is required.")
                .InclusiveBetween(0, 60).WithMessage("Years of experience is 0 to 60.");
        });

        When(x => x.Role == UserRole.Teacher, () =>
        {
            RuleFor(x => x.SchoolId).NotEmpty().WithMessage("Choose your school.");
            RuleFor(x => x.Subjects).NotEmpty().WithMessage("Choose at least one subject.");
            RuleForEach(x => x.Subjects).IsInEnum().WithMessage("Choose one of the subjects.");
            RuleFor(x => x.Grades).NotEmpty().WithMessage("Choose at least one grade.");
            RuleForEach(x => x.Grades).InclusiveBetween(1, 12).WithMessage("Grades are 1 to 12.");
        });
    }
}

public sealed class ConfirmEmailRequestValidator : AbstractValidator<ConfirmEmailRequest>
{
    public ConfirmEmailRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.").EmailAddress().WithMessage("Enter a valid email address.");
        RuleFor(x => x.Code).NotEmpty().WithMessage("Enter the 6-digit code.").Matches(@"^\d{6}$").WithMessage("Enter the 6-digit code.");
    }
}

public sealed class ResendCodeRequestValidator : AbstractValidator<ResendCodeRequest>
{
    public ResendCodeRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.").EmailAddress().WithMessage("Enter a valid email address.");
        RuleFor(x => x.Flow).IsInEnum();
    }
}
