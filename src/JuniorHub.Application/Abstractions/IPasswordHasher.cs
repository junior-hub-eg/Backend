namespace JuniorHub.Application.Abstractions;

/// <summary>Hashes and checks student passwords. Passwords are never stored or logged in plain text.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string passwordHash, string password);
}
