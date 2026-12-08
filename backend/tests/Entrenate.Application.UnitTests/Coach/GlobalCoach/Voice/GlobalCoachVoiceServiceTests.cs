using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.GlobalCoach.Voice;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Application.Common.Voice;
using Entrenate.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.GlobalCoach.Voice;

public sealed class GlobalCoachVoiceServiceTests
{
    private static byte[] ValidWebmBytes(int size = 2048)
    {
        var bytes = new byte[size];
        bytes[0] = 0x1A;
        bytes[1] = 0x45;
        bytes[2] = 0xDF;
        bytes[3] = 0xA3;
        return bytes;
    }

    private static byte[] ValidMp4Bytes(int size = 2048)
    {
        var bytes = new byte[size];
        bytes[4] = (byte)'f';
        bytes[5] = (byte)'t';
        bytes[6] = (byte)'y';
        bytes[7] = (byte)'p';
        return bytes;
    }

    private static GlobalCoachVoiceService CreateService(
        FakeSttProvider? stt = null,
        FakeTtsProvider? tts = null,
        FakeConversationStore? store = null,
        string? userId = "user-1",
        GlobalCoachVoiceOptions? options = null)
    {
        var effectiveOptions = options ?? new GlobalCoachVoiceOptions { Enabled = true };
        return new GlobalCoachVoiceService(
            stt ?? new FakeSttProvider(),
            tts ?? new FakeTtsProvider(),
            store ?? new FakeConversationStore(),
            new FakeCurrentUserService(userId),
            Options.Create(effectiveOptions),
            NullLogger<GlobalCoachVoiceService>.Instance);
    }

    // --- Options & Signature Tests ---

    [Fact]
    public void Options_DefaultsAreDisabledAndWithinApprovedLimits()
    {
        var defaults = new GlobalCoachVoiceOptions();

        Assert.False(defaults.Enabled);
        Assert.Equal(1024L, defaults.MinAudioBytes);
        Assert.Equal(3L * 1024L * 1024L, defaults.MaxAudioBytes);
        Assert.Equal(30, defaults.ClientMaxDurationSeconds);
        Assert.Equal(35, defaults.ServerMaxDurationSeconds);
        Assert.Equal(12, defaults.SttTimeoutSeconds);
        Assert.Equal(600, defaults.MaxSpokenChars);
        Assert.Equal(15, defaults.TtsTimeoutSeconds);
        Assert.Empty(GlobalCoachVoiceOptions.Validate(defaults));
    }

    [Fact]
    public void Options_RejectsInvalidRanges()
    {
        var invalid = new GlobalCoachVoiceOptions
        {
            MinAudioBytes = 4,
            MaxAudioBytes = 2,
            ClientMaxDurationSeconds = 40,
            ServerMaxDurationSeconds = 30,
            MaxSpokenChars = 10,
            MaxTtsAudioBytes = 100
        };

        var errors = GlobalCoachVoiceOptions.Validate(invalid);
        Assert.True(errors.Count >= 5);
    }

    [Fact]
    public void Options_RejectsMaxAudioBytesAboveAbsoluteHttpCeiling()
    {
        var aboveCeiling = new GlobalCoachVoiceOptions
        {
            MaxAudioBytes = 4L * 1024L * 1024L,
            MultipartOverheadBytes = 64L * 1024L
        };

        var errors = GlobalCoachVoiceOptions.Validate(aboveCeiling);
        Assert.NotEmpty(errors);
        Assert.Contains(errors, e => e.Contains("MaxAudioBytes"));
    }

    [Theory]
    [InlineData("audio/webm")]
    [InlineData("audio/webm;codecs=opus")]
    [InlineData("audio/ogg")]
    [InlineData("audio/mp4")]
    [InlineData("audio/m4a")]
    [InlineData("audio/wav")]
    [InlineData("audio/aac")]
    [InlineData("audio/mpeg")]
    [InlineData("audio/mp3")]
    public void AudioSignatureValidator_AllowsSupportedMediaTypes(string mediaType)
    {
        Assert.True(AudioSignatureValidator.IsAllowedMediaType(mediaType));
    }

    [Fact]
    public async Task AudioSignatureValidator_RejectsTruncatedAndMismatchedFiles()
    {
        using var truncated = new MemoryStream(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 });
        Assert.False(await AudioSignatureValidator.MatchesAsync(truncated, "audio/webm", CancellationToken.None));

