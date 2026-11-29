using System;
using System.Threading;
using System.Threading.Tasks;
using Entrenate.Api.Requests.Coach;
using Entrenate.Application.Coach.LiveCoach.Commands.RespondLiveCoach;
using Entrenate.Application.Coach.LiveCoach.Commands.ConfirmLiveCoachAction;
using Entrenate.Application.Coach.LiveCoach.Commands.CancelLiveCoachAction;
using Entrenate.Application.Coach.LiveCoach.Commands.SynthesizeLiveSpeech;
using Entrenate.Application.Coach.LiveCoach.Commands.TranscribeLiveAudio;
using Entrenate.Application.Coach.LiveCoach.Context;
using Entrenate.Application.Coach.LiveCoach.DTOs;
using Entrenate.Application.Coach.LiveCoach.Models;
using Entrenate.Application.Coach.LiveCoach.Proactive;
using Entrenate.Application.Coach.LiveCoach.Queries.EvaluateLiveCoachProactive;
using Entrenate.Application.Coach.LiveCoach.PostSession;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Entrenate.Api.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/coach/live")]
    public sealed class CoachLiveController : ControllerBase
    {
        private const int MaxTranscriptionRequestBytes = (int)TranscribeLiveAudioCommandHandler.MaxAudioBytes + 16 * 1024;
        private readonly ISender _sender;

        public CoachLiveController(ISender sender)
        {
            _sender = sender;
        }

        [HttpPost("transcriptions")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(MaxTranscriptionRequestBytes)]
        [LiveAudioUploadLimit(MaxTranscriptionRequestBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxTranscriptionRequestBytes,
            MemoryBufferThreshold = MaxTranscriptionRequestBytes, ValueLengthLimit = 512, ValueCountLimit = 8)]
        public async Task<IActionResult> Transcribe(
            [FromForm] TranscribeLiveAudioRequest request,
            CancellationToken cancellationToken)
        {
            if (request.Audio == null || request.Audio.Length == 0)
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Audio vacío",
                    Detail = "El archivo de audio es obligatorio.",
                    Status = StatusCodes.Status400BadRequest,
                    Extensions = { ["code"] = "EmptyAudio" }
                });
            }

            if (string.IsNullOrWhiteSpace(request.ClientTurnId))
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "TurnId obligatorio",
                    Detail = "El campo clientTurnId es obligatorio.",
                    Status = StatusCodes.Status400BadRequest,
                    Extensions = { ["code"] = "MissingClientTurnId" }
                });
            }

            var interactionId = request.InteractionId.HasValue && request.InteractionId.Value != Guid.Empty
                ? request.InteractionId.Value
                : Guid.NewGuid();

            var mediaType = !string.IsNullOrWhiteSpace(request.MimeType)
                ? request.MimeType
                : (!string.IsNullOrWhiteSpace(request.Audio.ContentType) ? request.Audio.ContentType : "audio/webm");

            if (request.Audio.Length > TranscribeLiveAudioCommandHandler.MaxAudioBytes)
                return AudioTooLarge();

            await using var stream = request.Audio.OpenReadStream();
            if (!await LiveAudioSignature.MatchesAsync(stream, mediaType, cancellationToken))
                return BadRequest(new ProblemDetails
                {
                    Title = "Audio no soportado",
                    Detail = "El contenido de audio no coincide con un formato compatible.",
                    Status = StatusCodes.Status400BadRequest,
                    Extensions = { ["code"] = "UnsupportedAudio" }
                });

            var command = new TranscribeLiveAudioCommand(
                stream,
                mediaType,
                request.Audio.Length,
                interactionId,
                request.ClientTurnId,
                request.DurationMilliseconds);

            var result = await _sender.Send(command, cancellationToken);

            return result.Status switch
            {
                LiveCoachTranscriptStatus.Success => Ok(new LiveCoachTranscriptionResponseDto(
                    interactionId,
                    request.ClientTurnId,
                    result.Transcript,
                    result.Confidence,
                    result.DetectedLocale,
                    result.IsFinal,
                    "Success")),

                LiveCoachTranscriptStatus.EmptyAudio => BadRequest(new ProblemDetails
                {
                    Title = "Audio vacío",
                    Detail = "El archivo de audio no contiene datos suficientes.",
                    Status = StatusCodes.Status400BadRequest,
                    Extensions = { ["code"] = "EmptyAudio" }
                }),

                LiveCoachTranscriptStatus.UnsupportedAudio => BadRequest(new ProblemDetails
                {
                    Title = "Audio no soportado",
                    Detail = "El formato de audio enviado no es compatible.",
                    Status = StatusCodes.Status400BadRequest,
                    Extensions = { ["code"] = "UnsupportedAudio" }
                }),

                LiveCoachTranscriptStatus.AudioTooLarge => AudioTooLarge(),

                LiveCoachTranscriptStatus.AudioTooLong => BadRequest(new ProblemDetails
                {
                    Title = "Duración excedida",
                        Detail = "La grabación supera el límite de duración.",
                    Status = StatusCodes.Status400BadRequest,
                    Extensions = { ["code"] = "AudioDurationExceeded" }
                }),

                LiveCoachTranscriptStatus.EmptyTranscript => UnprocessableEntity(new ProblemDetails
                {
                    Title = "Transcripción vacía",
                    Detail = "No se detectó habla comprensible en la grabación.",
                    Status = StatusCodes.Status422UnprocessableEntity,
                    Extensions = { ["code"] = "EmptyTranscript" }
                }),

                LiveCoachTranscriptStatus.LowConfidence => UnprocessableEntity(new ProblemDetails
                {
                    Title = "Baja confianza",
                    Detail = "No se pudo transcribir con suficiente claridad.",
                    Status = StatusCodes.Status422UnprocessableEntity,
                    Extensions = { ["code"] = "LowConfidence" }
                }),

                LiveCoachTranscriptStatus.Timeout => StatusCode(
                    StatusCodes.Status504GatewayTimeout,
                    new ProblemDetails
                    {
                        Title = "Tiempo de espera agotado",
                        Detail = "El servicio de transcripción agotó el tiempo de espera.",
                        Status = StatusCodes.Status504GatewayTimeout,
                        Extensions = { ["code"] = "Timeout" }
                    }),

                LiveCoachTranscriptStatus.ProviderUnavailable => StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new ProblemDetails
                    {
                        Title = "Servicio no disponible",
                        Detail = "El servicio de transcripción no está disponible en este momento.",
                        Status = StatusCodes.Status503ServiceUnavailable,
                        Extensions = { ["code"] = "ProviderUnavailable" }
                    }),

                LiveCoachTranscriptStatus.Canceled => StatusCode(
                    499,
                    new ProblemDetails
                    {
                        Title = "Operación cancelada",
                        Detail = "La solicitud fue cancelada por el cliente.",
                        Status = 499,
                        Extensions = { ["code"] = "Canceled" }
                    }),

                _ => StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new ProblemDetails
                    {
                        Title = "Error de transcripción",
                        Detail = "Ocurrió un error inesperado al procesar el audio.",
                        Status = StatusCodes.Status500InternalServerError
                    })
            };
        }

        private ObjectResult AudioTooLarge() => StatusCode(StatusCodes.Status413PayloadTooLarge, new ProblemDetails
        {
            Title = "Audio demasiado grande",
            Detail = "El archivo de audio supera el límite de 2 MB.",
            Status = StatusCodes.Status413PayloadTooLarge,
            Extensions = { ["code"] = "AudioPayloadTooLarge" }
        });

        [HttpPost("respond")]
        public async Task<IActionResult> Respond(
            [FromBody] RespondLiveCoachRequest request,
            CancellationToken cancellationToken)
        {
            if (request.SessionId == Guid.Empty)
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Sesión requerida",
                    Detail = "El campo sessionId es obligatorio.",
                    Status = StatusCodes.Status400BadRequest
                });
            }

            if (string.IsNullOrWhiteSpace(request.ClientTurnId))
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "TurnId obligatorio",
                    Detail = "El campo clientTurnId es obligatorio.",
                    Status = StatusCodes.Status400BadRequest
                });
            }

            if (string.IsNullOrWhiteSpace(request.Text))
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Texto obligatorio",
                    Detail = "El texto de la consulta es obligatorio.",
                    Status = StatusCodes.Status400BadRequest
                });
            }

            ClientSnapshotInput? snapshotInput = null;
            if (request.ClientSnapshot != null)
            {
                snapshotInput = new ClientSnapshotInput(
                    request.ClientSnapshot.ExerciseId,
                    request.ClientSnapshot.SetIndex,
                    request.ClientSnapshot.RestTimer?.IsActive,
                    request.ClientSnapshot.RestTimer?.RemainingSeconds,
                    request.ClientSnapshot.RestTimer?.CapturedAtUtc,
                    request.ClientSnapshot.VisibleExerciseSessionId);
            }

            var command = new RespondLiveCoachCommand(
                request.SessionId,
                request.ClientTurnId,
                string.IsNullOrWhiteSpace(request.InputKind) ? "AudioTranscript" : request.InputKind,
                request.Text,
                snapshotInput);

            var response = await _sender.Send(command, cancellationToken);
            return Ok(response);
        }

        [HttpPost("proactive")]
        public async Task<IActionResult> EvaluateProactive(
            [FromBody] EvaluateLiveCoachProactiveRequest request,
            CancellationToken cancellationToken)
        {
            if (request.SessionId == Guid.Empty)
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Sesión requerida",
                    Detail = "El campo sessionId es obligatorio.",
                    Status = StatusCodes.Status400BadRequest
                });
            }

            var snapshot = request.Snapshot is null
                ? null
                : new LiveCoachProactiveSnapshot(
                    request.Snapshot.RestExerciseSessionId,
                    request.Snapshot.RestStartedAtUtc);
            return Ok(await _sender.Send(
                new EvaluateLiveCoachProactiveQuery(request.SessionId, snapshot),
                cancellationToken));
        }

        [HttpPost("speech")]
        [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
        public async Task<IActionResult> SynthesizeSpeech(
            [FromBody] SynthesizeLiveSpeechRequest request,
            CancellationToken cancellationToken)
        {
            if (request.ResponseId == Guid.Empty)
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "ID de respuesta requerido",
                    Detail = "El campo responseId es obligatorio.",
                    Status = StatusCodes.Status400BadRequest
                });
            }

            var command = new SynthesizeLiveSpeechCommand(request.ResponseId);
            var speechAudio = await _sender.Send(command, cancellationToken);

            return File(speechAudio.AudioStream, speechAudio.ContentType, enableRangeProcessing: true);
        }

        [HttpPost("actions/{actionId:guid}/confirm")]
        public async Task<IActionResult> ConfirmAction(
            Guid actionId,
            [FromBody] ConfirmLiveCoachActionRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _sender.Send(
                new ConfirmLiveCoachActionCommand(actionId, request.RestTimerIsActive),
                cancellationToken);

            return Ok(result);
        }

        [HttpPost("actions/{actionId:guid}/cancel")]
        public async Task<IActionResult> CancelAction(
            Guid actionId,
            CancellationToken cancellationToken)
        {
            await _sender.Send(
                new CancelLiveCoachActionCommand(actionId),
                cancellationToken);

            return NoContent();
        }

        [HttpGet("sessions/{sessionId:guid}/summary")]
        public async Task<IActionResult> GetPostSessionSummary(
            Guid sessionId,
            CancellationToken cancellationToken)
            => Ok(await _sender.Send(
                new GetPostSessionCoachSummaryQuery(sessionId), cancellationToken));

        [HttpPost("sessions/{sessionId:guid}/summary/respond")]
        public async Task<IActionResult> AnswerPostSessionQuestion(
            Guid sessionId,
            [FromBody] PostSessionCoachQuestionRequest request,
            CancellationToken cancellationToken)
            => Ok(await _sender.Send(
                new AnswerPostSessionCoachQuery(sessionId, request.Question), cancellationToken));
    }
}

