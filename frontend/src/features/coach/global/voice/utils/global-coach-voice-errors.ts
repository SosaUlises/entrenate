import type {
  GlobalVoiceError,
  GlobalVoiceErrorCode,
  GlobalVoiceErrorStage,
} from "../types/global-coach-voice.types";

type ProblemDetailsShape = {
  code?: unknown;
  status?: unknown;
  title?: unknown;
  detail?: unknown;
};

const KNOWN_BACKEND_CODES: ReadonlySet<GlobalVoiceErrorCode> = new Set([
  "GlobalCoachVoiceDisabled",
  "EmptyAudio",
  "AudioPayloadTooLarge",
  "UnsupportedAudio",
  "AudioDurationExceeded",
  "EmptyTranscript",
  "SttTimeout",
  "SttProviderUnavailable",
  "Canceled",
  "CoachRateLimited",
  "TurnNotFound",
  "TurnNotSpeakable",
  "EmptyCoachResponse",
  "SpeechTextTooLong",
  "TtsAudioTooLarge",
  "TtsTimeout",
  "TtsProviderUnavailable",
]);

function parseRetryAfter(headerValue: string | null): number | undefined {
  if (!headerValue) return undefined;
  const numeric = Number(headerValue.trim());
  if (Number.isFinite(numeric) && numeric > 0) return Math.ceil(numeric);
  const dateMs = Date.parse(headerValue);
  if (Number.isFinite(dateMs)) {
    const diffSec = Math.ceil((dateMs - Date.now()) / 1000);
    return diffSec > 0 ? diffSec : undefined;
  }
  return undefined;
}

function extractBackendCode(payload: unknown): GlobalVoiceErrorCode | null {
  if (!payload || typeof payload !== "object") return null;
  const raw = (payload as ProblemDetailsShape).code;
  if (typeof raw === "string" && KNOWN_BACKEND_CODES.has(raw as GlobalVoiceErrorCode)) {
    return raw as GlobalVoiceErrorCode;
  }
  return null;
}

export function createClientVoiceError(
  code: GlobalVoiceErrorCode,
  stage: GlobalVoiceErrorStage,
): GlobalVoiceError {
  switch (code) {
    case "GlobalCoachVoiceDisabled":
      return {
        code,
        stage: "feature",
        message: "La función de voz no está habilitada en este entorno. Podés seguir por texto.",
        retryable: false,
      };
    case "MicPermissionDenied":
      return {
        code,
        stage: "permission",
        message:
          "No tenemos permiso para usar el micrófono. Podés habilitarlo en tu navegador o escribir tu consulta.",
        retryable: true,
      };
    case "MicUnavailable":
      return {
        code,
        stage: "permission",
        message: "No encontramos un micrófono disponible en este dispositivo. Podés escribir tu consulta.",
        retryable: true,
      };
    case "BrowserUnsupported":
      return {
        code,
        stage: "capture",
        message: "Tu navegador no admite grabación de voz en este entorno. Podés seguir por texto.",
        retryable: false,
      };
    case "EmptyAudio":
      return {
        code,
        stage: "capture",
        message: "No escuchamos nada en la grabación. Probá hablar de nuevo.",
        retryable: true,
      };
    case "AudioPayloadTooLarge":
      return {
        code,
        stage: "capture",
        message: "La grabación supera el tamaño máximo permitido. Probá con un mensaje más breve.",
        retryable: true,
      };
    case "UnsupportedAudio":
      return {
        code,
        stage,
        message: "El formato de audio no es compatible en este dispositivo. Podés escribir tu consulta.",
        retryable: false,
      };
    case "PlaybackBlocked":
      return {
        code,
        stage: "playback",
        message: "Tocá «Escuchar respuesta» para reproducir el audio.",
        retryable: true,
      };
    case "PlaybackFailed":
      return {
        code,
        stage: "playback",
        message: "No pude reproducir el audio, pero podés leer la respuesta completa acá.",
        retryable: true,
      };
    case "CaptureFailed":
      return {
        code,
        stage: "capture",
        message: "Ocurrió un problema al grabar el audio. Intentá de nuevo o escribí tu consulta.",
        retryable: true,
      };
    case "Canceled":
      return {
        code,
        stage,
        message: "Operación cancelada.",
        retryable: true,
      };
    case "NetworkError":
      return {
        code,
        stage,
        message: "No pudimos conectarnos con el servidor. Revisá tu conexión e intentá de nuevo.",
        retryable: true,
      };
    default:
      return {
        code,
        stage,
        message: "No pudimos completar la operación de voz. Podés intentar de nuevo o escribir.",
        retryable: true,
      };
  }
}

