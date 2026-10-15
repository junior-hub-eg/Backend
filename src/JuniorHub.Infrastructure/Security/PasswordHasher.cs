using JuniorHub.Domain.People;
using Microsoft.AspNetCore.Identity;
using IPasswordHasher = JuniorHub.Application.Abstractions.IPasswordHasher;

namespace JuniorHub.Infrastructure.Security;

/// <summary>Uses the ASP.NET Core Identity hasher (PBKDF2), as JH-SRS §3.2 requires, without the Identity tables.</summary>
internal sealed class PasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(null!, password);

    public bool Verify(string passwordHash, string password) =>
        _hasher.VerifyHashedPassword(null!, passwordHash, password) != PasswordVerificationResult.Failed;
}
