using Entrenate.Api.Configuration;
using Entrenate.Api.Requests.Coach;
using Entrenate.Application.Coach.GlobalCoach.Voice;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Entrenate.Api.Controllers;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
internal sealed class GlobalCoachVoiceEnabledFilterAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var options = context.HttpContext.RequestServices
            .GetRequiredService<IOptions<GlobalCoachVoiceOptions>>()
            .Value;

        if (!options.Enabled)
        {
            context.Result = new NotFoundObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Voz global no habilitada",
                Detail = "La función de voz global no está habilitada en este entorno.",
                Extensions = { ["code"] = "GlobalCoachVoiceDisabled" }
            });
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}

[ApiController]
[Authorize]
[GlobalCoachVoiceEnabledFilter]
public sealed class GlobalCoachVoiceController : ControllerBase
{
    private const int MaxTranscriptionRequestBytes = (int)GlobalCoachVoiceOptions.AbsoluteMaxHttpRequestBytes;

    private readonly IGlobalCoachVoiceService _voiceService;
    private readonly GlobalCoachVoiceOptions _options;

    public GlobalCoachVoiceController(
        IGlobalCoachVoiceService voiceService,
        IOptions<GlobalCoachVoiceOptions> options)
    {
        _voiceService = voiceService;
        _options = options.Value;
    }

