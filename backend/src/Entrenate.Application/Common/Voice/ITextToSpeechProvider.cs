namespace Entrenate.Application.Common.Voice;

public enum TextToSpeechStatus
{
    Success = 0,
    InvalidProviderPayload = 1,
    AudioTooLarge = 2,
    Timeout = 3,
    ProviderUnavailable = 4,
    NotConfigured = 5,
    Canceled = 6
}

public sealed record TextToSpeechRequest(
    string Text,
    int TimeoutSeconds,
    long MaxResponseBytes);

public sealed class TextToSpeechResult : IDisposable, IAsyncDisposable
{
    public TextToSpeechResult(
        TextToSpeechStatus status,
        Stream? audioStream = null,
        string contentType = "audio/mpeg",
        long byteLength = 0,
        double timeToFirstByteMs = 0,
        double totalDurationMs = 0,
        int? providerStatusCode = null)
    {
        Status = status;
        AudioStream = audioStream;
        ContentType = contentType;
        ByteLength = byteLength;
        TimeToFirstByteMs = timeToFirstByteMs;
        TotalDurationMs = totalDurationMs;
        ProviderStatusCode = providerStatusCode;
    }

    public TextToSpeechStatus Status { get; }

    public Stream? AudioStream { get; }

    public string ContentType { get; }

    public long ByteLength { get; }

    public double TimeToFirstByteMs { get; }

    public double TotalDurationMs { get; }

    public int? ProviderStatusCode { get; }

    public void Dispose() => AudioStream?.Dispose();

    public ValueTask DisposeAsync() => AudioStream is not null
        ? AudioStream.DisposeAsync()
        : ValueTask.CompletedTask;
}

public interface ITextToSpeechProvider
{
    Task<TextToSpeechResult> SynthesizeAsync(
        TextToSpeechRequest request,
        CancellationToken cancellationToken = default);
}
