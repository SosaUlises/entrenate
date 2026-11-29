using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Entrenate.Api.Controllers;
using Entrenate.Api.ExceptionHandling;
using Entrenate.Api.Services;
using Entrenate.Application;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Application.Common.Models;
using Entrenate.Infrastructure.Coach.Conversation;
using Entrenate.Infrastructure.Coach.LiveCoach;
using Entrenate.Infrastructure.Coach.Protection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Entrenate.Infrastructure.UnitTests.Coach.Protection;

public sealed class AiProviderProtectionHttpTests
{
    [Fact]
    public async Task QuotaIsSharedAcrossConversationConsumersAndRecoversWithoutBlockingOtherOperations()
    {
        await using var host = await StartAsync(new()
        {
            ["Conversation:UserAttempts"] = "1", ["Conversation:WindowSeconds"] = "2"
        });
        Assert.Equal(HttpStatusCode.OK, (await ConversationAsync(host, "progress")).StatusCode);
        using var limited = await ConversationAsync(host, "adaptive");
        await AssertProblemAsync(limited, HttpStatusCode.TooManyRequests, "CoachRateLimited");
        Assert.NotNull(limited.Headers.RetryAfter?.Delta);
        Assert.Equal(1, host.Transport.ConversationCalls);

        Assert.Equal(HttpStatusCode.OK, (await ConversationAsync(host, "planner", "other")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await TranscribeAsync(host, ValidWebm(2048))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SpeechAsync(host)).StatusCode);
        Assert.Equal(1, host.Transport.SttCalls);
        Assert.Equal(1, host.Transport.TtsCalls);

        var wait = Stopwatch.StartNew();
        while (wait.Elapsed < TimeSpan.FromSeconds(8))
        {
            using var retry = await ConversationAsync(host, "live");
            if (retry.IsSuccessStatusCode)
                break;
            Assert.Equal(HttpStatusCode.TooManyRequests, retry.StatusCode);
            await Task.Delay(100);
        }
        Assert.Equal(3, host.Transport.ConversationCalls);
    }

    [Fact]
    public async Task OutputRetryConsumesAnotherPermitAndExternalErrorsHaveSeparateCodes()
    {
        await using var host = await StartAsync(new()
        {
            ["Conversation:UserAttempts"] = "1", ["Conversation:GlobalAttempts"] = "3"
        });
        host.Transport.Reply = _ => Json(HttpStatusCode.OK,
            """{"status":"incomplete","incomplete_details":{"reason":"max_output_tokens"}}""");
        await AssertProblemAsync(await ConversationAsync(host, "planner"), HttpStatusCode.TooManyRequests, "CoachRateLimited");
        Assert.Equal(1, host.Transport.ConversationCalls);

        host.Transport.Reply = _ => Json(HttpStatusCode.TooManyRequests, "{}");
        await AssertProblemAsync(await ConversationAsync(host, "adaptive", "other"),
            HttpStatusCode.ServiceUnavailable, "ProviderRateLimited");
        host.Transport.Reply = _ => Json(HttpStatusCode.Unauthorized, "{}");
        await AssertProblemAsync(await ConversationAsync(host, "progress", "third"),
            HttpStatusCode.ServiceUnavailable, "ProviderAuthorizationFailed");
        await AssertProblemAsync(await ConversationAsync(host, "live", "fourth"),
            HttpStatusCode.TooManyRequests, "CoachRateLimited");
        Assert.Equal(3, host.Transport.ConversationCalls);
    }

