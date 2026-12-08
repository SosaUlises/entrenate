using Entrenate.Domain.Enums;

namespace Entrenate.Application.Coach.GlobalCoach.Voice;

public sealed record GlobalCoachVoiceTranscriptionRequest(
    Stream AudioStream,
    string MediaType,
    long ByteLength,
    int? ClientDurationMs);

public enum GlobalCoachVoiceTranscriptionStatus
{
    Success = 0,
    FeatureDisabled = 1,
    EmptyAudio = 2,
    AudioTooLarge = 3,
    UnsupportedAudio = 4,
    AudioTooLong = 5,
    EmptyTranscript = 6,
    InvalidDuration = 7,
    Timeout = 8,
    RateLimited = 9,
    ProviderUnavailable = 10,
    Canceled = 11
}

public sealed record GlobalCoachVoiceTranscriptionResult(
    GlobalCoachVoiceTranscriptionStatus Status,
    string Text = "");

public sealed record GlobalCoachVoiceTranscriptionResponseDto(string Text);

public sealed record GlobalCoachSpeakableTurnDto(
    Guid ConversationId,
    Guid TurnId,
    EstadoTurnoConversacionalCoach Estado,
    string? RespuestaCoach);

public enum GlobalCoachVoiceSpeechStatus
{
    Success = 0,
    FeatureDisabled = 1,
    TurnNotFound = 2,
    TurnNotCompleted = 3,
    EmptyResponse = 4,
    TextTooLong = 5,
    AudioTooLarge = 6,
    Timeout = 7,
    RateLimited = 8,
    ProviderUnavailable = 9,
    Canceled = 10
}

public sealed class GlobalCoachVoiceSpeechResult : IDisposable, IAsyncDisposable
{
    public GlobalCoachVoiceSpeechResult(
        GlobalCoachVoiceSpeechStatus status,
        Stream? audioStream = null,
        string contentType = "audio/mpeg",
        long byteLength = 0)
    {
        Status = status;
        AudioStream = audioStream;
        ContentType = contentType;
        ByteLength = byteLength;
    }

    public GlobalCoachVoiceSpeechStatus Status { get; }

    public Stream? AudioStream { get; }

    public string ContentType { get; }

    public long ByteLength { get; }

    public void Dispose() => AudioStream?.Dispose();

    public ValueTask DisposeAsync() => AudioStream is not null
        ? AudioStream.DisposeAsync()
        : ValueTask.CompletedTask;
}

public interface IGlobalCoachVoiceService
{
    Task<GlobalCoachVoiceTranscriptionResult> TranscribeAsync(
        GlobalCoachVoiceTranscriptionRequest request,
        CancellationToken cancellationToken = default);

    Task<GlobalCoachVoiceSpeechResult> SynthesizeTurnSpeechAsync(
        Guid conversationId,
        Guid turnId,
        CancellationToken cancellationToken = default);
}
