using System.ComponentModel.DataAnnotations;

namespace JuniorHub.Infrastructure.Email;

/// <summary>SMTP settings. Keep credentials in environment variables, never in appsettings files.</summary>
public sealed class SmtpOptions : IValidatableObject
{
    public const string SectionName = "Email:Smtp";

    public bool Enabled { get; init; }

    [Required, MinLength(1)] public string Host { get; init; } = "";
    [Range(1, 65535)] public int Port { get; init; } = 587;
    [Required, EmailAddress] public string From { get; init; } = "";
    public string? UserName { get; init; }
    public string? Password { get; init; }
    public bool EnableSsl { get; init; } = true;
    [Range(1, 120)] public int TimeoutSeconds { get; init; } = 30;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Enabled) yield break;

        if (string.IsNullOrWhiteSpace(UserName))
            yield return new ValidationResult("An SMTP username is required when SMTP is enabled.", [nameof(UserName)]);
        if (string.IsNullOrWhiteSpace(Password))
            yield return new ValidationResult("An SMTP password is required when SMTP is enabled.", [nameof(Password)]);
    }
}