    [Fact]
    public async Task ConcurrentRequestsAreRejectedBeforeTransportAndThePermitIsReleased()
    {
        await using var host = await StartAsync(new()
        {
            ["Conversation:UserConcurrency"] = "1", ["Conversation:GlobalConcurrency"] = "1"
        });
        host.Transport.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var inFlight = ConversationAsync(host, "progress");
        try
        {
            await host.Transport.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await AssertProblemAsync(await ConversationAsync(host, "adaptive"), HttpStatusCode.TooManyRequests, "CoachRateLimited");
            await AssertProblemAsync(await ConversationAsync(host, "planner", "other"), HttpStatusCode.TooManyRequests, "CoachRateLimited");
            Assert.Equal(1, host.Transport.ConversationCalls);
        }
        finally
        {
            host.Transport.Hold.TrySetResult();
        }
        Assert.Equal(HttpStatusCode.OK, (await inFlight).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ConversationAsync(host, "live")).StatusCode);
    }

    [Fact]
    public async Task AudioAndSpeechRespectPayloadDurationQuotaAndOwnership()
    {
        await using var host = await StartAsync(new()
        {
            ["SpeechToText:UserAttempts"] = "1", ["TextToSpeech:UserAttempts"] = "1"
        });
        var large = ValidWebm(2 * 1024 * 1024 + 1);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await TranscribeAsync(host, large)).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await TranscribeAsync(host, ValidWebm(2 * 1024 * 1024 + 32768))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await TranscribeAsync(host, new byte[2048])).StatusCode);
        Assert.Equal(0, host.Transport.SttCalls);

        host.Transport.Reply = _ => Json(HttpStatusCode.OK, """{"text":"Respuesta","language":"es","duration":25}""");
        await AssertProblemAsync(await TranscribeAsync(host, ValidWebm(2048)), HttpStatusCode.BadRequest, "AudioDurationExceeded");
        await AssertProblemAsync(await TranscribeAsync(host, ValidWebm(2048)), HttpStatusCode.TooManyRequests, "CoachRateLimited");
        Assert.Equal(1, host.Transport.SttCalls);

        host.Transport.Reply = null;
        Assert.Equal(HttpStatusCode.NotFound, (await SpeechAsync(host, "other")).StatusCode);
        Assert.Equal(0, host.Transport.TtsCalls);
        Assert.Equal(HttpStatusCode.OK, (await SpeechAsync(host)).StatusCode);
        await AssertProblemAsync(await SpeechAsync(host), HttpStatusCode.TooManyRequests, "CoachRateLimited");
        Assert.Equal(1, host.Transport.TtsCalls);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var fields = await response.Content.ReadFromJsonAsync<Dictionary<string, System.Text.Json.JsonElement>>();
        Assert.Equal(code, fields?["code"].GetString());
    }

    private static Task<HttpResponseMessage> ConversationAsync(TestHost host, string module, string user = "owner")
        => SendAsync(host, $"/test/consumers/{module}", JsonContent.Create(new { }), user);

    private static Task<HttpResponseMessage> SpeechAsync(TestHost host, string user = "owner")
        => SendAsync(host, "/api/coach/live/speech", JsonContent.Create(new { host.ResponseId }), user);

    private static Task<HttpResponseMessage> TranscribeAsync(TestHost host, byte[] bytes)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("audio/webm");
        return SendAsync(host, "/api/coach/live/transcriptions", new MultipartFormDataContent
        {
            { file, "audio", "recording.webm" },
            { new StringContent("turn"), "clientTurnId" },
            { new StringContent("3000"), "durationMilliseconds" }
        }, "owner", expectContinue: bytes.Length > 2 * 1024 * 1024 + 16 * 1024);
    }

    private static async Task<HttpResponseMessage> SendAsync(
        TestHost host, string path, HttpContent content, string user, bool expectContinue = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
        request.Headers.Add("X-Test-Identity", user);
        request.Headers.ExpectContinue = expectContinue;
        return await host.Client.SendAsync(request);
    }

    private static byte[] ValidWebm(int size)
    {
        var bytes = new byte[size];
        new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }.CopyTo(bytes, 0);
        return bytes;
    }

    private static async Task<TestHost> StartAsync(Dictionary<string, string?> overrides)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        foreach (var (key, value) in overrides)
            builder.Configuration[$"AiProviderProtection:{key}"] = value;

        var transport = new TestTransport();
        var cache = new MemoryLiveCoachResponseCache();
        var responseId = Guid.NewGuid();
        cache.Set("owner", responseId, "Texto autorizado.", TimeSpan.FromSeconds(60));

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
        builder.Services.AddSingleton<ILiveCoachResponseCache>(cache);
        builder.Services.AddAiProviderProtection(builder.Configuration);
        builder.Services.Configure<GroqSettings>(options => options.MaxOutputTokens = 800);
        builder.Services.Configure<ElevenLabsSettings>(options => options.ApiKey = "test-only");
        builder.Services.AddHttpClient<ICoachConversationProvider, GroqCoachConversationProvider>(ConfigureClient)
            .ProtectAiProvider(AiProviderOperation.Conversation).ConfigurePrimaryHttpMessageHandler(transport.CreateHandler);
        builder.Services.AddHttpClient<ILiveCoachSpeechToText, GroqLiveCoachSpeechToTextAdapter>(ConfigureClient)
            .ProtectAiProvider(AiProviderOperation.SpeechToText).ConfigurePrimaryHttpMessageHandler(transport.CreateHandler);
        builder.Services.AddHttpClient<ILiveCoachTextToSpeech, ElevenLabsLiveCoachTextToSpeechAdapter>(ConfigureClient)
            .ProtectAiProvider(AiProviderOperation.TextToSpeech).ConfigurePrimaryHttpMessageHandler(transport.CreateHandler);
        builder.Services.AddApplication();
        builder.Services.AddControllers().AddApplicationPart(typeof(CoachLiveController).Assembly);
        builder.Services.AddAuthentication("test")
            .AddScheme<AuthenticationSchemeOptions, TestHttpAuthentication>("test", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        builder.Services.AddProblemDetails();
        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        // Exercise the common provider binding used by the four conversation consumers
        // without bootstrapping their unrelated repositories and business rules.
        app.MapPost("/test/consumers/{module}", (ICoachConversationProvider provider, CancellationToken token)
                => provider.GenerateResponseAsync(new CoachConversationPrompt("Training context", "Test question"), token))
            .RequireAuthorization();
        await app.StartAsync();
        return new TestHost(app, new HttpClient { BaseAddress = new Uri(app.Urls.Single()) }, transport, responseId);
    }

    private static void ConfigureClient(HttpClient client) => client.BaseAddress = new Uri("https://providers.example.test/");

    private static HttpResponseMessage Json(HttpStatusCode status, string json)
        => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed record TestHost(WebApplication App, HttpClient Client, TestTransport Transport, Guid ResponseId) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await App.DisposeAsync();
        }
    }

    private sealed class TestTransport
    {
        private int _conversationCalls;
        private int _sttCalls;
        private int _ttsCalls;
        public int ConversationCalls => _conversationCalls;
        public int SttCalls => _sttCalls;
        public int TtsCalls => _ttsCalls;
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource? Hold { get; set; }
        public Func<HttpRequestMessage, HttpResponseMessage>? Reply { get; set; }

        public HttpMessageHandler CreateHandler() => new SimulatedHandler(this);

        private sealed class SimulatedHandler(TestTransport owner) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                var path = request.RequestUri!.AbsolutePath;
                if (path == "/responses") Interlocked.Increment(ref owner._conversationCalls);
                else if (path == "/audio/transcriptions") Interlocked.Increment(ref owner._sttCalls);
                else Interlocked.Increment(ref owner._ttsCalls);
                owner.Started.TrySetResult();
                if (owner.Hold is { } hold) await hold.Task.WaitAsync(token);
                return owner.Reply?.Invoke(request) ?? (path switch
                {
                    "/responses" => Json(HttpStatusCode.OK,
                        """{"status":"completed","output":[{"type":"message","content":[{"type":"output_text","text":"Coach"}]}]}"""),
                    "/audio/transcriptions" => Json(HttpStatusCode.OK, """{"text":"Coach","language":"es","duration":3}"""),
                    _ => new HttpResponseMessage(HttpStatusCode.OK)
                        { Content = new ByteArrayContent([1, 2, 3]) { Headers = { ContentType = new("audio/mpeg") } } }
                });
            }
        }
    }
}
