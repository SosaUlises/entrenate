namespace Entrenate.Application.Common.Voice;

/// <summary>
/// Validates declared audio media types against the initial 12-byte container header.
/// Note: Container header recognition is a fast structural guard, not full audio decoding.
/// </summary>
public static class AudioSignatureValidator
{
    public const int MinimumHeaderBytes = 12;

    private static readonly HashSet<string> AllowedMediaTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "audio/webm",
        "audio/ogg",
        "audio/mp4",
        "audio/m4a",
        "audio/x-m4a",
        "audio/wav",
        "audio/wave",
        "audio/x-wav",
        "audio/aac",
        "audio/mpeg",
        "audio/mp3"
    };

    public static string NormalizeMediaType(string? mediaType)
    {
        if (string.IsNullOrWhiteSpace(mediaType))
            return string.Empty;

        var semiIndex = mediaType.IndexOf(';');
        var clean = semiIndex >= 0 ? mediaType[..semiIndex] : mediaType;
        return clean.Trim().ToLowerInvariant();
    }

    public static bool IsAllowedMediaType(string? mediaType)
    {
        var normalized = NormalizeMediaType(mediaType);
        return normalized.Length > 0 && AllowedMediaTypes.Contains(normalized);
    }

    public static async Task<bool> MatchesAsync(
        Stream stream,
        string? mediaType,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var normalized = NormalizeMediaType(mediaType);
        if (normalized.Length == 0 || !AllowedMediaTypes.Contains(normalized))
            return false;

        var originalPosition = stream.CanSeek ? stream.Position : 0;
        var header = new byte[MinimumHeaderBytes];
        var count = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);

        if (stream.CanSeek)
            stream.Position = originalPosition;

        return HasSignature(header.AsSpan(0, count), normalized);
    }

    public static bool HasSignature(ReadOnlySpan<byte> bytes, string? mediaType)
    {
        if (bytes.Length < MinimumHeaderBytes)
            return false;

        var normalized = NormalizeMediaType(mediaType);
        return normalized switch
        {
            "audio/webm" => bytes.StartsWith(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }),
            "audio/ogg" => bytes.StartsWith("OggS"u8),
            "audio/mp4" or "audio/m4a" or "audio/x-m4a" => bytes[4..8].SequenceEqual("ftyp"u8),
            "audio/wav" or "audio/wave" or "audio/x-wav" =>
                (bytes.StartsWith("RIFF"u8) || bytes.StartsWith("RF64"u8)) && bytes[8..12].SequenceEqual("WAVE"u8),
            "audio/aac" => bytes.StartsWith("ID3"u8) || (bytes[0] == 0xFF && (bytes[1] & 0xF6) == 0xF0),
            "audio/mpeg" or "audio/mp3" => bytes.StartsWith("ID3"u8) || (bytes[0] == 0xFF && (bytes[1] & 0xE6) > 0xE0),
            _ => false
        };
    }
}
