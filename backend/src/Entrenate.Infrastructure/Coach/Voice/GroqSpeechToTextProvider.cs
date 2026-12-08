using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Voice;
using Entrenate.Infrastructure.Coach.Conversation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entrenate.Infrastructure.Coach.Voice;

public sealed class GroqSpeechToTextProvider : ISpeechToTextProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly GroqSettings _settings;
    private readonly ILogger _logger;

    public GroqSpeechToTextProvider(
        HttpClient httpClient,
        IOptions<GroqSettings> options,
        ILogger<GroqSpeechToTextProvider> logger)
        : this(httpClient, options, (ILogger)logger)
    {
    }

    internal GroqSpeechToTextProvider(
        HttpClient httpClient,
        IOptions<GroqSettings> options,
        ILogger logger)
    {
        _httpClient = httpClient;
        _settings = options.Value;
        _logger = logger;
    }

    public async Task<SpeechToTextResult> TranscribeAsync(
        SpeechToTextRequest request,
        CancellationToken cancellationToken = default)
    {
        var timeoutSeconds = request.TimeoutSeconds > 0
            ? request.TimeoutSeconds
            : (_settings.SttTimeoutSeconds > 0 ? _settings.SttTimeoutSeconds : 10);

        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        try
        {
            using var form = new MultipartFormDataContent();

            var streamContent = new StreamContent(request.Content);
            var cleanMediaType = ExtractCleanMediaType(request.MediaType);
            streamContent.Headers.ContentType = new MediaTypeHeaderValue(cleanMediaType);

            var filename = ResolveFilename(request.MediaType);
            form.Add(streamContent, "file", filename);

            var modelName = string.IsNullOrWhiteSpace(_settings.SttModel)
                ? "whisper-large-v3-turbo"
                : _settings.SttModel;
            form.Add(new StringContent(modelName), "model");
            form.Add(new StringContent(string.IsNullOrWhiteSpace(request.Locale) ? "es" : request.Locale), "language");
            form.Add(new StringContent("verbose_json"), "response_format");

            using var response = await _httpClient.PostAsync(
                "audio/transcriptions",
                form,
                linkedCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Groq STT returned HTTP {StatusCode}. CorrelationId: {CorrelationId}",
                    (int)response.StatusCode,
                    request.CorrelationId);

                if (response.StatusCode == HttpStatusCode.BadRequest)
                {
                    return new SpeechToTextResult(
                        string.Empty,
                        null,
                        null,
                        SpeechToTextStatus.UnsupportedAudio);
                }

                return new SpeechToTextResult(
                    string.Empty,
                    null,
                    null,
                    SpeechToTextStatus.ProviderUnavailable);
            }

            var json = await response.Content.ReadAsStringAsync(linkedCts.Token);
            var payload = JsonSerializer.Deserialize<GroqTranscriptionEnvelope>(json, JsonOptions);

            if (payload is null || string.IsNullOrWhiteSpace(payload.Text))
            {
                return new SpeechToTextResult(
                    string.Empty,
                    payload?.Language,
                    payload?.Duration,
                    SpeechToTextStatus.EmptyTranscript);
            }

            if (payload.Duration is not { } duration || !double.IsFinite(duration) || duration <= 0)
            {
                return new SpeechToTextResult(
                    string.Empty,
                    payload.Language,
                    null,
                    SpeechToTextStatus.InvalidDuration);
            }

            if (request.MaxDurationSeconds > 0 && duration > request.MaxDurationSeconds)
            {
                return new SpeechToTextResult(
                    string.Empty,
                    payload.Language,
                    duration,
                    SpeechToTextStatus.AudioTooLong);
            }

            return new SpeechToTextResult(
                payload.Text.Trim(),
                payload.Language ?? "es",
                duration,
                SpeechToTextStatus.Success);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Groq STT timed out after {TimeoutSeconds} seconds.", timeoutSeconds);
            return new SpeechToTextResult(string.Empty, null, null, SpeechToTextStatus.Timeout);
        }
        catch (OperationCanceledException)
        {
            return new SpeechToTextResult(string.Empty, null, null, SpeechToTextStatus.Canceled);
        }
        catch (Exception error) when (error is AiProviderException or UnauthorizedAccessException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError("Groq STT processing failed. ErrorType: {ErrorType}", ex.GetType().Name);
            return new SpeechToTextResult(string.Empty, null, null, SpeechToTextStatus.ProviderUnavailable);
        }
    }

    private static string ExtractCleanMediaType(string mediaType)
    {
        var clean = AudioSignatureValidator.NormalizeMediaType(mediaType);
        return clean.Length > 0 ? clean : "audio/webm";
    }

    private static string ResolveFilename(string mediaType)
    {
        var clean = mediaType?.ToLowerInvariant() ?? string.Empty;
        if (clean.Contains("mp4") || clean.Contains("aac") || clean.Contains("m4a"))
            return "audio.mp4";
        if (clean.Contains("ogg"))
            return "audio.ogg";
        if (clean.Contains("wav"))
            return "audio.wav";
        if (clean.Contains("mpeg") || clean.Contains("mp3"))
            return "audio.mp3";

        return "audio.webm";
    }

    private sealed record GroqTranscriptionEnvelope(
        string? Text,
        string? Language,
        double? Duration);
}
