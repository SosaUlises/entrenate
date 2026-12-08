/**
 * Ordered MediaRecorder MIME candidates compatible with backend AudioSignatureValidator
 * (webm, mp4/m4a, ogg, wav, aac, mp3). Never renames a container to a different extension.
 */
export const PREFERRED_RECORDER_MIME_TYPES = [
  "audio/webm;codecs=opus",
  "audio/webm",
  "audio/mp4;codecs=mp4a.40.2",
  "audio/mp4",
  "audio/ogg;codecs=opus",
] as const;

const BACKEND_COMPATIBLE_BASE_MIMES = new Set([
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
  "audio/mp3",
]);

export function normalizeBaseAudioMimeType(mimeType: string | null | undefined): string {
  if (!mimeType) return "";
  const semiIndex = mimeType.indexOf(";");
  const clean = semiIndex >= 0 ? mimeType.slice(0, semiIndex) : mimeType;
  return clean.trim().toLowerCase();
}

export function isBackendCompatibleAudioMime(mimeType: string | null | undefined): boolean {
  const base = normalizeBaseAudioMimeType(mimeType);
  return base.length > 0 && BACKEND_COMPATIBLE_BASE_MIMES.has(base);
}

/**
 * Selects the best supported MediaRecorder MIME type in priority order.
 * Returns null if none of the explicit candidates reports supported (caller may still attempt
 * browser default constructor and validate the effective recorder/Blob MIME afterwards).
 */
export function selectSupportedRecorderMimeType(
  isTypeSupported?: (mimeType: string) => boolean,
): string | null {
  if (typeof isTypeSupported !== "function") return null;

  for (const candidate of PREFERRED_RECORDER_MIME_TYPES) {
    try {
      if (isTypeSupported(candidate)) return candidate;
    } catch {
      // Ignore browser-specific exceptions on isTypeSupported
    }
  }
  return null;
}

/**
 * Resolves an honest filename extension matching the real audio container.
 * Never labels WebM/Ogg/MP4 as MP3.
 */
export function resolveAudioFilename(mimeType: string | null | undefined): string {
  const base = normalizeBaseAudioMimeType(mimeType);
  if (base === "audio/mp4" || base === "audio/m4a" || base === "audio/x-m4a") return "voice.m4a";
  if (base === "audio/ogg") return "voice.ogg";
  if (base === "audio/wav" || base === "audio/wave" || base === "audio/x-wav") return "voice.wav";
  if (base === "audio/aac") return "voice.aac";
  if (base === "audio/mpeg" || base === "audio/mp3") return "voice.mp3";
  return "voice.webm";
}
