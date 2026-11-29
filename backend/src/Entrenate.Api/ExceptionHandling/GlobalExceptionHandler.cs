using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Api.Configuration;

namespace Entrenate.Api.ExceptionHandling
{
    public class GlobalExceptionHandler : IExceptionHandler
    {
        private readonly ILogger<GlobalExceptionHandler> _logger;

        public GlobalExceptionHandler(
            ILogger<GlobalExceptionHandler> logger)
        {
            _logger = logger;
        }

        public async ValueTask<bool> TryHandleAsync(
            HttpContext httpContext,
            Exception exception,
            CancellationToken cancellationToken)
        {
            if (exception is AiProviderException providerError)
                return await WriteAiProviderErrorAsync(httpContext, providerError, cancellationToken);

            var problemDetails = exception switch
            {
                FluentValidation.ValidationException validationException =>
                    CreateValidationProblemDetails(validationException),

                UnauthorizedAccessException =>
                    new ProblemDetails
                    {
                        Status = StatusCodes.Status401Unauthorized,
                        Title = "No autorizado",
                        Detail = exception.Message
                    },

                NotFoundException =>
                    new ProblemDetails
                    {
                        Status = StatusCodes.Status404NotFound,
                        Title = "Recurso no encontrado",
                        Detail = exception.Message
                    },

                ConflictException =>
                    new ProblemDetails
                    {
                        Status = StatusCodes.Status409Conflict,
                        Title = "Conflicto",
                        Detail = exception.Message
                    },

                ExternalServiceException =>
                    new ProblemDetails
                    {
                        Status = StatusCodes.Status502BadGateway,
                        Title = "Servicio externo no disponible",
                        Detail = "No se pudo completar la operación. Intentá nuevamente."
                    },

                BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } =>
                    new ProblemDetails
                    {
                        Status = StatusCodes.Status413PayloadTooLarge,
                        Title = "El cuerpo de la solicitud supera el tamaño permitido."
                    },

                _ =>
                    new ProblemDetails
                    {
                        Status = StatusCodes.Status500InternalServerError,
                        Title = "Error interno del servidor",
                        Detail = "Ocurrió un error inesperado."
                    }
            };

            if (problemDetails.Status is
                StatusCodes.Status500InternalServerError or
                StatusCodes.Status502BadGateway)
            {
                _logger.LogError(
                    "Request failed. Route: {Route}, Status: {Status}, ErrorType: {ErrorType}, TraceId: {TraceId}",
                    PrivacySafeDiagnostics.GetRouteTemplate(httpContext), problemDetails.Status,
                    exception.GetBaseException().GetType().Name, httpContext.TraceIdentifier);
            }

            httpContext.Response.StatusCode =
                problemDetails.Status
                ?? StatusCodes.Status500InternalServerError;

            await httpContext.Response.WriteAsJsonAsync(
                problemDetails,
                cancellationToken);

            return true;
        }

        private static async Task<bool> WriteAiProviderErrorAsync(HttpContext context,
            AiProviderException error, CancellationToken cancellationToken)
        {
            var (status, title, code) = error.Failure switch
            {
                AiProviderFailure.LocalLimit => (429, "Límite temporal de Coach", "CoachRateLimited"),
                AiProviderFailure.ProviderRateLimited => (503, "Coach está ocupado", "ProviderRateLimited"),
                AiProviderFailure.ProviderAuthorizationFailed => (503, "Coach no está disponible", "ProviderAuthorizationFailed"),
                AiProviderFailure.Timeout => (504, "Coach no respondió a tiempo", "ProviderTimeout"),
                _ => (503, "Coach no está disponible", "ProviderUnavailable")
            };

            context.Response.StatusCode = status;
            context.Response.Headers.CacheControl = "no-store";
            if (error.RetryAfter is { } retryAfter)
                context.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
                    .ToString(System.Globalization.CultureInfo.InvariantCulture);

            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = status,
                Title = title,
                Extensions = { ["code"] = code }
            }, options: null, contentType: "application/problem+json", cancellationToken: cancellationToken);
            return true;
        }

        private static ProblemDetails CreateValidationProblemDetails(
             FluentValidation.ValidationException exception)
        {
            var errors = exception.Errors
                .GroupBy(error => error.PropertyName)
                .ToDictionary(
                    group => group.Key,
                    group => group
                        .Select(error => error.ErrorMessage)
                        .ToArray());

            return new ValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Error de validación"
            };
        }
    }
}
