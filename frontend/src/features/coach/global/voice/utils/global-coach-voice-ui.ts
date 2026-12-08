import type {
  CoachExpression,
  CoachOperationalState,
} from "@/components/ui/coach-eyes";
import type { VoiceMicState } from "@/components/ui/voice-mic-button";
import type {
  GlobalVoiceState,
  GlobalVoiceTextOnlyReason,
  GlobalVoiceTranscriptReviewReason,
} from "../types/global-coach-voice.types";

export type GlobalVoiceVisualPresentation = {
  eyesExpression: CoachExpression;
  eyesOperationalState: CoachOperationalState;
  micState: VoiceMicState;
  heading: string;
  subtitle: string | null;
  liveAnnouncement: string;
};

/**
 * Pure visual state mapper connecting the 16-state Global Voice engine to
 * approved CoachEyes expressions and VoiceMicButton states.
 * Never maps a pending sports proposal to celebratory/positive expressions.
 */
export function getGlobalVoiceVisualPresentation(
  state: GlobalVoiceState,
  errorMessage?: string | null,
): GlobalVoiceVisualPresentation {
  switch (state) {
    case "idle":
      return {
        eyesExpression: "neutral",
        eyesOperationalState: "available",
        micState: "available",
        heading: "Hablemos.",
        subtitle: "Contame qué necesitás para tu entrenamiento.",
        liveAnnouncement: "Listo para escuchar.",
      };

    case "requesting_permission":
      return {
        eyesExpression: "attention",
        eyesOperationalState: "available",
        micState: "processing",
        heading: "Acceso al micrófono",
        subtitle: "Permití el acceso al micrófono para hablar con el Coach.",
        liveAnnouncement: "Solicitando permiso de micrófono.",
      };

    case "recording":
      return {
        eyesExpression: "attention",
        eyesOperationalState: "listening",
        micState: "listening",
        heading: "Te escucho",
        subtitle: null,
        liveAnnouncement: "Grabación iniciada.",
      };

    case "transcribing":
      return {
        eyesExpression: "concentration",
        eyesOperationalState: "processing",
        micState: "processing",
        heading: "Transcribiendo...",
        subtitle: "Procesando tu mensaje de voz.",
        liveAnnouncement: "Transcribiendo audio.",
      };

    case "transcript_review":
      return {
        eyesExpression: "neutral",
        eyesOperationalState: "available",
        micState: "available",
        heading: "Esto es lo que escuché",
        subtitle: "Revisá o editá el mensaje antes de enviarlo.",
        liveAnnouncement: "Transcripción lista para revisar.",
      };

    case "sending_turn":
      return {
        eyesExpression: "concentration",
        eyesOperationalState: "processing",
        micState: "processing",
        heading: "Un momento...",
        subtitle: "Preparando una respuesta",
        liveAnnouncement: "Preparando respuesta del Coach.",
      };

    case "recovering_turn":
      return {
        eyesExpression: "concern",
        eyesOperationalState: "available",
        micState: "error",
        heading: "Estamos recuperando tu respuesta",
        subtitle:
          errorMessage ??
          "No pudimos confirmar el envío. Podés reintentar la recuperación o seguir por texto.",
        liveAnnouncement: "Recuperando respuesta pendiente.",
      };

    case "synthesizing":
      return {
        eyesExpression: "neutral",
        eyesOperationalState: "responding",
        micState: "responding",
        heading: "Preparando la voz del Coach",
        subtitle: null,
        liveAnnouncement: "Preparando audio de la respuesta.",
      };

    case "speaking":
      return {
        eyesExpression: "neutral",
        eyesOperationalState: "responding",
        micState: "responding",
        heading: "Coach",
        subtitle: "Reproduciendo respuesta",
        liveAnnouncement: "El Coach está respondiendo por voz.",
      };

    case "audio_blocked":
      return {
        eyesExpression: "neutral",
        eyesOperationalState: "available",
        micState: "available",
        heading: "La respuesta está lista",
        subtitle: "Tocá para escuchar la respuesta del Coach.",
        liveAnnouncement: "Respuesta lista para escuchar.",
      };

    case "paused_for_proposal":
      return {
        eyesExpression: "neutral",
        eyesOperationalState: "available",
        micState: "waitingConfirmation",
        heading: "Propuesta lista para revisar",
        subtitle: "Revisala y decidí si querés confirmarla.",
        liveAnnouncement: "Propuesta deportiva lista para revisar.",
      };

    case "interrupted":
      return {
        eyesExpression: "neutral",
        eyesOperationalState: "available",
        micState: "available",
        heading: "Audio detenido",
        subtitle: "Podés hablar de nuevo o continuar por texto.",
        liveAnnouncement: "Reproducción detenida.",
      };

    case "response_ready":
      return {
        eyesExpression: "neutral",
        eyesOperationalState: "available",
        micState: "available",
        heading: "Listo para seguir",
        subtitle: null,
        liveAnnouncement: "Respuesta lista.",
      };

    case "permission_denied":
      return {
        eyesExpression: "concern",
        eyesOperationalState: "available",
        micState: "error",
        heading: "No tenemos acceso al micrófono",
        subtitle:
          errorMessage ??
          "Habilitá el permiso del micrófono en tu navegador o continuá escribiendo.",
        liveAnnouncement: "Permiso de micrófono denegado.",
      };

    case "unsupported":
      return {
        eyesExpression: "concern",
        eyesOperationalState: "available",
        micState: "disabled",
        heading: "La voz no está disponible en este navegador",
        subtitle:
          errorMessage ??
          "Podés consultar con el Coach por texto sin perder ninguna función.",
        liveAnnouncement: "Voz no disponible en este navegador.",
      };

    case "error_recoverable":
      return {
        eyesExpression: "concern",
        eyesOperationalState: "available",
        micState: "error",
        heading: "No pudimos completar el audio",
        subtitle:
          errorMessage ?? "Intentá de nuevo o continuá escribiendo tu consulta.",
        liveAnnouncement: "Error recuperable de voz.",
      };
  }
}

