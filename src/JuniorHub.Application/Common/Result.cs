namespace JuniorHub.Application.Common;

/// <summary>Kinds of failure a use case can report. The Api maps each to an HTTP status (JH-SRS §5.1).</summary>
public enum ErrorType
{
    Validation,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict,
    Locked,
    TooManyRequests,

    /// <summary>The site is closed for maintenance (503).</summary>
    Unavailable,
}

/// <summary>
/// A failure with a stable <see cref="Code"/> (for example INVALID_CREDENTIALS) and a plain-language
/// <see cref="Message"/> the student can act on (NFR-10).
/// </summary>
public sealed record Error(string Code, string Message, ErrorType Type, IReadOnlyDictionary<string, object?>? Details = null)
{
    public static Error Validation(IReadOnlyDictionary<string, string[]> fieldErrors) =>
        new("VALIDATION_FAILED", "Please check the highlighted fields.", ErrorType.Validation,
            new Dictionary<string, object?> { ["errors"] = fieldErrors });
}

/// <summary>The outcome of a use case: a value or an <see cref="Error"/>.</summary>
public sealed class Result<T>
{
    private Result(T? value, Error? error)
    {
        Value = value;
        Error = error;
    }

    public T? Value { get; }
    public Error? Error { get; }
    public bool IsSuccess => Error is null;

    public static implicit operator Result<T>(T value) => new(value, null);
    public static implicit operator Result<T>(Error error) => new(default, error);
}
