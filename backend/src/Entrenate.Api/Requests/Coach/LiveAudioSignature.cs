namespace Entrenate.Api.Requests.Coach;

internal static class LiveAudioSignature
{
    public static async Task<bool> MatchesAsync(Stream stream, string mediaType, CancellationToken cancellationToken)
    {
        var header = new byte[12];
        var count = await stream.ReadAtLeastAsync(header, header.Length, false, cancellationToken);
        stream.Position = 0;
        return HasSignature(header.AsSpan(0, count), mediaType.Split(';', 2)[0].Trim().ToLowerInvariant());
    }

    private static bool HasSignature(ReadOnlySpan<byte> bytes, string mediaType)
    {
        if (bytes.Length < 12)
            return false;

        return mediaType switch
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