        using var webmStream = new MemoryStream(ValidWebmBytes());
        Assert.True(await AudioSignatureValidator.MatchesAsync(webmStream, "audio/webm;codecs=opus", CancellationToken.None));
        Assert.Equal(0, webmStream.Position);
        Assert.False(await AudioSignatureValidator.MatchesAsync(webmStream, "audio/mp4", CancellationToken.None));
        Assert.False(await AudioSignatureValidator.MatchesAsync(webmStream, "audio/flac", CancellationToken.None));
    }

    // --- STT Tests ---

    [Fact]
    public async Task TranscribeAsync_WhenFeatureDisabled_ReturnsFeatureDisabledWithZeroProviderCalls()
    {
        var stt = new FakeSttProvider();
        var service = CreateService(stt: stt, options: new GlobalCoachVoiceOptions { Enabled = false });
        using var stream = new MemoryStream(ValidWebmBytes());

        var result = await service.TranscribeAsync(
            new GlobalCoachVoiceTranscriptionRequest(stream, "audio/webm", stream.Length, 3000));

        Assert.Equal(GlobalCoachVoiceTranscriptionStatus.FeatureDisabled, result.Status);
        Assert.Equal(0, stt.CallCount);
    }

    [Fact]
    public async Task TranscribeAsync_WhenUnauthenticated_ThrowsUnauthorizedWithZeroProviderCalls()
    {
        var stt = new FakeSttProvider();
        var service = CreateService(stt: stt, userId: null);
        using var stream = new MemoryStream(ValidWebmBytes());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.TranscribeAsync(new GlobalCoachVoiceTranscriptionRequest(stream, "audio/webm", stream.Length, 3000)));
        Assert.Equal(0, stt.CallCount);
    }

    [Fact]
    public async Task TranscribeAsync_WhenAudioBelowMinimum_ReturnsEmptyAudioWithZeroProviderCalls()
    {
        var stt = new FakeSttProvider();
        var service = CreateService(stt: stt);
        using var stream = new MemoryStream(ValidWebmBytes(512));

        var result = await service.TranscribeAsync(
            new GlobalCoachVoiceTranscriptionRequest(stream, "audio/webm", stream.Length, 1000));

        Assert.Equal(GlobalCoachVoiceTranscriptionStatus.EmptyAudio, result.Status);
        Assert.Equal(0, stt.CallCount);
    }

    [Fact]
    public async Task TranscribeAsync_WhenAudioAboveMaximum_ReturnsAudioTooLargeWithZeroProviderCalls()
    {
        var stt = new FakeSttProvider();
        var service = CreateService(stt: stt);
        using var stream = new MemoryStream(ValidWebmBytes(2048));

        var result = await service.TranscribeAsync(
            new GlobalCoachVoiceTranscriptionRequest(stream, "audio/webm", 3L * 1024L * 1024L + 1, 10000));

        Assert.Equal(GlobalCoachVoiceTranscriptionStatus.AudioTooLarge, result.Status);
        Assert.Equal(0, stt.CallCount);
    }

    [Fact]
    public async Task TranscribeAsync_WhenSignatureOrMimeInvalid_ReturnsUnsupportedAudioWithZeroProviderCalls()
    {
        var stt = new FakeSttProvider();
        var service = CreateService(stt: stt);
        using var stream = new MemoryStream(ValidMp4Bytes());

        var mismatch = await service.TranscribeAsync(
            new GlobalCoachVoiceTranscriptionRequest(stream, "audio/webm", stream.Length, 2000));
        Assert.Equal(GlobalCoachVoiceTranscriptionStatus.UnsupportedAudio, mismatch.Status);

        stream.Position = 0;
        var unsupported = await service.TranscribeAsync(
            new GlobalCoachVoiceTranscriptionRequest(stream, "application/octet-stream", stream.Length, 2000));
        Assert.Equal(GlobalCoachVoiceTranscriptionStatus.UnsupportedAudio, unsupported.Status);

        Assert.Equal(0, stt.CallCount);
    }

    [Fact]
    public async Task TranscribeAsync_WhenClientDurationExceedsServerMax_RejectsBeforeProvider()
    {
        var stt = new FakeSttProvider();
        var service = CreateService(stt: stt);
        using var stream = new MemoryStream(ValidWebmBytes());

        var result = await service.TranscribeAsync(
            new GlobalCoachVoiceTranscriptionRequest(stream, "audio/webm", stream.Length, 36_000));

        Assert.Equal(GlobalCoachVoiceTranscriptionStatus.AudioTooLong, result.Status);
        Assert.Equal(0, stt.CallCount);
    }

    [Fact]
    public async Task TranscribeAsync_WhenValid_ReturnsFullTextEvenAbove500CharsWithoutSilentTruncation()
    {
        var longTranscript = "Quiero entrenar 3 días por semana pero sin sentadillas y sin press militar por molestia en el hombro. "
            + new string('a', 460);
        Assert.True(longTranscript.Length > 500);

        var stt = new FakeSttProvider
        {
            NextResult = new SpeechToTextResult(longTranscript, "es", 14.5, SpeechToTextStatus.Success)
        };
        var service = CreateService(stt: stt);
        using var stream = new MemoryStream(ValidWebmBytes());

        var result = await service.TranscribeAsync(
            new GlobalCoachVoiceTranscriptionRequest(stream, "audio/webm;codecs=opus", stream.Length, null));

        Assert.Equal(GlobalCoachVoiceTranscriptionStatus.Success, result.Status);
        Assert.Equal(longTranscript, result.Text);
        Assert.Equal(1, stt.CallCount);
        Assert.Equal(35, stt.LastRequest?.MaxDurationSeconds);
        Assert.Equal(12, stt.LastRequest?.TimeoutSeconds);
    }

    [Theory]
    [InlineData(SpeechToTextStatus.AudioTooLong, GlobalCoachVoiceTranscriptionStatus.AudioTooLong)]
    [InlineData(SpeechToTextStatus.EmptyTranscript, GlobalCoachVoiceTranscriptionStatus.EmptyTranscript)]
    [InlineData(SpeechToTextStatus.InvalidDuration, GlobalCoachVoiceTranscriptionStatus.InvalidDuration)]
    [InlineData(SpeechToTextStatus.Timeout, GlobalCoachVoiceTranscriptionStatus.Timeout)]
    [InlineData(SpeechToTextStatus.Canceled, GlobalCoachVoiceTranscriptionStatus.Canceled)]
    [InlineData(SpeechToTextStatus.ProviderUnavailable, GlobalCoachVoiceTranscriptionStatus.ProviderUnavailable)]
    public async Task TranscribeAsync_MapsProviderOutcomes(
        SpeechToTextStatus providerStatus,
        GlobalCoachVoiceTranscriptionStatus expected)
    {
        var stt = new FakeSttProvider
        {
            NextResult = new SpeechToTextResult(string.Empty, null, null, providerStatus)
        };
        var service = CreateService(stt: stt);
        using var stream = new MemoryStream(ValidWebmBytes());

        var result = await service.TranscribeAsync(
            new GlobalCoachVoiceTranscriptionRequest(stream, "audio/webm", stream.Length, 5000));

        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public async Task TranscribeAsync_WhenPunctuationOnly_ReturnsEmptyTranscript()
    {
        var stt = new FakeSttProvider
        {
            NextResult = new SpeechToTextResult("... ?! ", "es", 2.0, SpeechToTextStatus.Success)
        };
        var service = CreateService(stt: stt);
        using var stream = new MemoryStream(ValidWebmBytes());

        var result = await service.TranscribeAsync(
            new GlobalCoachVoiceTranscriptionRequest(stream, "audio/webm", stream.Length, 2000));

        Assert.Equal(GlobalCoachVoiceTranscriptionStatus.EmptyTranscript, result.Status);
    }

    [Fact]
    public async Task TranscribeAsync_WhenAiProviderThrowsLocalLimit_ReturnsRateLimited()
    {
        var stt = new FakeSttProvider { NextException = new AiProviderException(AiProviderFailure.LocalLimit) };
        var service = CreateService(stt: stt);
        using var stream = new MemoryStream(ValidWebmBytes());

        var result = await service.TranscribeAsync(
            new GlobalCoachVoiceTranscriptionRequest(stream, "audio/webm", stream.Length, 2000));

        Assert.Equal(GlobalCoachVoiceTranscriptionStatus.RateLimited, result.Status);
    }

    // --- TTS Tests ---

    [Fact]
    public async Task SynthesizeTurnSpeechAsync_WhenFeatureDisabled_ReturnsFeatureDisabledWithZeroStoreOrProviderCalls()
    {
        var tts = new FakeTtsProvider();
        var store = new FakeConversationStore();
        var service = CreateService(tts: tts, store: store, options: new GlobalCoachVoiceOptions { Enabled = false });

        using var result = await service.SynthesizeTurnSpeechAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(GlobalCoachVoiceSpeechStatus.FeatureDisabled, result.Status);
        Assert.Equal(0, store.SpeechLookupCalls);
        Assert.Equal(0, tts.CallCount);
    }

    [Fact]
    public async Task SynthesizeTurnSpeechAsync_WhenTurnCompletedAndOwned_NormalizesAndSynthesizes()
    {
        var convId = Guid.NewGuid();
        var turnId = Guid.NewGuid();
        var store = new FakeConversationStore
        {
            TurnForSpeech = new GlobalCoachSpeakableTurnDto(
                convId,
                turnId,
                EstadoTurnoConversacionalCoach.Completado,
                "**No subas el peso hoy.** Hacé 3x10 con 50 kg y RIR 2.")
        };
        var tts = new FakeTtsProvider();
        var service = CreateService(tts: tts, store: store, userId: "owner-1");

        using var result = await service.SynthesizeTurnSpeechAsync(convId, turnId);

        Assert.Equal(GlobalCoachVoiceSpeechStatus.Success, result.Status);
        Assert.NotNull(result.AudioStream);
        Assert.Equal("audio/mpeg", result.ContentType);
        Assert.Equal(1, tts.CallCount);
        Assert.Equal("No subas el peso hoy. Hacé 3x10 con 50 kg y RIR 2.", tts.LastRequest?.Text);
        Assert.Equal(GlobalCoachVoiceOptions.DefaultMaxTtsAudioBytes, tts.LastRequest?.MaxResponseBytes);
    }

    [Fact]
    public async Task SynthesizeTurnSpeechAsync_WhenTurnNotFoundOrOtherUser_ReturnsTurnNotFound()
    {
        var tts = new FakeTtsProvider();
        var store = new FakeConversationStore { TurnForSpeech = null };
        var service = CreateService(tts: tts, store: store);

        using var result = await service.SynthesizeTurnSpeechAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(GlobalCoachVoiceSpeechStatus.TurnNotFound, result.Status);
        Assert.Equal(0, tts.CallCount);
    }

    [Theory]
    [InlineData(EstadoTurnoConversacionalCoach.Procesando)]
    [InlineData(EstadoTurnoConversacionalCoach.Fallido)]
    public async Task SynthesizeTurnSpeechAsync_WhenTurnNotCompleted_ReturnsTurnNotCompleted(
        EstadoTurnoConversacionalCoach state)
    {
        var convId = Guid.NewGuid();
        var turnId = Guid.NewGuid();
        var store = new FakeConversationStore
        {
            TurnForSpeech = new GlobalCoachSpeakableTurnDto(convId, turnId, state, "Respuesta parcial")
        };
        var tts = new FakeTtsProvider();
        var service = CreateService(tts: tts, store: store);

        using var result = await service.SynthesizeTurnSpeechAsync(convId, turnId);

        Assert.Equal(GlobalCoachVoiceSpeechStatus.TurnNotCompleted, result.Status);
        Assert.Equal(0, tts.CallCount);
    }

    [Fact]
    public async Task SynthesizeTurnSpeechAsync_WhenTextExceedsMaxSpokenChars_ReturnsTextTooLongWithoutTruncationOrProviderCall()
    {
        var convId = Guid.NewGuid();
        var turnId = Guid.NewGuid();
        var longReply = string.Join(' ', Enumerable.Repeat("Advertencia: no realices press tras nuca con 40 kg.", 16));
        var store = new FakeConversationStore
        {
            TurnForSpeech = new GlobalCoachSpeakableTurnDto(convId, turnId, EstadoTurnoConversacionalCoach.Completado, longReply)
        };
        var tts = new FakeTtsProvider();
        var service = CreateService(tts: tts, store: store);

        using var result = await service.SynthesizeTurnSpeechAsync(convId, turnId);

        Assert.Equal(GlobalCoachVoiceSpeechStatus.TextTooLong, result.Status);
        Assert.Equal(0, tts.CallCount);
    }

    [Theory]
    [InlineData(TextToSpeechStatus.AudioTooLarge, GlobalCoachVoiceSpeechStatus.AudioTooLarge)]
    [InlineData(TextToSpeechStatus.Timeout, GlobalCoachVoiceSpeechStatus.Timeout)]
    [InlineData(TextToSpeechStatus.Canceled, GlobalCoachVoiceSpeechStatus.Canceled)]
    [InlineData(TextToSpeechStatus.InvalidProviderPayload, GlobalCoachVoiceSpeechStatus.ProviderUnavailable)]
    [InlineData(TextToSpeechStatus.ProviderUnavailable, GlobalCoachVoiceSpeechStatus.ProviderUnavailable)]
    public async Task SynthesizeTurnSpeechAsync_MapsProviderFailures(
        TextToSpeechStatus providerStatus,
        GlobalCoachVoiceSpeechStatus expected)
    {
        var convId = Guid.NewGuid();
        var turnId = Guid.NewGuid();
        var store = new FakeConversationStore
        {
            TurnForSpeech = new GlobalCoachSpeakableTurnDto(convId, turnId, EstadoTurnoConversacionalCoach.Completado, "Bien hecho hoy.")
        };
        var tts = new FakeTtsProvider { NextResultFactory = () => new TextToSpeechResult(providerStatus) };
        var service = CreateService(tts: tts, store: store);

        using var result = await service.SynthesizeTurnSpeechAsync(convId, turnId);

        Assert.Equal(expected, result.Status);
    }

    // --- Fakes ---

    private sealed class FakeCurrentUserService(string? userId) : ICurrentUserService
    {
        public string? UserId => userId;
        public bool IsAuthenticated => !string.IsNullOrWhiteSpace(userId);
    }

    private sealed class FakeSttProvider : ISpeechToTextProvider
    {
        public int CallCount { get; private set; }
        public SpeechToTextRequest? LastRequest { get; private set; }
        public SpeechToTextResult NextResult { get; set; } =
            new("Hoy tengo 30 minutos para entrenar.", "es", 4.5, SpeechToTextStatus.Success);
        public Exception? NextException { get; set; }

        public Task<SpeechToTextResult> TranscribeAsync(SpeechToTextRequest request, CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastRequest = request;
            if (NextException is not null)
                throw NextException;
            return Task.FromResult(NextResult);
        }
    }

    private sealed class FakeTtsProvider : ITextToSpeechProvider
    {
        public int CallCount { get; private set; }
        public TextToSpeechRequest? LastRequest { get; private set; }
        public Func<TextToSpeechResult> NextResultFactory { get; set; } =
            () => new TextToSpeechResult(
                TextToSpeechStatus.Success,
                new MemoryStream(new byte[] { 0x49, 0x44, 0x33, 0x03, 0x00, 0x00 }),
                "audio/mpeg",
                6,
                120,
                180);

        public Task<TextToSpeechResult> SynthesizeAsync(TextToSpeechRequest request, CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastRequest = request;
            return Task.FromResult(NextResultFactory());
        }
    }

    private sealed class FakeConversationStore : IGlobalCoachConversationStore
    {
        public int SpeechLookupCalls { get; private set; }
        public GlobalCoachSpeakableTurnDto? TurnForSpeech { get; set; }

        public Task<GlobalCoachSpeakableTurnDto?> GetTurnForSpeechAsync(Guid conversationId, Guid turnId, string userId, CancellationToken cancellationToken = default)
        {
            SpeechLookupCalls++;
            return Task.FromResult(TurnForSpeech);
        }

        public Task<GlobalCoachConversationSummaryDto> CreateConversationAsync(string userId, DateTime nowUtc, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<GlobalCoachConversationSummaryDto?> GetConversationAsync(Guid conversationId, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<GlobalCoachConversationSummaryDto>> ListConversationsAsync(string userId, int maxCount, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<GlobalCoachConversationPageDto> ListConversationsPageAsync(string userId, int pageSize, DateTime? cursorLastActivityUtc, Guid? cursorConversationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<GlobalCoachTurnPageDto?> GetTurnsPageAsync(Guid conversationId, string userId, int pageSize, int? beforeSequence, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<GlobalCoachContextWindowDto?> GetRecentContextWindowAsync(Guid conversationId, string userId, int maxTurns, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<BeginGlobalCoachTurnResult> BeginTurnAsync(Guid conversationId, string userId, string clientTurnId, string normalizedUserMessage, DateTime nowUtc, TimeSpan processingLease, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<CompleteGlobalCoachTurnResult> CompleteTurnAsync(Guid conversationId, string userId, Guid turnId, Guid attemptId, string coachResponse, string? structuredStateJson, int structuredStateVersion, bool updateStructuredState, DateTime nowUtc, string? structuredPayloadJson = null, GlobalCoachPendingProposalCommit? pendingProposal = null, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<FailGlobalCoachTurnResult> FailTurnAsync(Guid conversationId, string userId, Guid turnId, Guid attemptId, string safeErrorCode, string safeErrorMessage, DateTime nowUtc, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> DeleteConversationAsync(Guid conversationId, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<PurgeExpiredConversationsResult> PurgeExpiredConversationsAsync(DateTime cutoffUtc, int batchSize = 100, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }
}
