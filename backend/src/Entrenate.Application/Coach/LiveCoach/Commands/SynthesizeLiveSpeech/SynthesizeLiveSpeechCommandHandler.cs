using System;
using System.Threading;
using System.Threading.Tasks;
using Entrenate.Application.Coach.LiveCoach.Models;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Entrenate.Application.Coach.LiveCoach.Commands.SynthesizeLiveSpeech
{
    public sealed class SynthesizeLiveSpeechCommandHandler : IRequestHandler<SynthesizeLiveSpeechCommand, LiveCoachSpeechAudio>
    {
        private readonly ICurrentUserService _currentUserService;
        private readonly ILiveCoachResponseCache _responseCache;
        private readonly ILiveCoachTextToSpeech _textToSpeech;
        private readonly ILogger<SynthesizeLiveSpeechCommandHandler> _logger;

        public SynthesizeLiveSpeechCommandHandler(
            ICurrentUserService currentUserService,
            ILiveCoachResponseCache responseCache,
            ILiveCoachTextToSpeech textToSpeech,
            ILogger<SynthesizeLiveSpeechCommandHandler> logger)
        {
            _currentUserService = currentUserService;
            _responseCache = responseCache;
            _textToSpeech = textToSpeech;
            _logger = logger;
        }

        public async Task<LiveCoachSpeechAudio> Handle(
            SynthesizeLiveSpeechCommand request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUserService.UserId;
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new UnauthorizedAccessException("Usuario no autenticado.");
            }

            if (request.ResponseId == Guid.Empty)
            {
                throw new ArgumentException("El ID de respuesta es obligatorio.", nameof(request.ResponseId));
            }

            if (!_responseCache.TryGet(userId, request.ResponseId, out var approvedText) ||
                string.IsNullOrWhiteSpace(approvedText))
            {
                throw new NotFoundException("La respuesta solicitada no existe o ha expirado.");
            }

            try
            {
                return await _textToSpeech.SynthesizeAsync(approvedText, cancellationToken);
            }
            catch (ExternalServiceException)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                var errorType = ex.GetType().Name;
                _logger.LogError("Live Coach TTS synthesis failed. ErrorType: {ErrorType}", errorType);
                throw new ExternalServiceException(
                    "El servicio de síntesis de voz no está disponible en este momento.",
                    new InvalidOperationException($"TTS provider error: {errorType}."));
            }
        }
    }
}
