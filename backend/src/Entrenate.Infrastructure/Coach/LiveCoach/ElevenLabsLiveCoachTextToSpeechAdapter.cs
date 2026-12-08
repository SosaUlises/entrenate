using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Entrenate.Application.Coach.LiveCoach.Models;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Application.Common.Voice;
using Entrenate.Infrastructure.Coach.Voice;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entrenate.Infrastructure.Coach.LiveCoach
{
    public sealed class ElevenLabsLiveCoachTextToSpeechAdapter : ILiveCoachTextToSpeech
    {
        private readonly ITextToSpeechProvider _provider;
        private readonly ElevenLabsSettings _settings;

        public ElevenLabsLiveCoachTextToSpeechAdapter(
            ITextToSpeechProvider provider,
            IOptions<ElevenLabsSettings> options)
        {
            _provider = provider;
            _settings = options.Value;
        }

        public ElevenLabsLiveCoachTextToSpeechAdapter(
            HttpClient httpClient,
            IOptions<ElevenLabsSettings> options,
            ILogger<ElevenLabsLiveCoachTextToSpeechAdapter> logger)
        {
            _settings = options.Value;
            _provider = new ElevenLabsTextToSpeechProvider(httpClient, options, logger);
        }

        public async Task<LiveCoachSpeechAudio> SynthesizeAsync(
            string text,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new ArgumentException("El texto para síntesis de voz no puede estar vacío.", nameof(text));
            }

            var timeoutSeconds = _settings.TimeoutSeconds > 0 ? _settings.TimeoutSeconds : 15;
            var result = await _provider.SynthesizeAsync(
                new TextToSpeechRequest(text, timeoutSeconds, MaxResponseBytes: 0),
                cancellationToken);

            switch (result.Status)
            {
                case TextToSpeechStatus.Success when result.AudioStream is not null:
                    return new LiveCoachSpeechAudio(result.AudioStream, result.ContentType);

                case TextToSpeechStatus.NotConfigured:
                    result.Dispose();
                    throw new ExternalServiceException(
                        "El servicio de síntesis de voz no está configurado (falta ElevenLabs:ApiKey). Configure la clave en user-secrets o variables de entorno.",
                        new InvalidOperationException("ElevenLabs:ApiKey is missing from configuration."));

                case TextToSpeechStatus.Canceled:
                    result.Dispose();
                    throw new OperationCanceledException(cancellationToken);

                case TextToSpeechStatus.Timeout:
                    result.Dispose();
                    throw new AiProviderException(AiProviderFailure.Timeout);

                default:
                    var statusCode = result.ProviderStatusCode;
                    result.Dispose();
                    if (statusCode.HasValue)
                    {
                        throw new ExternalServiceException(
                            $"El proveedor de voz respondió con error: {statusCode.Value}.",
                            new HttpRequestException(
                                $"ElevenLabs TTS HTTP {statusCode.Value}.",
                                inner: null,
                                statusCode: (HttpStatusCode)statusCode.Value));
                    }

                    throw new ExternalServiceException(
                        "Error de conexión con el proveedor de voz.",
                        new HttpRequestException("ElevenLabs TTS transport error."));
            }
        }
    }
}
