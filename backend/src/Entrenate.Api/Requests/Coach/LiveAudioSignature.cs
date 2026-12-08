using Entrenate.Application.Common.Voice;

namespace Entrenate.Api.Requests.Coach;

internal static class LiveAudioSignature
{
    public static Task<bool> MatchesAsync(Stream stream, string mediaType, CancellationToken cancellationToken)
        => AudioSignatureValidator.MatchesAsync(stream, mediaType, cancellationToken);
}
