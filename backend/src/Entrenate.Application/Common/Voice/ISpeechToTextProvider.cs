namespace Entrenate.Application.Common.Voice;

public enum SpeechToTextStatus
{
    Success = 0,
    UnsupportedAudio = 1,
    AudioTooLong = 2,
    EmptyTranscript = 3,
    InvalidDuration = 4,
    Timeout = 5,
    ProviderUnavailable = 6,
    Canceled = 7
}

public sealed record SpeechToTextRequest(
    Stream Content,
    string MediaType,
    long ByteLength,
    string Locale,
    double MaxDurationSeconds,
    int TimeoutSeconds,
    Guid? CorrelationId = null);

public sealed record SpeechToTextResult(
    string Text,
    string? DetectedLocale,
    double? DurationSeconds,
    SpeechToTextStatus Status);

public interface ISpeechToTextProvider
{
    Task<SpeechToTextResult> TranscribeAsync(
        SpeechToTextRequest request,
        CancellationToken cancellationToken = default);
}
