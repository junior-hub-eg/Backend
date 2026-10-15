using FluentValidation;

namespace JuniorHub.Application.Common;

internal static class ValidationExtensions
{
    /// <summary>Runs the validator and returns a VALIDATION_FAILED error with the messages per field, or null when valid.</summary>
    public static async Task<Error?> ValidateToErrorAsync<T>(this IValidator<T> validator, T request, CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);
        if (result.IsValid) return null;

        return Error.Validation(result.Errors
            .GroupBy(e => char.ToLowerInvariant(e.PropertyName[0]) + e.PropertyName[1..])
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray()));
    }
}
