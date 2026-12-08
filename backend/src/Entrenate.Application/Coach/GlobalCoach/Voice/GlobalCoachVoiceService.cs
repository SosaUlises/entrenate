using System.Diagnostics;
using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Application.Common.Voice;
using Entrenate.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entrenate.Application.Coach.GlobalCoach.Voice;

public sealed class GlobalCoachVoiceService : IGlobalCoachVoiceService
{
    private readonly ISpeechToTextProvider _speechToTextProvider;
    private readonly ITextToSpeechProvider _textToSpeechProvider;
    private readonly IGlobalCoachConversationStore _conversationStore;
    private readonly ICurrentUserService _currentUserService;
    private readonly GlobalCoachVoiceOptions _options;
    private readonly ILogger<GlobalCoachVoiceService> _logger;

    public GlobalCoachVoiceService(
        ISpeechToTextProvider speechToTextProvider,
        ITextToSpeechProvider textToSpeechProvider,
        IGlobalCoachConversationStore conversationStore,
        ICurrentUserService currentUserService,
        IOptions<GlobalCoachVoiceOptions> options,
        ILogger<GlobalCoachVoiceService> logger)
    {
        _speechToTextProvider = speechToTextProvider;
        _textToSpeechProvider = textToSpeechProvider;
        _conversationStore = conversationStore;
        _currentUserService = currentUserService;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<GlobalCoachVoiceTranscriptionResult> TranscribeAsync(
        GlobalCoachVoiceTranscriptionRequest request,
        CancellationToken cancellationToken = default)
    {
        var startedAt = Stopwatch.GetTimestamp();

        if (!_options.Enabled)
        {
            GlobalCoachDiagnostics.RecordVoiceStt("feature_disabled", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds, 0);
            return new GlobalCoachVoiceTranscriptionResult(GlobalCoachVoiceTranscriptionStatus.FeatureDisabled);
        }

        var userId = RequireAuthenticatedUserId();
        _ = userId; // Ownership/auth verified; never logged or forwarded to provider.

        if (request.ByteLength < _options.MinAudioBytes)
        {
            GlobalCoachDiagnostics.RecordVoiceStt("empty_audio", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds, request.ByteLength);
            return new GlobalCoachVoiceTranscriptionResult(GlobalCoachVoiceTranscriptionStatus.EmptyAudio);
        }

        if (request.ByteLength > _options.MaxAudioBytes)
        {
            GlobalCoachDiagnostics.RecordVoiceStt("audio_too_large", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds, request.ByteLength);
            return new GlobalCoachVoiceTranscriptionResult(GlobalCoachVoiceTranscriptionStatus.AudioTooLarge);
        }

        if (request.ClientDurationMs.HasValue &&
            request.ClientDurationMs.Value > _options.ServerMaxDurationSeconds * 1000)
        {
            GlobalCoachDiagnostics.RecordVoiceStt("audio_too_long_client_hint", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds, request.ByteLength);
            return new GlobalCoachVoiceTranscriptionResult(GlobalCoachVoiceTranscriptionStatus.AudioTooLong);
        }

        if (!AudioSignatureValidator.IsAllowedMediaType(request.MediaType) ||
            !await AudioSignatureValidator.MatchesAsync(request.AudioStream, request.MediaType, cancellationToken))
        {
            GlobalCoachDiagnostics.RecordVoiceStt("unsupported_audio", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds, request.ByteLength);
            return new GlobalCoachVoiceTranscriptionResult(GlobalCoachVoiceTranscriptionStatus.UnsupportedAudio);
        }

        SpeechToTextResult providerResult;
        try
        {
            providerResult = await _speechToTextProvider.TranscribeAsync(
                new SpeechToTextRequest(
                    request.AudioStream,
                    request.MediaType,
                    request.ByteLength,
                    "es",
                    _options.ServerMaxDurationSeconds,
                    _options.SttTimeoutSeconds),
                cancellationToken);
        }
        catch (AiProviderException ex)
        {
            var status = MapAiProviderFailureToStt(ex.Failure);
            GlobalCoachDiagnostics.RecordVoiceStt(
                status.ToString().ToLowerInvariant(),
                Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds,
                request.ByteLength);
            return new GlobalCoachVoiceTranscriptionResult(status);
        }

        var elapsedMs = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;

        if (providerResult.Status == SpeechToTextStatus.Success)
        {
            var text = providerResult.Text.Trim();
            if (IsEmptyOrPunctuationOnly(text))
            {
                GlobalCoachDiagnostics.RecordVoiceStt("empty_transcript", elapsedMs, request.ByteLength);
                return new GlobalCoachVoiceTranscriptionResult(GlobalCoachVoiceTranscriptionStatus.EmptyTranscript);
            }

            // Do NOT silently truncate text exceeding GlobalCoachPersistenceOptions.MaxUserMessageChars:
            // preserve user constraints verbatim so frontend can open TranscriptReview before sending.
            GlobalCoachDiagnostics.RecordVoiceStt("success", elapsedMs, request.ByteLength);
            return new GlobalCoachVoiceTranscriptionResult(GlobalCoachVoiceTranscriptionStatus.Success, text);
        }

        var mappedStatus = providerResult.Status switch
        {
            SpeechToTextStatus.UnsupportedAudio => GlobalCoachVoiceTranscriptionStatus.UnsupportedAudio,
            SpeechToTextStatus.AudioTooLong => GlobalCoachVoiceTranscriptionStatus.AudioTooLong,
            SpeechToTextStatus.EmptyTranscript => GlobalCoachVoiceTranscriptionStatus.EmptyTranscript,
            SpeechToTextStatus.InvalidDuration => GlobalCoachVoiceTranscriptionStatus.InvalidDuration,
            SpeechToTextStatus.Timeout => GlobalCoachVoiceTranscriptionStatus.Timeout,
            SpeechToTextStatus.Canceled => GlobalCoachVoiceTranscriptionStatus.Canceled,
            _ => GlobalCoachVoiceTranscriptionStatus.ProviderUnavailable
        };

        GlobalCoachDiagnostics.RecordVoiceStt(mappedStatus.ToString().ToLowerInvariant(), elapsedMs, request.ByteLength);
        return new GlobalCoachVoiceTranscriptionResult(mappedStatus);
    }

    public async Task<GlobalCoachVoiceSpeechResult> SynthesizeTurnSpeechAsync(
        Guid conversationId,
        Guid turnId,
        CancellationToken cancellationToken = default)
    {
        var startedAt = Stopwatch.GetTimestamp();

        if (!_options.Enabled)
        {
            GlobalCoachDiagnostics.RecordVoiceTts("feature_disabled", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            return new GlobalCoachVoiceSpeechResult(GlobalCoachVoiceSpeechStatus.FeatureDisabled);
        }

        var userId = RequireAuthenticatedUserId();

        if (conversationId == Guid.Empty || turnId == Guid.Empty)
        {
            GlobalCoachDiagnostics.RecordVoiceTts("turn_not_found", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            return new GlobalCoachVoiceSpeechResult(GlobalCoachVoiceSpeechStatus.TurnNotFound);
        }

        var turn = await _conversationStore.GetTurnForSpeechAsync(
            conversationId,
            turnId,
            userId,
            cancellationToken);

        if (turn is null)
        {
            GlobalCoachDiagnostics.RecordVoiceTts("turn_not_found", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            return new GlobalCoachVoiceSpeechResult(GlobalCoachVoiceSpeechStatus.TurnNotFound);
        }

        if (turn.Estado != EstadoTurnoConversacionalCoach.Completado)
        {
            GlobalCoachDiagnostics.RecordVoiceTts("turn_not_completed", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            return new GlobalCoachVoiceSpeechResult(GlobalCoachVoiceSpeechStatus.TurnNotCompleted);
        }

        var normalized = GlobalCoachSpeechTextNormalizer.Normalize(turn.RespuestaCoach, _options.MaxSpokenChars);
        if (normalized.IsEmpty)
        {
            GlobalCoachDiagnostics.RecordVoiceTts("empty_response", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            return new GlobalCoachVoiceSpeechResult(GlobalCoachVoiceSpeechStatus.EmptyResponse);
        }

        if (normalized.ExceedsMaxLength)
        {
            // Explicit policy: NEVER truncate Coach responses or drop warnings.
            GlobalCoachDiagnostics.RecordVoiceTts("text_too_long", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            return new GlobalCoachVoiceSpeechResult(GlobalCoachVoiceSpeechStatus.TextTooLong);
        }

        TextToSpeechResult providerResult;
        try
        {
            providerResult = await _textToSpeechProvider.SynthesizeAsync(
                new TextToSpeechRequest(
                    normalized.Text,
                    _options.TtsTimeoutSeconds,
                    _options.MaxTtsAudioBytes),
                cancellationToken);
        }
        catch (AiProviderException ex)
        {
            var status = MapAiProviderFailureToTts(ex.Failure);
            GlobalCoachDiagnostics.RecordVoiceTts(
                status.ToString().ToLowerInvariant(),
                Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            return new GlobalCoachVoiceSpeechResult(status);
        }

        var totalElapsedMs = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;

        if (providerResult.Status == TextToSpeechStatus.Success && providerResult.AudioStream is not null)
        {
            GlobalCoachDiagnostics.RecordVoiceTts(
                "success",
                totalElapsedMs,
                providerResult.TimeToFirstByteMs,
                providerResult.ByteLength);

            return new GlobalCoachVoiceSpeechResult(
                GlobalCoachVoiceSpeechStatus.Success,
                providerResult.AudioStream,
                providerResult.ContentType,
                providerResult.ByteLength);
        }

        providerResult.Dispose();

        var mappedStatus = providerResult.Status switch
        {
            TextToSpeechStatus.AudioTooLarge => GlobalCoachVoiceSpeechStatus.AudioTooLarge,
            TextToSpeechStatus.Timeout => GlobalCoachVoiceSpeechStatus.Timeout,
            TextToSpeechStatus.Canceled => GlobalCoachVoiceSpeechStatus.Canceled,
            _ => GlobalCoachVoiceSpeechStatus.ProviderUnavailable
        };

        if (mappedStatus == GlobalCoachVoiceSpeechStatus.ProviderUnavailable)
        {
            _logger.LogWarning("Global Coach TTS provider returned {ProviderStatus}.", providerResult.Status);
        }

        GlobalCoachDiagnostics.RecordVoiceTts(
            mappedStatus.ToString().ToLowerInvariant(),
            totalElapsedMs,
            providerResult.TimeToFirstByteMs);

        return new GlobalCoachVoiceSpeechResult(mappedStatus);
    }

    private string RequireAuthenticatedUserId()
    {
        var userId = _currentUserService.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedAccessException("Usuario no autenticado.");

        return userId;
    }

    private static bool IsEmptyOrPunctuationOnly(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return true;

        return !text.Any(char.IsLetterOrDigit);
    }

    private static GlobalCoachVoiceTranscriptionStatus MapAiProviderFailureToStt(AiProviderFailure failure)
        => failure switch
        {
            AiProviderFailure.Timeout => GlobalCoachVoiceTranscriptionStatus.Timeout,
            AiProviderFailure.LocalLimit => GlobalCoachVoiceTranscriptionStatus.RateLimited,
            _ => GlobalCoachVoiceTranscriptionStatus.ProviderUnavailable
        };

    private static GlobalCoachVoiceSpeechStatus MapAiProviderFailureToTts(AiProviderFailure failure)
        => failure switch
        {
            AiProviderFailure.Timeout => GlobalCoachVoiceSpeechStatus.Timeout,
            AiProviderFailure.LocalLimit => GlobalCoachVoiceSpeechStatus.RateLimited,
            _ => GlobalCoachVoiceSpeechStatus.ProviderUnavailable
        };
}
