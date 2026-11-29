using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Entrenate.Api.Requests.Coach;

[AttributeUsage(AttributeTargets.Method)]
internal sealed class LiveAudioUploadLimitAttribute(long maxBytes) : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (context.HttpContext.Request.ContentLength > maxBytes)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status413PayloadTooLarge,
                Title = "El cuerpo de la solicitud supera el tamaño permitido.",
                Extensions = { ["code"] = "AudioPayloadTooLarge" }
            }) { StatusCode = StatusCodes.Status413PayloadTooLarge };
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