export function normalizeVoiceHttpError(input: {
  status: number;
  stage: "transcription" | "synthesis";
  payload?: unknown;
  retryAfterHeader?: string | null;
}): GlobalVoiceError {
  const { status, stage, payload, retryAfterHeader = null } = input;
  const retryAfterSeconds = parseRetryAfter(retryAfterHeader);
  const explicitCode = extractBackendCode(payload);

  if (status === 401) {
    return {
      code: "Unauthenticated",
      stage,
      message: "Tu sesión expiró. Iniciá sesión nuevamente.",
      retryable: false,
      httpStatus: 401,
    };
  }

  if (explicitCode === "GlobalCoachVoiceDisabled") {
    return {
      code: "GlobalCoachVoiceDisabled",
      stage: "feature",
      message: "La función de voz no está habilitada en este entorno. Podés seguir por texto.",
      retryable: false,
      httpStatus: status,
    };
  }

  if (status === 429 || explicitCode === "CoachRateLimited") {
    return {
      code: "CoachRateLimited",
      stage,
      message: "Hiciste muchas consultas de voz seguidas. Esperá unos instantes antes de volver a intentar.",
      retryable: true,
      httpStatus: 429,
      retryAfterSeconds,
    };
  }

  if (status === 499 || explicitCode === "Canceled") {
    return {
      code: "Canceled",
      stage,
      message: "Operación cancelada.",
      retryable: true,
      httpStatus: 499,
    };
  }

  if (stage === "transcription") {
    if (explicitCode === "EmptyAudio") {
      return { ...createClientVoiceError("EmptyAudio", "transcription"), httpStatus: status };
    }
    if (status === 413 || explicitCode === "AudioPayloadTooLarge") {
      return { ...createClientVoiceError("AudioPayloadTooLarge", "transcription"), httpStatus: 413 };
    }
    if (explicitCode === "UnsupportedAudio") {
      return { ...createClientVoiceError("UnsupportedAudio", "transcription"), httpStatus: status };
    }
    if (explicitCode === "AudioDurationExceeded") {
      return {
        code: "AudioDurationExceeded",
        stage: "transcription",
        message: "La grabación superó el límite de duración. Probá con un mensaje más corto.",
        retryable: true,
        httpStatus: status,
      };
    }
    if (status === 422 || explicitCode === "EmptyTranscript") {
      return {
        code: "EmptyTranscript",
        stage: "transcription",
        message: "No pude entender lo que dijiste. Intentá de nuevo o escribilo.",
        retryable: true,
        httpStatus: status,
      };
    }
    if (status === 504 || explicitCode === "SttTimeout") {
      return {
        code: "SttTimeout",
        stage: "transcription",
        message: "La transcripción tardó demasiado. Reintentá o escribí tu consulta.",
        retryable: true,
        httpStatus: 504,
      };
    }
    return {
      code: "SttProviderUnavailable",
      stage: "transcription",
      message: "No pudimos transcribir tu audio en este momento. Reintentá o escribí tu consulta.",
      retryable: true,
      httpStatus: status,
    };
  }

  // Synthesis (TTS)
  if (explicitCode === "SpeechTextTooLong") {
    return {
      code: "SpeechTextTooLong",
      stage: "synthesis",
      message: "Esta respuesta es muy larga para leerla en voz alta. Podés leerla completa acá.",
      retryable: false,
      httpStatus: 422,
    };
  }
  if (explicitCode === "EmptyCoachResponse") {
    return {
      code: "EmptyCoachResponse",
      stage: "synthesis",
      message: "La respuesta no contiene texto para leer en voz alta.",
      retryable: false,
      httpStatus: 422,
    };
  }
  if (status === 404 || explicitCode === "TurnNotFound") {
    return {
      code: "TurnNotFound",
      stage: "synthesis",
      message: "No encontramos el turno para reproducir en voz alta.",
      retryable: false,
      httpStatus: 404,
    };
  }
  if (status === 409 || explicitCode === "TurnNotSpeakable") {
    return {
      code: "TurnNotSpeakable",
      stage: "synthesis",
      message: "La respuesta todavía no está lista para reproducirse en voz alta.",
      retryable: true,
      httpStatus: 409,
    };
  }
  if (status === 502 || explicitCode === "TtsAudioTooLarge") {
    return {
      code: "TtsAudioTooLarge",
      stage: "synthesis",
      message: "No pude reproducir el audio de esta respuesta, pero podés leerla completa acá.",
      retryable: false,
      httpStatus: 502,
    };
  }
  if (status === 504 || explicitCode === "TtsTimeout") {
    return {
      code: "TtsTimeout",
      stage: "synthesis",
      message: "La síntesis de voz tardó demasiado, pero podés leer la respuesta completa acá.",
      retryable: true,
      httpStatus: 504,
    };
  }

  return {
    code: "TtsProviderUnavailable",
    stage: "synthesis",
    message: "No pude reproducir la respuesta por voz, pero podés leerla acá.",
    retryable: true,
    httpStatus: status,
  };
}