export function formatVoiceElapsedTime(elapsedMs: number): string {
  const safeSeconds = Math.max(0, Math.floor(elapsedMs / 1000));
  const mins = Math.floor(safeSeconds / 60);
  const secs = safeSeconds % 60;
  return `${mins}:${secs.toString().padStart(2, "0")}`;
}

export function getTranscriptReviewReasonNotice(
  reason: GlobalVoiceTranscriptReviewReason | null,
): string | null {
  switch (reason) {
    case "duration_limit_reached":
      return "Se alcanzó el límite de 30 segundos. Revisá el mensaje antes de enviarlo.";
    case "exceeds_message_limit":
      return "El mensaje supera los 500 caracteres. Acortalo antes de enviarlo.";
    case "user_requested":
      return "Podés editar el texto antes de enviarlo al Coach.";
    default:
      return null;
  }
}

export function getTextOnlyFallbackNotice(
  reason: GlobalVoiceTextOnlyReason | null,
): string | null {
  switch (reason) {
    case "speech_text_too_long":
      return "La respuesta completa está disponible para leer.";
    case "tts_timeout":
      return "La voz tardó demasiado, pero tenés la respuesta completa para leer.";
    case "tts_audio_too_large":
    case "tts_unavailable":
    case "playback_failed":
      return "No pudimos reproducir la voz, pero la respuesta completa está disponible para leer.";
    case "tts_disabled":
      return "La lectura por voz no está habilitada en este entorno.";
    case "empty_response":
      return null;
    default:
      return null;
  }
}

export const GLOBAL_VOICE_BRIEF_ANSWER_MAX_CHARS = 220;

export type GlobalVoiceResponseLayout = "brief" | "structured_or_extensive";

/**
 * Classifies a completed turn response into a centered brief composition or a
 * top-aligned scrollable structured/extensive composition.
 */
export function classifyGlobalVoiceResponseLayout(params: {
  hasStructuredAddon: boolean;
  answerText: string | null | undefined;
}): GlobalVoiceResponseLayout {
  if (params.hasStructuredAddon) {
    return "structured_or_extensive";
  }

  const trimmed = params.answerText?.trim() ?? "";
  if (trimmed.length === 0) {
    return "structured_or_extensive";
  }

  const hasMultiParagraphStructure = trimmed.includes("\n\n");
  if (hasMultiParagraphStructure || trimmed.length > GLOBAL_VOICE_BRIEF_ANSWER_MAX_CHARS) {
    return "structured_or_extensive";
  }

  return "brief";
}

/**
 * Avoids redundant filler headings ("Listo para seguir") when a real Coach turn
 * response is already the visual protagonist on screen.
 */
export function shouldShowVoiceStatusHeading(
  state: GlobalVoiceState,
  hasActiveTurnResponse: boolean,
): boolean {
  if (hasActiveTurnResponse && state === "response_ready") {
    return false;
  }
  return true;
}

export function getVoiceMicDockLabel(hasPendingClarification: boolean): string {
  return hasPendingClarification ? "Tocá para responder" : "Tocá para hablar";
}
