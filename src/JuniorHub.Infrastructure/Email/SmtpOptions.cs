using System.ComponentModel.DataAnnotations;

namespace JuniorHub.Infrastructure.Email;

/// <summary>SMTP settings. Keep credentials in environment variables, never in appsettings files.</summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Email:Smtp";

    public bool Enabled { get; init; }

    [Required, MinLength(1)] public string Host { get; init; } = "";
    [Range(1, 65535)] public int Port { get; init; } = 587;
    [Required, EmailAddress] public string From { get; init; } = "";

    /// <summary>The name students see next to the sender address.</summary>
    public string FromName { get; init; } = "Junior Hub";
    public string? UserName { get; init; }
    public string? Password { get; init; }
    public bool EnableSsl { get; init; } = true;

    [Range(1, 120)] public int TimeoutSeconds { get; init; } = 15;
}
