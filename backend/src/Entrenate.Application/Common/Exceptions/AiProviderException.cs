namespace Entrenate.Application.Common.Exceptions;

public enum AiProviderFailure
{
    LocalLimit,
    ProviderRateLimited,
    ProviderAuthorizationFailed,
    ProviderUnavailable,
    Timeout
}

public sealed class AiProviderException(AiProviderFailure failure, TimeSpan? retryAfter = null)
    : Exception("No se pudo completar la operación de Coach.")
{
    public AiProviderFailure Failure { get; } = failure;
    public TimeSpan? RetryAfter { get; } = retryAfter;
}
