import type { TrainingSession } from "./types/training.types";

export type TrainingCompletionKind = "complete" | "partial" | "empty";

export type TrainingCompletionSummary = {
  kind: TrainingCompletionKind;
  totalExercises: number;
  completedExercises: number;
  omittedExercises: number;
  plannedSets: number;
  registeredSets: number;
  pendingSets: number;
  readyTitle: string;
  readySubtitle: string;
  coachMessage: string;
  sheetTitle: string;
  sheetDescription: string;
  confirmLabel: string;
};

/**
 * Pure, grounded summary of an active training session's real completion state.
 * Never invents metrics or claims full completion when sets are missing or exercises were omitted.
 */
export function buildTrainingCompletionSummary(
  session: TrainingSession,
): TrainingCompletionSummary {
  const totalExercises = session.ejercicios.length;
  let completedExercises = 0;
  let omittedExercises = 0;
  let plannedSets = 0;
  let registeredSets = 0;
  let pendingSets = 0;

  for (const exercise of session.ejercicios) {
    plannedSets += exercise.seriesObjetivo;
    const completedSetNumbers = new Set(
      exercise.series.filter((set) => set.completada).map((set) => set.numeroSerie),
    );
    registeredSets += completedSetNumbers.size;

    if (exercise.omitido) {
      omittedExercises += 1;
      continue;
    }

    let missingForExercise = 0;
    for (let setNum = 1; setNum <= exercise.seriesObjetivo; setNum += 1) {
      if (!completedSetNumbers.has(setNum)) {
        missingForExercise += 1;
      }
    }
    pendingSets += missingForExercise;
    if (missingForExercise === 0) {
      completedExercises += 1;
    }
  }

  const kind: TrainingCompletionKind =
    registeredSets === 0
      ? "empty"
      : pendingSets === 0 && omittedExercises === 0
        ? "complete"
        : "partial";

  if (kind === "complete") {
    return {
      kind,
      totalExercises,
      completedExercises,
      omittedExercises,
      plannedSets,
      registeredSets,
      pendingSets,
      readyTitle: "Entrenamiento completado",
      readySubtitle: "Registraste todas las series previstas para hoy.",
      coachMessage: "Completaste lo planificado. Cuando finalices, revisamos cómo te fue.",
      sheetTitle: "¿Finalizar entrenamiento?",
      sheetDescription:
        "Registraste todas las series previstas. La sesión quedará guardada en tu historial.",
      confirmLabel: "Finalizar entrenamiento",
    };
  }

  if (kind === "empty") {
    return {
      kind,
      totalExercises,
      completedExercises,
      omittedExercises,
      plannedSets,
      registeredSets,
      pendingSets,
      readyTitle: "Sin series registradas",
      readySubtitle: "No registraste series en esta sesión.",
      coachMessage:
        "Todavía no hay series registradas. Podés revisar antes de cerrar o cancelar la sesión.",
      sheetTitle: "¿Finalizar sin series registradas?",
      sheetDescription:
        "Todavía no registraste ninguna serie. Si finalizás ahora, se guardará sin registros.",
      confirmLabel: "Finalizar sin series",
    };
  }

  const pendingCopy =
    pendingSets > 0
      ? `Todavía ${pendingSets === 1 ? "queda 1 serie pendiente" : `quedan ${pendingSets} series pendientes`}. `
      : "";
  const omittedCopy =
    omittedExercises > 0
      ? `${omittedExercises} ${omittedExercises === 1 ? "ejercicio omitido" : "ejercicios omitidos"}. `
      : "";

  return {
    kind,
    totalExercises,
    completedExercises,
    omittedExercises,
    plannedSets,
    registeredSets,
    pendingSets,
    readyTitle: "Entrenamiento listo",
    readySubtitle:
      omittedExercises > 0
        ? `Completaste los ejercicios activos (${omittedExercises} ${omittedExercises === 1 ? "omitido" : "omitidos"}).`
        : `Registraste ${registeredSets} de ${plannedSets} series previstas.`,
    coachMessage: "Cerraste los ejercicios activos. Cuando finalices, revisamos el resumen real.",
    sheetTitle: "¿Finalizar entrenamiento parcial?",
    sheetDescription: `${pendingCopy}${omittedCopy}${registeredSets === 1 ? "La serie registrada quedará guardada" : `Las ${registeredSets} series registradas quedarán guardadas`} en tu historial.`,
    confirmLabel: "Finalizar igual",
  };
}
