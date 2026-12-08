import { isValidUuid } from "../../utils/global-coach-validation";
import {
  GLOBAL_VOICE_MAX_AUDIO_BYTES,
  GLOBAL_VOICE_MAX_TTS_AUDIO_BYTES,
  GLOBAL_VOICE_MIN_AUDIO_BYTES,
  type GlobalVoiceError,
} from "../types/global-coach-voice.types";
import {
  createClientVoiceError,
  normalizeVoiceHttpError,
} from "../utils/global-coach-voice-errors";
import {
  isBackendCompatibleAudioMime,
  normalizeBaseAudioMimeType,
  resolveAudioFilename,
} from "../utils/global-coach-voice-formats";

export const GLOBAL_VOICE_TRANSCRIPTIONS_PATH = "/api/coach/global/voice/transcriptions";

export function buildGlobalVoiceSpeechPath(conversationId: string, turnId: string): string {
  return `/api/coach/global/conversations/${encodeURIComponent(conversationId)}/turns/${encodeURIComponent(turnId)}/speech`;
}

export type TranscribeGlobalCoachAudioResult =
  | { ok: true; text: string }
  | { ok: false; error: GlobalVoiceError };

export type SynthesizeGlobalCoachSpeechResult =
  | { ok: true; audioBlob: Blob; contentType: string; byteLength: number }
  | { ok: false; error: GlobalVoiceError };

async function tryParseJson(response: Response): Promise<unknown> {
  try {
    const text = await response.text();
    if (!text) return null;
    return JSON.parse(text) as unknown;
  } catch {
    return null;
  }
}

export async function transcribeGlobalCoachAudio(input: {
  audioBlob: Blob;
  clientDurationMs?: number;
  signal?: AbortSignal;
  fetchImpl?: typeof fetch;
}): Promise<TranscribeGlobalCoachAudioResult> {
  const { audioBlob, clientDurationMs, signal, fetchImpl = fetch } = input;

  if (!audioBlob || audioBlob.size < GLOBAL_VOICE_MIN_AUDIO_BYTES) {
    return { ok: false, error: createClientVoiceError("EmptyAudio", "transcription") };
  }

  if (audioBlob.size > GLOBAL_VOICE_MAX_AUDIO_BYTES) {
    return { ok: false, error: createClientVoiceError("AudioPayloadTooLarge", "transcription") };
  }

  const effectiveMime = normalizeBaseAudioMimeType(audioBlob.type);
  if (!isBackendCompatibleAudioMime(effectiveMime)) {
    return { ok: false, error: createClientVoiceError("UnsupportedAudio", "transcription") };
  }

  const formData = new FormData();
  const typedBlob = audioBlob.type ? audioBlob : new Blob([audioBlob], { type: effectiveMime });
  formData.append("audio", typedBlob, resolveAudioFilename(effectiveMime));

  if (typeof clientDurationMs === "number" && Number.isFinite(clientDurationMs) && clientDurationMs > 0) {
    formData.append("clientDurationMs", String(Math.round(clientDurationMs)));
  }

  let response: Response;
  try {
    response = await fetchImpl(GLOBAL_VOICE_TRANSCRIPTIONS_PATH, {
      method: "POST",
      body: formData,
      cache: "no-store",
      signal,
    });
  } catch {
    if (signal?.aborted) {
      return { ok: false, error: createClientVoiceError("Canceled", "transcription") };
    }
    return { ok: false, error: createClientVoiceError("NetworkError", "transcription") };
  }

  if (!response.ok) {
    const payload = await tryParseJson(response);
    return {
      ok: false,
      error: normalizeVoiceHttpError({
        status: response.status,
        stage: "transcription",
        payload,
        retryAfterHeader: response.headers.get("Retry-After"),
      }),
    };
  }

  const payload = await tryParseJson(response);
  const text =
    payload && typeof payload === "object" && typeof (payload as { text?: unknown }).text === "string"
      ? (payload as { text: string }).text.trim()
      : "";

  if (!text) {
    return {
      ok: false,
      error: normalizeVoiceHttpError({
        status: 422,
        stage: "transcription",
        payload: { code: "EmptyTranscript" },
      }),
    };
  }

  return { ok: true, text };
}

export async function synthesizeGlobalCoachSpeech(input: {
  conversationId: string;
  turnId: string;
  signal?: AbortSignal;
  fetchImpl?: typeof fetch;
}): Promise<SynthesizeGlobalCoachSpeechResult> {
  const { conversationId, turnId, signal, fetchImpl = fetch } = input;

  if (!isValidUuid(conversationId) || !isValidUuid(turnId)) {
    return {
      ok: false,
      error: normalizeVoiceHttpError({
        status: 404,
        stage: "synthesis",
        payload: { code: "TurnNotFound" },
      }),
    };
  }

  let response: Response;
  try {
    response = await fetchImpl(buildGlobalVoiceSpeechPath(conversationId, turnId), {
      method: "POST",
      cache: "no-store",
      headers: {
        Accept: "audio/mpeg",
      },
      signal,
    });
  } catch {
    if (signal?.aborted) {
      return { ok: false, error: createClientVoiceError("Canceled", "synthesis") };
    }
    return { ok: false, error: createClientVoiceError("NetworkError", "synthesis") };
  }

  if (!response.ok) {
    const payload = await tryParseJson(response);
    return {
      ok: false,
      error: normalizeVoiceHttpError({
        status: response.status,
        stage: "synthesis",
        payload,
        retryAfterHeader: response.headers.get("Retry-After"),
      }),
    };
  }

  const rawContentType = (response.headers.get("Content-Type") ?? "").toLowerCase();
  const baseContentType = rawContentType.split(";")[0]?.trim() ?? "";
  if (baseContentType !== "audio/mpeg") {
    return {
      ok: false,
      error: normalizeVoiceHttpError({
        status: 503,
        stage: "synthesis",
        payload: { code: "TtsProviderUnavailable" },
      }),
    };
  }

  const declaredLength = Number(response.headers.get("Content-Length"));
  if (Number.isFinite(declaredLength) && declaredLength > GLOBAL_VOICE_MAX_TTS_AUDIO_BYTES) {
    return {
      ok: false,
      error: normalizeVoiceHttpError({
        status: 502,
        stage: "synthesis",
        payload: { code: "TtsAudioTooLarge" },
      }),
    };
  }

  let audioBlob: Blob;
  try {
    audioBlob = await response.blob();
  } catch {
    if (signal?.aborted) {
      return { ok: false, error: createClientVoiceError("Canceled", "synthesis") };
    }
    return {
      ok: false,
      error: normalizeVoiceHttpError({
        status: 503,
        stage: "synthesis",
        payload: { code: "TtsProviderUnavailable" },
      }),
    };
  }

  if (audioBlob.size === 0) {
    return {
      ok: false,
      error: normalizeVoiceHttpError({
        status: 503,
        stage: "synthesis",
        payload: { code: "TtsProviderUnavailable" },
      }),
    };
  }

  if (audioBlob.size > GLOBAL_VOICE_MAX_TTS_AUDIO_BYTES) {
    return {
      ok: false,
      error: normalizeVoiceHttpError({
        status: 502,
        stage: "synthesis",
        payload: { code: "TtsAudioTooLarge" },
      }),
    };
  }

  return {
    ok: true,
    audioBlob,
    contentType: "audio/mpeg",
    byteLength: audioBlob.size,
  };
}