    [HttpPost("api/coach/global/voice/transcriptions")]
    [EnableRateLimiting(GlobalCoachRateLimitingConfiguration.GlobalCoachVoiceStt)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxTranscriptionRequestBytes)]
    [LiveAudioUploadLimit(MaxTranscriptionRequestBytes)]
    [RequestFormLimits(
        MultipartBodyLengthLimit = MaxTranscriptionRequestBytes,
        MemoryBufferThreshold = MaxTranscriptionRequestBytes,
        ValueLengthLimit = 512,
        ValueCountLimit = 8)]
    [ProducesResponseType(typeof(GlobalCoachVoiceTranscriptionResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status504GatewayTimeout)]
    public async Task<IActionResult> Transcribe(
        [FromForm] TranscribeGlobalVoiceRequest request,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
            return FeatureDisabledResult();

        if (Request.HasFormContentType && Request.Form.Files.Count > 1)
        {
            return BadRequest(CreateProblem(
                StatusCodes.Status400BadRequest,
                "Múltiples archivos no permitidos",
                "Solo se admite un archivo de audio por solicitud.",
                "UnsupportedAudio"));
        }

        if (request.Audio is null || request.Audio.Length == 0)
        {
            return BadRequest(CreateProblem(
                StatusCodes.Status400BadRequest,
                "Audio vacío",
                "El archivo de audio es obligatorio.",
                "EmptyAudio"));
        }

        if (request.Audio.Length > _options.MaxAudioBytes)
        {
            return StatusCode(
                StatusCodes.Status413PayloadTooLarge,
                CreateProblem(
                    StatusCodes.Status413PayloadTooLarge,
                    "Audio demasiado grande",
                    $"El archivo de audio supera el límite permitido de {_options.MaxAudioBytes / (1024 * 1024)} MB.",
                    "AudioPayloadTooLarge"));
        }

        var mediaType = !string.IsNullOrWhiteSpace(request.Audio.ContentType)
            ? request.Audio.ContentType
            : "audio/webm";

        await using var stream = request.Audio.OpenReadStream();
        var result = await _voiceService.TranscribeAsync(
            new GlobalCoachVoiceTranscriptionRequest(
                stream,
                mediaType,
                request.Audio.Length,
                request.ClientDurationMs),
            cancellationToken);

        return result.Status switch
        {
            GlobalCoachVoiceTranscriptionStatus.Success => Ok(
                new GlobalCoachVoiceTranscriptionResponseDto(result.Text)),

            GlobalCoachVoiceTranscriptionStatus.FeatureDisabled => FeatureDisabledResult(),

            GlobalCoachVoiceTranscriptionStatus.EmptyAudio => BadRequest(CreateProblem(
                StatusCodes.Status400BadRequest,
                "Audio vacío",
                "El archivo de audio no contiene datos suficientes.",
                "EmptyAudio")),

            GlobalCoachVoiceTranscriptionStatus.AudioTooLarge => StatusCode(
                StatusCodes.Status413PayloadTooLarge,
                CreateProblem(
                    StatusCodes.Status413PayloadTooLarge,
                    "Audio demasiado grande",
                    "El archivo de audio supera el tamaño máximo permitido.",
                    "AudioPayloadTooLarge")),

            GlobalCoachVoiceTranscriptionStatus.UnsupportedAudio => BadRequest(CreateProblem(
                StatusCodes.Status400BadRequest,
                "Audio no soportado",
                "El formato o contenido del audio no es compatible.",
                "UnsupportedAudio")),

            GlobalCoachVoiceTranscriptionStatus.AudioTooLong => BadRequest(CreateProblem(
                StatusCodes.Status400BadRequest,
                "Duración excedida",
                "La grabación supera el límite de duración permitido.",
                "AudioDurationExceeded")),

            GlobalCoachVoiceTranscriptionStatus.EmptyTranscript => UnprocessableEntity(CreateProblem(
                StatusCodes.Status422UnprocessableEntity,
                "Transcripción vacía",
                "No se detectó habla comprensible en la grabación.",
                "EmptyTranscript")),

            GlobalCoachVoiceTranscriptionStatus.InvalidDuration => StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                CreateProblem(
                    StatusCodes.Status503ServiceUnavailable,
                    "Respuesta inválida del proveedor",
                    "No se pudo verificar la duración del audio transcripto.",
                    "SttProviderUnavailable")),

            GlobalCoachVoiceTranscriptionStatus.Timeout => StatusCode(
                StatusCodes.Status504GatewayTimeout,
                CreateProblem(
                    StatusCodes.Status504GatewayTimeout,
                    "Tiempo de espera agotado",
                    "El servicio de transcripción agotó el tiempo de espera.",
                    "SttTimeout")),

            GlobalCoachVoiceTranscriptionStatus.RateLimited => StatusCode(
                StatusCodes.Status429TooManyRequests,
                CreateProblem(
                    StatusCodes.Status429TooManyRequests,
                    "Demasiadas solicitudes",
                    "Superaste el límite temporal de transcripciones de voz.",
                    "CoachRateLimited")),

            GlobalCoachVoiceTranscriptionStatus.Canceled => StatusCode(
                499,
                CreateProblem(
                    499,
                    "Operación cancelada",
                    "La solicitud de transcripción fue cancelada.",
                    "Canceled")),

            _ => StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                CreateProblem(
                    StatusCodes.Status503ServiceUnavailable,
                    "Servicio no disponible",
                    "El servicio de transcripción no está disponible en este momento.",
                    "SttProviderUnavailable"))
        };
    }

    [HttpPost("api/coach/global/conversations/{conversationId:guid}/turns/{turnId:guid}/speech")]
    [EnableRateLimiting(GlobalCoachRateLimitingConfiguration.GlobalCoachVoiceTts)]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status504GatewayTimeout)]
    public async Task<IActionResult> SynthesizeTurnSpeech(
        Guid conversationId,
        Guid turnId,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
            return FeatureDisabledResult();

        var result = await _voiceService.SynthesizeTurnSpeechAsync(
            conversationId,
            turnId,
            cancellationToken);

        if (result.Status == GlobalCoachVoiceSpeechStatus.Success && result.AudioStream is not null)
        {
            Response.Headers.CacheControl = "no-store";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(result.AudioStream, "audio/mpeg");
        }

        await result.DisposeAsync();

        return result.Status switch
        {
            GlobalCoachVoiceSpeechStatus.FeatureDisabled => FeatureDisabledResult(),

            GlobalCoachVoiceSpeechStatus.TurnNotFound => NotFound(CreateProblem(
                StatusCodes.Status404NotFound,
                "Turno no encontrado",
                "No se encontró el turno solicitado para sintetizar.",
                "TurnNotFound")),

            GlobalCoachVoiceSpeechStatus.TurnNotCompleted => Conflict(CreateProblem(
                StatusCodes.Status409Conflict,
                "Turno no disponible para síntesis",
                "Solo se pueden sintetizar turnos completados del Coach.",
                "TurnNotSpeakable")),

            GlobalCoachVoiceSpeechStatus.EmptyResponse => UnprocessableEntity(CreateProblem(
                StatusCodes.Status422UnprocessableEntity,
                "Respuesta vacía",
                "El turno no contiene texto válido para sintetizar.",
                "EmptyCoachResponse")),

            GlobalCoachVoiceSpeechStatus.TextTooLong => UnprocessableEntity(CreateProblem(
                StatusCodes.Status422UnprocessableEntity,
                "Respuesta demasiado extensa para síntesis",
                "La respuesta supera el límite actual de síntesis por voz. Podés leerla completa en pantalla.",
                "SpeechTextTooLong")),

            GlobalCoachVoiceSpeechStatus.AudioTooLarge => StatusCode(
                StatusCodes.Status502BadGateway,
                CreateProblem(
                    StatusCodes.Status502BadGateway,
                    "Audio de respuesta demasiado grande",
                    "El audio generado por el proveedor supera el límite permitido.",
                    "TtsAudioTooLarge")),

            GlobalCoachVoiceSpeechStatus.Timeout => StatusCode(
                StatusCodes.Status504GatewayTimeout,
                CreateProblem(
                    StatusCodes.Status504GatewayTimeout,
                    "Tiempo de espera agotado",
                    "El servicio de síntesis de voz agotó el tiempo de espera.",
                    "TtsTimeout")),

            GlobalCoachVoiceSpeechStatus.RateLimited => StatusCode(
                StatusCodes.Status429TooManyRequests,
                CreateProblem(
                    StatusCodes.Status429TooManyRequests,
                    "Demasiadas solicitudes",
                    "Superaste el límite temporal de síntesis de voz.",
                    "CoachRateLimited")),

            GlobalCoachVoiceSpeechStatus.Canceled => StatusCode(
                499,
                CreateProblem(
                    499,
                    "Operación cancelada",
                    "La solicitud de síntesis de voz fue cancelada.",
                    "Canceled")),

            _ => StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                CreateProblem(
                    StatusCodes.Status503ServiceUnavailable,
                    "Servicio no disponible",
                    "El servicio de síntesis de voz no está disponible en este momento.",
                    "TtsProviderUnavailable"))
        };
    }

    private NotFoundObjectResult FeatureDisabledResult() => NotFound(CreateProblem(
        StatusCodes.Status404NotFound,
        "Voz global no habilitada",
        "La función de voz global no está habilitada en este entorno.",
        "GlobalCoachVoiceDisabled"));

    private static ProblemDetails CreateProblem(int status, string title, string detail, string code) => new()
    {
        Status = status,
        Title = title,
        Detail = detail,
        Extensions = { ["code"] = code }
    };
}
