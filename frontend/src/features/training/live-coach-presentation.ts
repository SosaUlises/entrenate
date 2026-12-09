import type { CoachExpression, CoachOperationalState } from "@/components/ui/coach-eyes";
import type { VoiceMicState } from "@/components/ui/voice-mic-button";
import type { LiveCoachPendingAction } from "@/features/coach/types/live-coach.types";

export type LiveCoachUiState =
  | "idle"
  | "requestingPermission"
  | "listening"
  | "transcribing"
  | "answering"
  | "speaking"
  | "success"
  | "error";

export type LiveCoachVisualMapping = {
  eyesExpression: CoachExpression;
  eyesOperationalState: CoachOperationalState;
  micState: VoiceMicState;
  caption: string;
  dockStatusLabel: string;
};

export function mapLiveCoachVisualState(
  state: LiveCoachUiState,
  hasPendingAction: boolean,
): LiveCoachVisualMapping {
  if (hasPendingAction && (state === "idle" || state === "success")) {
    return {
      eyesExpression: "neutral",
      eyesOperationalState: "available",
      micState: "waitingConfirmation",
      caption: "Revisá y confirmá",
      dockStatusLabel: "Esperando confirmación",
    };
  }

  switch (state) {
    case "idle":
      return {
        eyesExpression: "neutral",
        eyesOperationalState: "available",
        micState: "available",
        caption: "Hablar con el Coach",
        dockStatusLabel: "Disponible",
      };
    case "requestingPermission":
    case "listening":
      return {
        eyesExpression: "attention",
        eyesOperationalState: "listening",
        micState: "listening",
        caption: "Tocá para enviar",
        dockStatusLabel: "Escuchando",
      };
    case "transcribing":
    case "answering":
      return {
        eyesExpression: "concentration",
        eyesOperationalState: "processing",
        micState: "processing",
        caption: "Procesando",
        dockStatusLabel: "Procesando",
      };
    case "speaking":
      return {
        eyesExpression: "neutral",
        eyesOperationalState: "responding",
        micState: "responding",
        caption: "Tocá para detener",
        dockStatusLabel: "Respondiendo",
      };
    case "success":
      return {
        eyesExpression: "neutral",
        eyesOperationalState: "available",
        micState: "available",
        caption: "Tocá para continuar",
        dockStatusLabel: "Listo",
      };
    case "error":
      return {
        eyesExpression: "concern",
        eyesOperationalState: "available",
        micState: "error",
        caption: "Tocá para reintentar",
        dockStatusLabel: "Error",
      };
  }
}

export function formatCaptureClock(seconds: number): string {
  const safe = Math.max(0, Math.floor(seconds));
  const mins = Math.floor(safe / 60);
  const secs = safe % 60;
  return `${String(mins).padStart(2, "0")}:${String(secs).padStart(2, "0")}`;
}

export type ParsedSetConfirmation = {
  title: string;
  subtitle: string;
  weight: string | null;
  reps: string | null;
  rir: string | null;
};

/**
 * Extracts structured set metrics from a RegisterCurrentSet summary string when available,
 * without inventing values if any field is absent.
 */
export function parsePendingSetSummary(
  action: LiveCoachPendingAction,
): ParsedSetConfirmation | null {
  if (action.type !== "RegisterCurrentSet") return null;

  const parts = action.summary
    .split(" · ")
    .map((part) => part.trim())
    .filter(Boolean);

  const weightMatch = /(\d+(?:[.,]\d+)?)\s*kg/i.exec(action.summary);
  const repsMatch = /(\d+)\s*reps?/i.exec(action.summary) ?? /×\s*(\d+)/i.exec(action.summary);
  const rirMatch = /RIR\s*(\d+)/i.exec(action.summary);
  const hasExplicitNoRir = /sin\s+rir/i.test(action.summary);

  if (!weightMatch && !repsMatch) {
    return null;
  }

  const contextParts = parts.filter(
    (part) =>
      !/^\d+(?:[.,]\d+)?\s*kg/i.test(part) &&
      !/^\d+\s*reps?$/i.test(part) &&
      !/^RIR\s*\d+$/i.test(part) &&
      !/^sin\s+rir$/i.test(part),
  );

  return {
    title: "¿Registro esta serie?",
    subtitle: contextParts.join(" · ") || parts[0] || "Serie actual",
    weight: weightMatch ? weightMatch[1] : null,
    reps: repsMatch ? repsMatch[1] : null,
    rir: rirMatch ? rirMatch[1] : hasExplicitNoRir ? "—" : null,
  };
}
