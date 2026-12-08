using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Entrenate.Application.Coach.LiveCoach.Commands.TranscribeLiveAudio;
using Entrenate.Application.Coach.LiveCoach.Models;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Application.Common.Voice;
using Entrenate.Infrastructure.Coach.Conversation;
using Entrenate.Infrastructure.Coach.Voice;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entrenate.Infrastructure.Coach.LiveCoach
{
    public sealed class GroqLiveCoachSpeechToTextAdapter : ILiveCoachSpeechToText
    {
        private readonly ISpeechToTextProvider _provider;
        private readonly GroqSettings _settings;

        public GroqLiveCoachSpeechToTextAdapter(
            ISpeechToTextProvider provider,
            IOptions<GroqSettings> options)
        {
            _provider = provider;
            _settings = options.Value;
        }

        public GroqLiveCoachSpeechToTextAdapter(
            HttpClient httpClient,
            IOptions<GroqSettings> options,
            ILogger<GroqLiveCoachSpeechToTextAdapter> logger)
        {
            _settings = options.Value;
            _provider = new GroqSpeechToTextProvider(httpClient, options, logger);
        }

        public async Task<LiveCoachTranscriptResult> TranscribeAsync(
            LiveCoachAudioInput input,
            CancellationToken cancellationToken = default)
        {
            var timeoutSeconds = _settings.SttTimeoutSeconds > 0 ? _settings.SttTimeoutSeconds : 10;
            var request = new SpeechToTextRequest(
                input.Content,
                input.MediaType,
                input.ByteLength,
                string.IsNullOrWhiteSpace(input.Locale) ? "es" : input.Locale,
                TranscribeLiveAudioCommandHandler.MaxDurationMs / 1000d,
                timeoutSeconds,
                input.InteractionId);

            var result = await _provider.TranscribeAsync(request, cancellationToken);

            if (result.Status == SpeechToTextStatus.InvalidDuration)
                throw new AiProviderException(AiProviderFailure.ProviderUnavailable);

            var mappedStatus = result.Status switch
            {
                SpeechToTextStatus.Success => LiveCoachTranscriptStatus.Success,
                SpeechToTextStatus.UnsupportedAudio => LiveCoachTranscriptStatus.UnsupportedAudio,
                SpeechToTextStatus.AudioTooLong => LiveCoachTranscriptStatus.AudioTooLong,
                SpeechToTextStatus.EmptyTranscript => LiveCoachTranscriptStatus.EmptyTranscript,
                SpeechToTextStatus.Timeout => LiveCoachTranscriptStatus.Timeout,
                SpeechToTextStatus.Canceled => LiveCoachTranscriptStatus.Canceled,
                _ => LiveCoachTranscriptStatus.ProviderUnavailable
            };

            return new LiveCoachTranscriptResult(
                result.Text,
                null,
                result.DetectedLocale,
                true,
                mappedStatus);
        }
    }
}
