namespace Entrenate.Application.Coach.GlobalCoach.Voice;

/// <summary>
/// Startup-validated configuration for Global Coach Voice (STT &amp; TTS).
/// Disabled by default (Enabled = false). Byte and character limits are explicitly separated.
/// </summary>
public sealed class GlobalCoachVoiceOptions
{
    public const string SectionName = "GlobalCoachVoice";

    public const long DefaultMinAudioBytes = 1024L;
    public const long DefaultMaxAudioBytes = 3L * 1024L * 1024L; // 3 MB = 3,145,728 bytes
    public const long DefaultMultipartOverheadBytes = 64L * 1024L; // 64 KB multipart headers/boundaries
    /// <summary>
    /// Absolute HTTP request body ceiling enforced by Kestrel, RequestFormLimits, and MemoryBufferThreshold.
    /// Configured MaxAudioBytes + MultipartOverheadBytes must never exceed this ceiling.
    /// </summary>
    public const long AbsoluteMaxHttpRequestBytes = DefaultMaxAudioBytes + DefaultMultipartOverheadBytes;
    public const int DefaultClientMaxDurationSeconds = 30;
    public const int DefaultServerMaxDurationSeconds = 35;
    public const int DefaultSttTimeoutSeconds = 12;
    public const int DefaultMaxSpokenChars = 600;
    public const int DefaultTtsTimeoutSeconds = 15;
    public const long DefaultMaxTtsAudioBytes = 2L * 1024L * 1024L; // 2 MB bounded buffered MP3 response

    /// <summary>
    /// Mandatory backend feature flag. Default is false.
    /// </summary>
    public bool Enabled { get; set; } = false;

    public long MinAudioBytes { get; set; } = DefaultMinAudioBytes;

    public long MaxAudioBytes { get; set; } = DefaultMaxAudioBytes;

    public long MultipartOverheadBytes { get; set; } = DefaultMultipartOverheadBytes;

    public int ClientMaxDurationSeconds { get; set; } = DefaultClientMaxDurationSeconds;

    public int ServerMaxDurationSeconds { get; set; } = DefaultServerMaxDurationSeconds;

    public int SttTimeoutSeconds { get; set; } = DefaultSttTimeoutSeconds;

    /// <summary>
    /// Provisional maximum spoken character count after conservative normalization.
    /// Exceeding this limit does NOT truncate; it returns SpeechTextTooLong so the full written reply is shown.
    /// </summary>
    public int MaxSpokenChars { get; set; } = DefaultMaxSpokenChars;

    public int TtsTimeoutSeconds { get; set; } = DefaultTtsTimeoutSeconds;

    public long MaxTtsAudioBytes { get; set; } = DefaultMaxTtsAudioBytes;

    public long MaxHttpRequestBytes => MaxAudioBytes + MultipartOverheadBytes;

    public static IReadOnlyList<string> Validate(GlobalCoachVoiceOptions? options)
    {
        if (options is null)
            return ["GlobalCoachVoice no puede ser nulo."];

        var errors = new List<string>();

        if (options.MinAudioBytes is < 16 or > 65_536)
            errors.Add("GlobalCoachVoice:MinAudioBytes debe estar entre 16 y 65536 bytes.");

        if (options.MaxAudioBytes < options.MinAudioBytes || options.MaxAudioBytes > DefaultMaxAudioBytes)
            errors.Add($"GlobalCoachVoice:MaxAudioBytes debe ser >= MinAudioBytes y <= {DefaultMaxAudioBytes} bytes (3 MB).");

        if (options.MultipartOverheadBytes is < 4096 or > DefaultMultipartOverheadBytes)
            errors.Add($"GlobalCoachVoice:MultipartOverheadBytes debe estar entre 4096 y {DefaultMultipartOverheadBytes} bytes.");

        if (options.MaxAudioBytes + options.MultipartOverheadBytes > AbsoluteMaxHttpRequestBytes)
            errors.Add($"GlobalCoachVoice:MaxAudioBytes + MultipartOverheadBytes no puede superar el techo HTTP de {AbsoluteMaxHttpRequestBytes} bytes.");

        if (options.ClientMaxDurationSeconds is < 5 or > 120)
            errors.Add("GlobalCoachVoice:ClientMaxDurationSeconds debe estar entre 5 y 120 segundos.");

        if (options.ServerMaxDurationSeconds < options.ClientMaxDurationSeconds || options.ServerMaxDurationSeconds > 150)
            errors.Add("GlobalCoachVoice:ServerMaxDurationSeconds debe ser >= ClientMaxDurationSeconds y <= 150 segundos.");

        if (options.SttTimeoutSeconds is < 2 or > 60)
            errors.Add("GlobalCoachVoice:SttTimeoutSeconds debe estar entre 2 y 60 segundos.");

        if (options.MaxSpokenChars is < 50 or > 4000)
            errors.Add("GlobalCoachVoice:MaxSpokenChars debe estar entre 50 y 4000 caracteres.");

        if (options.TtsTimeoutSeconds is < 2 or > 60)
            errors.Add("GlobalCoachVoice:TtsTimeoutSeconds debe estar entre 2 y 60 segundos.");

        if (options.MaxTtsAudioBytes is < 16_384 or > 10L * 1024L * 1024L)
            errors.Add("GlobalCoachVoice:MaxTtsAudioBytes debe estar entre 16384 y 10485760 bytes (10 MB).");

        return errors;
    }
}
