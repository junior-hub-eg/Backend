using System.ComponentModel.DataAnnotations;

namespace JuniorHub.Infrastructure.Email;

/// <summary>SendGrid Web API configuration settings.</summary>
public sealed class SendGridOptions : IValidatableObject
{
    public const string SectionName = "Email:SendGrid";

    public bool Enabled { get; set; } = true;
    public string? ApiKey { get; set; }
    public string? FromEmail { get; set; }
    public string? FromName { get; set; } = "Junior Hub";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Enabled) yield break;

        if (string.IsNullOrWhiteSpace(ApiKey))
            yield return new ValidationResult("SendGrid ApiKey is required when SendGrid is enabled.", [nameof(ApiKey)]);
        if (string.IsNullOrWhiteSpace(FromEmail))
            yield return new ValidationResult("SendGrid FromEmail is required when SendGrid is enabled.", [nameof(FromEmail)]);
    }
}
