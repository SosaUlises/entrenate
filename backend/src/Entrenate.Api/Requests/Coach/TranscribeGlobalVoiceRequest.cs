using Microsoft.AspNetCore.Http;

namespace Entrenate.Api.Requests.Coach;

public sealed class TranscribeGlobalVoiceRequest
{
    public IFormFile? Audio { get; set; }

    /// <summary>
    /// Optional client-reported duration in milliseconds. Informative only; never source of truth.
    /// </summary>
    public int? ClientDurationMs { get; set; }
}
