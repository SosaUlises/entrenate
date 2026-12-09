import type { GetExerciseProgressActionResult } from "@/features/progress/actions/get-exercise-progress.action";
import type { ExerciseProgressEntry } from "@/features/progress/types/progress.types";
import type { TrainingSet, TrainingSetInput } from "./types/training.types";

export type TrainingSetDraft = {
  weight: string;
  reps: string;
  rir: string;
};

export type TrainingSetValidationResult =
  | { ok: true; input: TrainingSetInput }
  | { ok: false; field: "weight" | "reps" | "rir"; message: string };

/**
 * Builds editable initial form values for a set.
 * - Editing a saved set preserves its recorded weight, reps, and optional RIR ("" when null).
 * - Starting a new set pre-fills editable weight and reps from the previous set when available,
 *   while NEVER preselecting RIR (always starts empty -> null unless explicitly chosen).
 */
export function buildInitialSetDraft(
  savedSet?: TrainingSet | null,
  previousSet?: TrainingSet | null,
): TrainingSetDraft {
  if (savedSet) {
    return {
      weight: String(savedSet.peso),
      reps: String(savedSet.repeticiones),
      rir: savedSet.rir === null ? "" : String(savedSet.rir),
    };
  }

  if (previousSet) {
    return {
      weight: String(previousSet.peso),
      reps: String(previousSet.repeticiones),
      rir: "",
    };
  }

  return { weight: "", reps: "", rir: "" };
}

export function isSetDraftDirty(
  draft: TrainingSetDraft,
  initial: TrainingSetDraft,
): boolean {
  return (
    draft.weight !== initial.weight ||
    draft.reps !== initial.reps ||
    draft.rir !== initial.rir
  );
}

/**
 * Steps weight by delta (e.g. ±2.5 kg), clamping within [0, 1000] and avoiding float noise.
 */
export function stepWeightValue(current: string, delta: number): string {
  const parsed = Number(current.trim().replace(",", "."));
  const base = current.trim() === "" || !Number.isFinite(parsed) ? 0 : parsed;
  const next = Math.min(1000, Math.max(0, Math.round((base + delta) * 100) / 100));
  return String(next);
}

/**
 * Steps repetitions by delta (e.g. ±1), clamping within [1, 200].
 */
export function stepRepsValue(current: string, delta: number): string {
  const parsed = Number(current.trim());
  const base = current.trim() === "" || !Number.isFinite(parsed) ? 0 : Math.trunc(parsed);
  const next = Math.min(200, Math.max(1, base + delta));
  return String(next);
}

/**
 * Validates manual set input matching backend rules:
 * - weight: 0..1000 kg, max 2 decimals (comma or dot accepted)
 * - reps: integer 1..200
 * - rir: null (empty) or integer 0..5
 */
export function validateTrainingSetDraft(
  draft: TrainingSetDraft,
): TrainingSetValidationResult {
  const normalizedWeight = draft.weight.trim().replace(",", ".");
  const peso = Number(normalizedWeight);
  if (
    normalizedWeight === "" ||
    !Number.isFinite(peso) ||
    peso < 0 ||
    peso > 1000 ||
    Math.abs(Math.round(peso * 100) - peso * 100) > 1e-8
  ) {
    return {
      ok: false,
      field: "weight",
      message: "Ingresá un peso entre 0 y 1000 kg, con hasta dos decimales.",
    };
  }

  const normalizedReps = draft.reps.trim();
  const repeticiones = Number(normalizedReps);
  if (
    normalizedReps === "" ||
    !Number.isInteger(repeticiones) ||
    repeticiones < 1 ||
    repeticiones > 200
  ) {
    return {
      ok: false,
      field: "reps",
      message: "Ingresá entre 1 y 200 repeticiones.",
    };
  }

  const normalizedRir = draft.rir.trim();
  const rirValue = normalizedRir === "" ? null : Number(normalizedRir);
  if (
    rirValue !== null &&
    (!Number.isInteger(rirValue) || rirValue < 0 || rirValue > 5)
  ) {
    return {
      ok: false,
      field: "rir",
      message: "El RIR debe estar entre 0 y 5, o quedar vacío.",
    };
  }

  return {
    ok: true,
    input: { peso, repeticiones, rir: rirValue },
  };
}

export type ExerciseHistorySheetState =
  | { status: "idle" }
  | { status: "loading" }
  | { status: "ready"; entries: ExerciseProgressEntry[] }
  | { status: "empty" }
  | { status: "unavailable" }
  | { status: "unauthenticated" };

/**
 * Normalizes the existing getExerciseProgressAction response for on-demand training history,
 * excluding the active session and cleanly distinguishing absence of prior records ("empty")
 * from unavailable data ("unavailable").
 */
export function classifyExerciseHistoryResult(
  result: GetExerciseProgressActionResult,
  currentSessionId: string,
): ExerciseHistorySheetState {
  if (result.status === "unauthenticated") {
    return { status: "unauthenticated" };
  }
  if (result.status === "error") {
    return { status: "unavailable" };
  }
  if (result.status === "not-found") {
    return { status: "empty" };
  }

  const previousEntries = result.progress.entrenamientos
    .filter((entry) => entry.sessionId !== currentSessionId && entry.series.length > 0)
    .slice(0, 5);

  if (previousEntries.length === 0) {
    return { status: "empty" };
  }

  return { status: "ready", entries: previousEntries };
}

/**
 * Formats the set indicator cleanly, distinguishing extra sets ("Serie extra 4")
 * from planned sets ("Serie 2 de 3").
 */
export function formatSetPositionLabel(setNumber: number, targetSets: number): string {
  if (setNumber > targetSets) {
    return `Serie extra ${setNumber}`;
  }
  return `Serie ${setNumber} de ${targetSets}`;
}
