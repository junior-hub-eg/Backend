using JuniorHub.Domain.People;

namespace JuniorHub.Application.Abstractions;

/// <summary>Issues the access tokens students send as Bearer tokens.</summary>
public interface ITokenService
{
    AccessToken CreateAccessToken(User user, DateTime nowUtc);
}

public sealed record AccessToken(string Token, int ExpiresInSeconds);
