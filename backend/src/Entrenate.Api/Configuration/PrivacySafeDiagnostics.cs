using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Entrenate.Api.Configuration;

public static class PrivacySafeDiagnostics
{
    public static WebApplicationBuilder AddPrivacySafeDiagnostics(this WebApplicationBuilder builder)
    {
        // ASP.NET Core logs the original exception even when the application handles it.
        builder.Logging.AddFilter("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", LogLevel.None);
        builder.Services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                // Model-binding messages may quote submitted values or parser details.
                var errors = context.ModelState
                    .Where(entry => entry.Value?.Errors.Count > 0)
                    .ToDictionary(entry => entry.Key, _ => new[] { "Revisá el valor ingresado." });

                return new BadRequestObjectResult(new ValidationProblemDetails(errors)
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Error de validación"
                });
            };
        });
        return builder;
    }

    public static string GetRouteTemplate(HttpContext context) =>
        (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText
        ?? (context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Endpoint as RouteEndpoint)
            ?.RoutePattern.RawText
        ?? "unmatched";
}
