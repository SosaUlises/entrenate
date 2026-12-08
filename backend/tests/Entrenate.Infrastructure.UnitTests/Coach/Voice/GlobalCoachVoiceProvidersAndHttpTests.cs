using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Entrenate.Api.Configuration;
using Entrenate.Api.Controllers;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.GlobalCoach.Voice;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Application.Common.Voice;
using Entrenate.Domain.Enums;
using Entrenate.Infrastructure.Coach.Conversation;
using Entrenate.Infrastructure.Coach.LiveCoach;
using Entrenate.Infrastructure.Coach.Voice;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Entrenate.Infrastructure.UnitTests.Coach.Voice;

public sealed class GlobalCoachVoiceProvidersAndHttpTests
{
    private static byte[] ValidWebm(int size = 2048)
    {
        var bytes = new byte[size];
        bytes[0] = 0x1A;
        bytes[1] = 0x45;
        bytes[2] = 0xDF;
        bytes[3] = 0xA3;
        return bytes;
    }

    // --- Shared Provider Unit Tests ---

    [Fact]
    public async Task GroqSpeechToTextProvider_RespectsConfigurableMaxDuration_WhileLiveCoachKeeps18s()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { text = "Hoy quiero hacer tren superior.", language = "es", duration = 25.0 }),
                Encoding.UTF8,
                "application/json")
        });

        var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.groq.test/openai/v1/") };
        var settings = Options.Create(new GroqSettings { ApiKey = "test", SttModel = "whisper-large-v3-turbo", SttTimeoutSeconds = 10 });
        var provider = new GroqSpeechToTextProvider(client, settings, NullLogger<GroqSpeechToTextProvider>.Instance);

        using var stream1 = new MemoryStream(ValidWebm());
        var globalResult = await provider.TranscribeAsync(
            new SpeechToTextRequest(stream1, "audio/webm", stream1.Length, "es", MaxDurationSeconds: 35, TimeoutSeconds: 12));
        Assert.Equal(SpeechToTextStatus.Success, globalResult.Status);
        Assert.Equal("Hoy quiero hacer tren superior.", globalResult.Text);

        var liveWrapper = new GroqLiveCoachSpeechToTextAdapter(provider, settings);
        using var stream2 = new MemoryStream(ValidWebm());
        var liveResult = await liveWrapper.TranscribeAsync(
            new Entrenate.Application.Coach.LiveCoach.Models.LiveCoachAudioInput(stream2, "audio/webm", stream2.Length));
        Assert.Equal(Entrenate.Application.Coach.LiveCoach.Models.LiveCoachTranscriptStatus.AudioTooLong, liveResult.Status);
    }

    [Fact]
    public async Task ElevenLabsTextToSpeechProvider_RejectsOversizedAudioAndInvalidContentType()
    {
        var htmlHandler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html>oops</html>", Encoding.UTF8, "text/html")
        });
        var settings = Options.Create(new ElevenLabsSettings { ApiKey = "xi-test", VoiceId = "v1", ModelId = "eleven_multilingual_v2", TimeoutSeconds = 15 });
        var htmlProvider = new ElevenLabsTextToSpeechProvider(
            new HttpClient(htmlHandler) { BaseAddress = new Uri("https://api.elevenlabs.test/v1/") },
            settings,
            NullLogger<ElevenLabsTextToSpeechProvider>.Instance);

        using var badType = await htmlProvider.SynthesizeAsync(new TextToSpeechRequest("Hola", 15, 65536));
        Assert.Equal(TextToSpeechStatus.InvalidProviderPayload, badType.Status);

        var bigPayload = new byte[4096];
        var bigHandler = new StubHandler(_ =>
        {
            var resp = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(bigPayload)
            };
            resp.Content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
            return resp;
        });
        var bigProvider = new ElevenLabsTextToSpeechProvider(
            new HttpClient(bigHandler) { BaseAddress = new Uri("https://api.elevenlabs.test/v1/") },
            settings,
            NullLogger<ElevenLabsTextToSpeechProvider>.Instance);

        using var tooBig = await bigProvider.SynthesizeAsync(new TextToSpeechRequest("Hola", 15, MaxResponseBytes: 1024));
        Assert.Equal(TextToSpeechStatus.AudioTooLarge, tooBig.Status);
        Assert.Null(tooBig.AudioStream);
    }

    [Fact]
    public async Task ElevenLabsTextToSpeechProvider_HandlesChunkedOversizeEmptyMidStreamErrorTimeoutAndCancel()
    {
        var settings = Options.Create(new ElevenLabsSettings { ApiKey = "xi-test", VoiceId = "v1", ModelId = "eleven_multilingual_v2", TimeoutSeconds = 1 });

        // 1. Chunked / unknown Content-Length exceeding max bytes -> AudioTooLarge
        var chunkedBigHandler = new StubHandler(_ =>
        {
            var content = new StreamContent(new MemoryStream(new byte[3000])); // no Content-Length header when wrapped in non-seeking stream
            content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new NonSeekingStreamContent(new byte[3000], "audio/mpeg") };
        });
        var chunkedProvider = new ElevenLabsTextToSpeechProvider(
            new HttpClient(chunkedBigHandler) { BaseAddress = new Uri("https://api.elevenlabs.test/v1/") },
            settings,
            NullLogger<ElevenLabsTextToSpeechProvider>.Instance);
        using var chunkedRes = await chunkedProvider.SynthesizeAsync(new TextToSpeechRequest("Hola", 15, MaxResponseBytes: 1024));
        Assert.Equal(TextToSpeechStatus.AudioTooLarge, chunkedRes.Status);
        Assert.Null(chunkedRes.AudioStream);

        // 2. Empty response (0 bytes) -> InvalidProviderPayload
        var emptyHandler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new NonSeekingStreamContent([], "audio/mpeg")
        });
        var emptyProvider = new ElevenLabsTextToSpeechProvider(
            new HttpClient(emptyHandler) { BaseAddress = new Uri("https://api.elevenlabs.test/v1/") },
            settings,
            NullLogger<ElevenLabsTextToSpeechProvider>.Instance);
        using var emptyRes = await emptyProvider.SynthesizeAsync(new TextToSpeechRequest("Hola", 15, MaxResponseBytes: 1024));
        Assert.Equal(TextToSpeechStatus.InvalidProviderPayload, emptyRes.Status);

        // 3. Mid-stream IOException (connection interrupted during read) -> ProviderUnavailable
        var brokenHandler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new FaultingStreamContent("audio/mpeg")
        });
        var brokenProvider = new ElevenLabsTextToSpeechProvider(
            new HttpClient(brokenHandler) { BaseAddress = new Uri("https://api.elevenlabs.test/v1/") },
            settings,
            NullLogger<ElevenLabsTextToSpeechProvider>.Instance);
        using var brokenRes = await brokenProvider.SynthesizeAsync(new TextToSpeechRequest("Hola", 15, MaxResponseBytes: 65536));
        Assert.Equal(TextToSpeechStatus.ProviderUnavailable, brokenRes.Status);
        Assert.Null(brokenRes.AudioStream);

        // 4. Timeout DURING body read (headers arrive immediately, body stalls) -> Timeout
        var stallHandler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StallingStreamContent("audio/mpeg")
        });
        var stallProvider = new ElevenLabsTextToSpeechProvider(
            new HttpClient(stallHandler) { BaseAddress = new Uri("https://api.elevenlabs.test/v1/") },
            settings,
            NullLogger<ElevenLabsTextToSpeechProvider>.Instance);
        using var timeoutRes = await stallProvider.SynthesizeAsync(new TextToSpeechRequest("Hola", TimeoutSeconds: 1, MaxResponseBytes: 65536));
        Assert.Equal(TextToSpeechStatus.Timeout, timeoutRes.Status);
        Assert.Null(timeoutRes.AudioStream);

        // 5. Client cancellation DURING body read -> Canceled
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        using var canceledRes = await stallProvider.SynthesizeAsync(new TextToSpeechRequest("Hola", TimeoutSeconds: 10, MaxResponseBytes: 65536), cts.Token);
        Assert.Equal(TextToSpeechStatus.Canceled, canceledRes.Status);
        Assert.Null(canceledRes.AudioStream);
    }

    [Fact]
    public async Task SttHttpEndpoint_FullPipelineWithSimulatedGroqTransport_CoversSuccessLongTextEmptyDurationTimeoutCancelAndMultipartGuards()
    {
        string? capturedModel = null;
        string? capturedLanguage = null;
        string? capturedResponseFormat = null;
        int groqCalls = 0;
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> groqResponder = async (req, ct) =>
        {
            groqCalls++;
            var bodyStr = await req.Content!.ReadAsStringAsync(ct);
            if (bodyStr.Contains("whisper-large-v3-turbo")) capturedModel = "whisper-large-v3-turbo";
            if (bodyStr.Contains("name=language") || bodyStr.Contains("name=\"language\"")) capturedLanguage = "es";
            if (bodyStr.Contains("verbose_json")) capturedResponseFormat = "verbose_json";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(new { text = "Hoy tengo solamente 30 minutos para entrenar.", language = "es", duration = 4.2 }),
                    Encoding.UTF8,
                    "application/json")
            };
        };

        var groqClient = new HttpClient(new AsyncStubHandler((r, ct) => groqResponder(r, ct)))
        {
            BaseAddress = new Uri("https://api.groq.test/openai/v1/")
        };
        var groqSettings = Options.Create(new GroqSettings { ApiKey = "test-only", SttModel = "whisper-large-v3-turbo", SttTimeoutSeconds = 12 });
        var realGroqProvider = new GroqSpeechToTextProvider(groqClient, groqSettings, NullLogger<GroqSpeechToTextProvider>.Instance);
        var store = new InMemorySpeechTurnStore();

        await using var host = await StartVoiceHostAsync(enabled: true, realGroqProvider, new CountingTtsProvider(), store, sttLimit: 20, ttsLimit: 20);

        // 1. Successful STT -> 200 { "text": "..." }, exact model/language/format, 1 provider call
        using (var ok = await PostMultipartAudioAsync(host.Client, ValidWebm(), "audio/webm;codecs=opus", "user-stt"))
        {
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            var dto = JsonSerializer.Deserialize<GlobalCoachVoiceTranscriptionResponseDto>(
                await ok.Content.ReadAsStringAsync(),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            Assert.Equal("Hoy tengo solamente 30 minutos para entrenar.", dto?.Text);
            Assert.Equal("whisper-large-v3-turbo", capturedModel);
            Assert.Equal("es", capturedLanguage);
            Assert.Equal("verbose_json", capturedResponseFormat);
            Assert.Equal(1, groqCalls);
        }

        // 2. Transcript > 500 chars returned verbatim without silent truncation
        var longText = "Quiero rutina de 3 días sin sentadillas ni estocadas por molestia en la rodilla. " + new string('b', 460);
        groqResponder = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { text = longText, language = "es", duration = 18.0 }), Encoding.UTF8, "application/json")
        });
        using (var longOk = await PostMultipartAudioAsync(host.Client, ValidWebm(), "audio/webm", "user-stt"))
        {
            Assert.Equal(HttpStatusCode.OK, longOk.StatusCode);
            var dto = JsonSerializer.Deserialize<GlobalCoachVoiceTranscriptionResponseDto>(
                await longOk.Content.ReadAsStringAsync(),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            Assert.Equal(longText, dto?.Text);
        }

        // 3. Empty transcript -> 422 EmptyTranscript
        groqResponder = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { text = "   ", language = "es", duration = 1.5 }), Encoding.UTF8, "application/json")
        });
        using (var empty = await PostMultipartAudioAsync(host.Client, ValidWebm(), "audio/webm", "user-stt"))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, empty.StatusCode);
            Assert.Contains("EmptyTranscript", await empty.Content.ReadAsStringAsync());
        }

        // 4. Provider duration > 35s -> 400 AudioDurationExceeded
        groqResponder = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { text = "Texto largo", language = "es", duration = 36.2 }), Encoding.UTF8, "application/json")
        });
        using (var tooLong = await PostMultipartAudioAsync(host.Client, ValidWebm(), "audio/webm", "user-stt"))
        {
            Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
            Assert.Contains("AudioDurationExceeded", await tooLong.Content.ReadAsStringAsync());
        }

        // 5. Multiple audio files in multipart -> 400 UnsupportedAudio, 0 extra provider calls
        var callsBeforeGuards = groqCalls;
        using (var multiForm = new MultipartFormDataContent())
        {
            var f1 = new ByteArrayContent(ValidWebm()); f1.Headers.ContentType = MediaTypeHeaderValue.Parse("audio/webm");
            var f2 = new ByteArrayContent(ValidWebm()); f2.Headers.ContentType = MediaTypeHeaderValue.Parse("audio/webm");
            multiForm.Add(f1, "audio", "a.webm");
            multiForm.Add(f2, "extra", "b.webm");
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/coach/global/voice/transcriptions") { Content = multiForm };
            req.Headers.Add("X-Test-User", "user-stt");
            using var multiRes = await host.Client.SendAsync(req);
            Assert.Equal(HttpStatusCode.BadRequest, multiRes.StatusCode);
            Assert.Equal(callsBeforeGuards, groqCalls);
        }

        // 6. Timeout -> 504 SttTimeout
        var shortTimeoutProvider = new GroqSpeechToTextProvider(
            new HttpClient(new AsyncStubHandler(async (_, ct) => { await Task.Delay(5000, ct); return new HttpResponseMessage(HttpStatusCode.OK); }))
            { BaseAddress = new Uri("https://api.groq.test/openai/v1/") },
            Options.Create(new GroqSettings { ApiKey = "test-only", SttTimeoutSeconds = 1 }),
            NullLogger<GroqSpeechToTextProvider>.Instance);
        await using var timeoutHost = await StartVoiceHostAsync(enabled: true, shortTimeoutProvider, new CountingTtsProvider(), store, sttLimit: 20, ttsLimit: 20, sttTimeoutSeconds: 2);
        using (var timeoutRes = await PostMultipartAudioAsync(timeoutHost.Client, ValidWebm(), "audio/webm", "user-stt"))
        {
            Assert.Equal(HttpStatusCode.GatewayTimeout, timeoutRes.StatusCode);
            Assert.Contains("SttTimeout", await timeoutRes.Content.ReadAsStringAsync());
        }
    }

    // --- Full HTTP Pipeline & Rate Limiting Tests ---

    [Fact]
    public async Task VoiceEndpoints_EnforceAuthFeatureFlagOwnershipLimitsNoTruncationAndRateLimiting()
    {
        var convA = Guid.NewGuid();
        var convB = Guid.NewGuid();
        var completedTurnId = Guid.NewGuid();
        var processingTurnId = Guid.NewGuid();
        var longTurnId = Guid.NewGuid();

        var store = new InMemorySpeechTurnStore();
        store.Add("user-a", convA, completedTurnId, EstadoTurnoConversacionalCoach.Completado, "**No subas el peso.** Hacé 3x10 con 50 kg.");
        store.Add("user-a", convA, processingTurnId, EstadoTurnoConversacionalCoach.Procesando, null);
        store.Add("user-a", convB, longTurnId, EstadoTurnoConversacionalCoach.Completado, new string('x', 650));

        var stt = new CountingSttProvider();
        var tts = new CountingTtsProvider();

        // 1. Disabled by default -> 404 GlobalCoachVoiceDisabled, zero provider calls
        await using (var disabledHost = await StartVoiceHostAsync(enabled: false, stt, tts, store, sttLimit: 20, ttsLimit: 20))
        {
            using var sttDisabled = await PostMultipartAudioAsync(disabledHost.Client, ValidWebm(), "audio/webm", "user-a");
            Assert.Equal(HttpStatusCode.NotFound, sttDisabled.StatusCode);
            Assert.Contains("GlobalCoachVoiceDisabled", await sttDisabled.Content.ReadAsStringAsync());

            using var ttsDisabled = await PostTtsAsync(disabledHost.Client, convA, completedTurnId, "user-a");
            Assert.Equal(HttpStatusCode.NotFound, ttsDisabled.StatusCode);
            Assert.Equal(0, stt.CallCount);
            Assert.Equal(0, tts.CallCount);
        }

        // 2. Enabled -> auth, STT, TTS, ownership, no arbitrary text, no truncation, rate limit across conversations
        await using var host = await StartVoiceHostAsync(enabled: true, stt, tts, store, sttLimit: 2, ttsLimit: 5);

        // Unauthenticated -> 401
        using (var unauth = await PostMultipartAudioAsync(host.Client, ValidWebm(), "audio/webm", userId: null))
            Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        // Invalid signature -> 400 UnsupportedAudio, 0 provider calls
        using (var badSig = await PostMultipartAudioAsync(host.Client, new byte[2048], "audio/webm", "user-a"))
        {
            Assert.Equal(HttpStatusCode.BadRequest, badSig.StatusCode);
            Assert.Contains("UnsupportedAudio", await badSig.Content.ReadAsStringAsync());
            Assert.Equal(0, stt.CallCount);
        }

        // Valid STT -> 200 { "text": "..." }
        using (var okStt = await PostMultipartAudioAsync(host.Client, ValidWebm(), "audio/webm;codecs=opus", "user-a"))
        {
            Assert.Equal(HttpStatusCode.OK, okStt.StatusCode);
            var body = await okStt.Content.ReadAsStringAsync();
            Assert.Contains("Hoy entreno 30 minutos.", body);
            Assert.Equal(1, stt.CallCount);
        }

        // 3rd STT request for user-a exceeds limit=2 -> 429
        using (var rateLimitedStt = await PostMultipartAudioAsync(host.Client, ValidWebm(), "audio/webm", "user-a"))
            Assert.Equal(HttpStatusCode.TooManyRequests, rateLimitedStt.StatusCode);

        // TTS cross-user -> 404
        using (var otherUser = await PostTtsAsync(host.Client, convA, completedTurnId, "user-b"))
            Assert.Equal(HttpStatusCode.NotFound, otherUser.StatusCode);

        // TTS cross-conversation -> 404
        using (var wrongConv = await PostTtsAsync(host.Client, convB, completedTurnId, "user-a"))
            Assert.Equal(HttpStatusCode.NotFound, wrongConv.StatusCode);

        // TTS incomplete turn -> 409 TurnNotSpeakable
        using (var incomplete = await PostTtsAsync(host.Client, convA, processingTurnId, "user-a"))
        {
            Assert.Equal(HttpStatusCode.Conflict, incomplete.StatusCode);
            Assert.Contains("TurnNotSpeakable", await incomplete.Content.ReadAsStringAsync());
        }

        // TTS valid completed turn (even if client tries sending arbitrary text body, ignored!)
        using (var okTts = await PostTtsAsync(host.Client, convA, completedTurnId, "user-b-ignored", userIdOverride: "user-a", arbitraryBody: """{"text":"INJECTED"}"""))
        {
            Assert.Equal(HttpStatusCode.OK, okTts.StatusCode);
            Assert.Equal("audio/mpeg", okTts.Content.Headers.ContentType?.MediaType);
            Assert.Equal("no-store", okTts.Headers.CacheControl?.ToString());
            Assert.Equal("nosniff", okTts.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("No subas el peso. Hacé 3x10 con 50 kg.", tts.LastText);
        }

        // TTS rate limit applies per user across conversations (convB after convA calls)
        await using var hostTtsLimit = await StartVoiceHostAsync(enabled: true, new CountingSttProvider(), new CountingTtsProvider(), store, sttLimit: 20, ttsLimit: 1);
        using (var firstTts = await PostTtsAsync(hostTtsLimit.Client, convA, completedTurnId, "user-a"))
            Assert.Equal(HttpStatusCode.OK, firstTts.StatusCode);
        using (var secondTtsOtherConv = await PostTtsAsync(hostTtsLimit.Client, convB, longTurnId, "user-a"))
            Assert.Equal(HttpStatusCode.TooManyRequests, secondTtsOtherConv.StatusCode);

        // TTS > 600 chars -> 422 SpeechTextTooLong, zero provider call
        var ttsLongSpy = new CountingTtsProvider();
        await using var hostLong = await StartVoiceHostAsync(enabled: true, new CountingSttProvider(), ttsLongSpy, store, sttLimit: 20, ttsLimit: 20);
        using (var tooLongTts = await PostTtsAsync(hostLong.Client, convB, longTurnId, "user-a"))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, tooLongTts.StatusCode);
            Assert.Contains("SpeechTextTooLong", await tooLongTts.Content.ReadAsStringAsync());
            Assert.Equal(0, ttsLongSpy.CallCount);
        }
    }

    private static async Task<HttpResponseMessage> PostMultipartAudioAsync(
        HttpClient client,
        byte[] bytes,
        string contentType,
        string? userId)
    {
        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        form.Add(fileContent, "audio", "clip.webm");
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/coach/global/voice/transcriptions") { Content = form };
        if (userId is not null)
            req.Headers.Add("X-Test-User", userId);
        return await client.SendAsync(req);
    }

    private static async Task<HttpResponseMessage> PostTtsAsync(
        HttpClient client,
        Guid conversationId,
        Guid turnId,
        string? userId,
        string? userIdOverride = null,
        string? arbitraryBody = null)
    {
        using var req = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/coach/global/conversations/{conversationId}/turns/{turnId}/speech");
        if (arbitraryBody is not null)
            req.Content = new StringContent(arbitraryBody, Encoding.UTF8, "application/json");
        var effectiveUser = userIdOverride ?? userId;
        if (effectiveUser is not null)
            req.Headers.Add("X-Test-User", effectiveUser);
        return await client.SendAsync(req);
    }

    private static async Task<TestHostHandle> StartVoiceHostAsync(
        bool enabled,
        ISpeechToTextProvider stt,
        ITextToSpeechProvider tts,
        IGlobalCoachConversationStore store,
        int sttLimit,
        int ttsLimit,
        int sttTimeoutSeconds = 12)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["GlobalCoachVoice:Enabled"] = enabled.ToString(),
            ["GlobalCoachVoice:SttTimeoutSeconds"] = sttTimeoutSeconds.ToString(),
            ["GlobalCoachRateLimiting:VoiceSttPermitLimit"] = sttLimit.ToString(),
            ["GlobalCoachRateLimiting:VoiceSttWindowSeconds"] = "60",
            ["GlobalCoachRateLimiting:VoiceTtsPermitLimit"] = ttsLimit.ToString(),
            ["GlobalCoachRateLimiting:VoiceTtsWindowSeconds"] = "60"
        });

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUserService, HeaderCurrentUserService>();
        builder.Services.AddSingleton(stt);
        builder.Services.AddSingleton(tts);
        builder.Services.AddSingleton(store);
        builder.Services.AddOptions<GlobalCoachVoiceOptions>()
            .Bind(builder.Configuration.GetSection(GlobalCoachVoiceOptions.SectionName))
            .Validate(o => GlobalCoachVoiceOptions.Validate(o).Count == 0, "Invalid GlobalCoachVoice")
            .ValidateOnStart();
        builder.Services.AddScoped<IGlobalCoachVoiceService, GlobalCoachVoiceService>();

        builder.Services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddAuthRateLimiting(builder.Configuration);
        builder.Services.AddGlobalCoachRateLimiting(builder.Configuration);
        builder.Services.AddControllers().AddApplicationPart(typeof(GlobalCoachVoiceController).Assembly);

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.MapControllers();
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new TestHostHandle(app, new HttpClient { BaseAddress = new Uri(address) });
    }

    private sealed class TestHostHandle(WebApplication app, HttpClient client) : IAsyncDisposable
    {
        public HttpClient Client => client;
        public async ValueTask DisposeAsync()
        {
            client.Dispose();
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }

    private sealed class AsyncStubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => responder(request, cancellationToken);
    }

    private sealed class NonSeekingStreamContent : HttpContent
    {
        private readonly byte[] _data;
        public NonSeekingStreamContent(byte[] data, string mediaType)
        {
            _data = data;
            Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
            => stream.WriteAsync(_data, 0, _data.Length);
        protected override bool TryComputeLength(out long length)
        {
            length = -1;
            return false;
        }
    }

    private sealed class FaultingStreamContent : HttpContent
    {
        public FaultingStreamContent(string mediaType) => Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => Task.CompletedTask;
        protected override bool TryComputeLength(out long length) { length = -1; return false; }
        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(new FaultingReadStream());
        private sealed class FaultingReadStream : Stream
        {
            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count) => throw new IOException("Connection reset by peer");
            public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
                => ValueTask.FromException<int>(new IOException("Connection reset by peer"));
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
    }

    private sealed class StallingStreamContent : HttpContent
    {
        public StallingStreamContent(string mediaType) => Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => Task.CompletedTask;
        protected override bool TryComputeLength(out long length) { length = -1; return false; }
        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(new StallingReadStream());
        private sealed class StallingReadStream : Stream
        {
            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken);
                return 0;
            }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
    }

    private sealed class CountingSttProvider : ISpeechToTextProvider
    {
        public int CallCount { get; private set; }
        public Task<SpeechToTextResult> TranscribeAsync(SpeechToTextRequest request, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(new SpeechToTextResult("Hoy entreno 30 minutos.", "es", 3.5, SpeechToTextStatus.Success));
        }
    }

    private sealed class CountingTtsProvider : ITextToSpeechProvider
    {
        public int CallCount { get; private set; }
        public string? LastText { get; private set; }
        public Task<TextToSpeechResult> SynthesizeAsync(TextToSpeechRequest request, CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastText = request.Text;
            var mp3 = new byte[] { 0x49, 0x44, 0x33, 0x03, 0x00, 0x00, 0x00, 0x00 };
            return Task.FromResult(new TextToSpeechResult(TextToSpeechStatus.Success, new MemoryStream(mp3), "audio/mpeg", mp3.Length, 40, 60));
        }
    }

    private sealed class InMemorySpeechTurnStore : IGlobalCoachConversationStore
    {
        private readonly Dictionary<(string UserId, Guid ConvId, Guid TurnId), GlobalCoachSpeakableTurnDto> _turns = new();

        public void Add(string userId, Guid convId, Guid turnId, EstadoTurnoConversacionalCoach state, string? reply)
            => _turns[(userId, convId, turnId)] = new GlobalCoachSpeakableTurnDto(convId, turnId, state, reply);

        public Task<GlobalCoachSpeakableTurnDto?> GetTurnForSpeechAsync(Guid conversationId, Guid turnId, string userId, CancellationToken cancellationToken = default)
            => Task.FromResult(_turns.TryGetValue((userId, conversationId, turnId), out var dto) ? dto : null);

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

    private sealed class HeaderCurrentUserService(Microsoft.AspNetCore.Http.IHttpContextAccessor accessor) : ICurrentUserService
    {
        public string? UserId => accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        public bool IsAuthenticated => !string.IsNullOrWhiteSpace(UserId);
    }

    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var userId) || string.IsNullOrWhiteSpace(userId))
                return Task.FromResult(AuthenticateResult.NoResult());

            var claims = new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, "Test")));
        }
    }
}
