using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Voice;
using Entrenate.Infrastructure.Coach.LiveCoach;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entrenate.Infrastructure.Coach.Voice;

public sealed class ElevenLabsTextToSpeechProvider : ITextToSpeechProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly HttpClient _httpClient;
    private readonly ElevenLabsSettings _settings;
    private readonly ILogger _logger;

    public ElevenLabsTextToSpeechProvider(
        HttpClient httpClient,
        IOptions<ElevenLabsSettings> options,
        ILogger<ElevenLabsTextToSpeechProvider> logger)
        : this(httpClient, options, (ILogger)logger)
    {
    }

    internal ElevenLabsTextToSpeechProvider(
        HttpClient httpClient,
        IOptions<ElevenLabsSettings> options,
        ILogger logger)
    {
        _httpClient = httpClient;
        _settings = options.Value;
        _logger = logger;
    }

    public async Task<TextToSpeechResult> SynthesizeAsync(
        TextToSpeechRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
            throw new ArgumentException("El texto para síntesis de voz no puede estar vacío.", nameof(request));

        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            _logger.LogError(
                "ElevenLabs TTS: ApiKey no está configurada. Configure 'ElevenLabs:ApiKey' en user-secrets o 'ElevenLabs__ApiKey' en variables de entorno.");
            return new TextToSpeechResult(TextToSpeechStatus.NotConfigured);
        }

        var timeoutSeconds = request.TimeoutSeconds > 0
            ? request.TimeoutSeconds
            : (_settings.TimeoutSeconds > 0 ? _settings.TimeoutSeconds : 15);
        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        var voiceId = string.IsNullOrWhiteSpace(_settings.VoiceId)
            ? "21m00Tcm4TlvDq8ikWAM"
            : _settings.VoiceId.Trim();

        var outputFormat = string.IsNullOrWhiteSpace(_settings.OutputFormat)
            ? "mp3_44100_128"
            : _settings.OutputFormat.Trim();

        var url = $"text-to-speech/{voiceId}?output_format={outputFormat}";

        // Privacy: Payload only contains authorized text and voice parameters.
        // Zero user IDs, zero conversation IDs, zero training context.
        var payload = new
        {
            text = request.Text,
            model_id = string.IsNullOrWhiteSpace(_settings.ModelId) ? "eleven_multilingual_v2" : _settings.ModelId.Trim(),
            voice_settings = new
            {
                stability = 0.5,
                similarity_boost = 0.75
            }
        };

        var json = JsonSerializer.Serialize(payload, JsonOptions);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("audio/mpeg"));
        httpRequest.Headers.TryAddWithoutValidation("xi-api-key", _settings.ApiKey);

        var startedAt = Stopwatch.GetTimestamp();
        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(
                httpRequest,
                HttpCompletionOption.ResponseHeadersRead,
                linkedCts.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new TextToSpeechResult(
                TextToSpeechStatus.Canceled,
                totalDurationMs: Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
        }
        catch (OperationCanceledException)
        {
            _logger.LogError("ElevenLabs TTS request timed out after {TimeoutSeconds}s.", timeoutSeconds);
            return new TextToSpeechResult(
                TextToSpeechStatus.Timeout,
                totalDurationMs: Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
        }
        catch (Exception error) when (error is AiProviderException or UnauthorizedAccessException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError("HTTP request to ElevenLabs TTS failed. ErrorType: {ErrorType}", ex.GetType().Name);
            return new TextToSpeechResult(
                TextToSpeechStatus.ProviderUnavailable,
                totalDurationMs: Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
        }

        var ttfbMs = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("ElevenLabs TTS returned HTTP {StatusCode}.", (int)response.StatusCode);
                return new TextToSpeechResult(
                    TextToSpeechStatus.ProviderUnavailable,
                    timeToFirstByteMs: ttfbMs,
                    totalDurationMs: Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds,
                    providerStatusCode: (int)response.StatusCode);
            }

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (!string.IsNullOrWhiteSpace(mediaType) &&
                !mediaType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("ElevenLabs TTS returned unexpected Content-Type: {MediaType}.", mediaType);
                return new TextToSpeechResult(
                    TextToSpeechStatus.InvalidProviderPayload,
                    timeToFirstByteMs: ttfbMs,
                    totalDurationMs: Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            }

            var resolvedMediaType = string.IsNullOrWhiteSpace(mediaType) ? "audio/mpeg" : mediaType;
            var maxResponseBytes = request.MaxResponseBytes;

            if (maxResponseBytes > 0 &&
                response.Content.Headers.ContentLength is long declaredLength &&
                declaredLength > maxResponseBytes)
            {
                _logger.LogWarning(
                    "ElevenLabs TTS response Content-Length {DeclaredLength} exceeds limit {MaxBytes}.",
                    declaredLength,
                    maxResponseBytes);
                return new TextToSpeechResult(
                    TextToSpeechStatus.AudioTooLarge,
                    timeToFirstByteMs: ttfbMs,
                    totalDurationMs: Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            }

            var memoryStream = new MemoryStream();
            try
            {
                await using var responseStream = await response.Content.ReadAsStreamAsync(linkedCts.Token);
                var buffer = new byte[16 * 1024];
                long totalBytesRead = 0;

                while (true)
                {
                    var bytesRead = await responseStream.ReadAsync(buffer, linkedCts.Token);
                    if (bytesRead == 0)
                        break;

                    totalBytesRead += bytesRead;
                    if (maxResponseBytes > 0 && totalBytesRead > maxResponseBytes)
                    {
                        memoryStream.Dispose();
                        _logger.LogWarning(
                            "ElevenLabs TTS streamed payload exceeded limit {MaxBytes}.",
                            maxResponseBytes);
                        return new TextToSpeechResult(
                            TextToSpeechStatus.AudioTooLarge,
                            timeToFirstByteMs: ttfbMs,
                            totalDurationMs: Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
                    }

                    memoryStream.Write(buffer, 0, bytesRead);
                }

                if (totalBytesRead == 0)
                {
                    memoryStream.Dispose();
                    return new TextToSpeechResult(
                        TextToSpeechStatus.InvalidProviderPayload,
                        timeToFirstByteMs: ttfbMs,
                        totalDurationMs: Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
                }

                memoryStream.Position = 0;
                return new TextToSpeechResult(
                    TextToSpeechStatus.Success,
                    audioStream: memoryStream,
                    contentType: resolvedMediaType,
                    byteLength: totalBytesRead,
                    timeToFirstByteMs: ttfbMs,
                    totalDurationMs: Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                memoryStream.Dispose();
                return new TextToSpeechResult(
                    TextToSpeechStatus.Canceled,
                    timeToFirstByteMs: ttfbMs,
                    totalDurationMs: Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            }
            catch (OperationCanceledException)
            {
                memoryStream.Dispose();
                _logger.LogError("ElevenLabs TTS stream read timed out after {TimeoutSeconds}s.", timeoutSeconds);
                return new TextToSpeechResult(
                    TextToSpeechStatus.Timeout,
                    timeToFirstByteMs: ttfbMs,
                    totalDurationMs: Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            }
            catch (Exception error) when (error is AiProviderException or UnauthorizedAccessException)
            {
                memoryStream.Dispose();
                throw;
            }
            catch (Exception ex)
            {
                memoryStream.Dispose();
                _logger.LogError("ElevenLabs TTS stream reading failed. ErrorType: {ErrorType}", ex.GetType().Name);
                return new TextToSpeechResult(
                    TextToSpeechStatus.ProviderUnavailable,
                    timeToFirstByteMs: ttfbMs,
                    totalDurationMs: Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            }
        }
    }
}
