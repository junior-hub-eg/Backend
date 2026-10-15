namespace JuniorHub.Domain.Common;

/// <summary>
/// A business rule was broken. <see cref="Code"/> matches the error codes the API returns
/// in ProblemDetails (JH-SRS §5.1), for example INVALID_TRANSITION.
/// </summary>
public sealed class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
