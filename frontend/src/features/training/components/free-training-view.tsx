"use client";

import { Check, ChevronDown, Pencil, Plus, Trash2 } from "lucide-react";
import { useCallback, useEffect, useMemo, useState } from "react";
import { Button } from "@/components/ui/button";
import { cn } from "@/lib/class-names";
import { reactivateTrainingExerciseAction } from "../actions/training.actions";
import { getCompletedTargetSetCount, getOrderedExercises } from "../training-position";
import { formatSetPositionLabel } from "../training-set-validation";
import type { TrainingSession, TrainingSessionExercise, TrainingSet } from "../types/training.types";
import { ExerciseHistoryTrigger } from "./exercise-history-sheet";
import { TrainingProgressRail } from "./training-progress-rail";
import { TrainingSetEditor } from "./training-set-editor";
import { TrainingTechniqueTrigger } from "./training-technique-sheet";

function getFirstPendingTargetNumber(exercise: TrainingSessionExercise): number | null {
  const completedNumbers = new Set(
    exercise.series.filter((set) => set.completada).map((set) => set.numeroSerie),
  );

  for (let number = 1; number <= exercise.seriesObjetivo; number += 1) {
    if (!completedNumbers.has(number)) return number;
  }

  return null;
}

export function FreeTrainingView({
  session,
  onDirtyChange,
  onFinish,
  onMissing,
  onSaved,
  onSessionUpdated,
  onUnauthenticated,
  onVisibleExerciseChange,
  visibleExerciseSessionId,
  workoutGuideIds,
}: {
  session: TrainingSession;
  onDirtyChange: (isDirty: boolean) => void;
  onFinish: () => void;
  onMissing: () => void;
  onSaved: (exerciseId: string, set: TrainingSet) => void;
  onSessionUpdated: (session: TrainingSession) => void;
  onUnauthenticated: () => void;
  onVisibleExerciseChange: (exerciseSessionId: string | null) => void;
  visibleExerciseSessionId: string | null;
  workoutGuideIds: Record<string, string>;
  muscleGroupByExerciseId?: Record<string, string>;
}) {
  const orderedExercises = useMemo(() => getOrderedExercises(session), [session]);
  const [extraCounts, setExtraCounts] = useState<Record<string, number>>({});
  const [editingSetByExercise, setEditingSetByExercise] = useState<Record<string, number | null>>(
    {},
  );
  const [setsOpenByExercise, setSetsOpenByExercise] = useState<Record<string, boolean>>({});
  const [dirtyEditors, setDirtyEditors] = useState<Set<string>>(() => new Set());
  const [reactivatingExerciseId, setReactivatingExerciseId] = useState<string | null>(null);
  const [reactivationError, setReactivationError] = useState<string | null>(null);

  useEffect(() => {
    onDirtyChange(dirtyEditors.size > 0);
  }, [dirtyEditors, onDirtyChange]);

  useEffect(() => () => onDirtyChange(false), [onDirtyChange]);

  const handleEditorDirty = useCallback((editorKey: string, isDirty: boolean) => {
    setDirtyEditors((current) => {
      if (isDirty === current.has(editorKey)) return current;
      const next = new Set(current);
      if (isDirty) next.add(editorKey);
      else next.delete(editorKey);
      return next;
    });
  }, []);

  async function reactivateExercise(exerciseId: string) {
    if (reactivatingExerciseId) return;
    setReactivatingExerciseId(exerciseId);
    setReactivationError(null);
    const result = await reactivateTrainingExerciseAction(session.id, exerciseId);
    setReactivatingExerciseId(null);
    if (result.status === "success") {
      onSessionUpdated(result.data);
      onVisibleExerciseChange(exerciseId);
      return;
    }
    if (result.status === "unauthenticated") return onUnauthenticated();
    if (result.status === "not-found" || result.status === "conflict") return onMissing();
    setReactivationError("No pudimos reactivar el ejercicio. Intentá nuevamente.");
  }

  return (
    <div className="mt-1 min-w-0 w-full max-w-full space-y-2">
      <TrainingProgressRail activeExerciseId={visibleExerciseSessionId} session={session} />

      <div className="min-w-0 max-w-full divide-y divide-border/50">
        {orderedExercises.map((exercise, index) => {
          const completedTargetCount = getCompletedTargetSetCount(exercise);
          const isComplete = completedTargetCount >= exercise.seriesObjetivo;
          const isExpanded = visibleExerciseSessionId === exercise.id;
          const firstPendingTargetNumber = getFirstPendingTargetNumber(exercise);
          const sortedCompletedSets = [...exercise.series]
            .filter((set) => set.completada)
            .sort((first, second) => first.numeroSerie - second.numeroSerie);
          const byNumber = new Map<number, TrainingSet>();
          for (const set of sortedCompletedSets) byNumber.set(set.numeroSerie, set);

          const highestSaved = Math.max(0, ...exercise.series.map((set) => set.numeroSerie));
          const extraCount = extraCounts[exercise.id] ?? 0;
          const totalPlannedWithExtras = Math.max(
            exercise.seriesObjetivo + extraCount,
            highestSaved,
          );
          const nextExtraNumber =
            firstPendingTargetNumber === null && totalPlannedWithExtras > highestSaved
              ? highestSaved + 1
              : null;

          const activeEditNumber = editingSetByExercise[exercise.id] ?? null;
          const activeSetNumber =
            activeEditNumber ?? firstPendingTargetNumber ?? nextExtraNumber;
          const activeSavedSet =
            activeSetNumber !== null ? byNumber.get(activeSetNumber) ?? null : null;
          const previousSet =
            activeSetNumber !== null
              ? sortedCompletedSets
                  .filter((set) => set.numeroSerie < activeSetNumber)
                  .at(-1) ?? null
              : null;
          const isUnsavedExtra =
            activeSetNumber !== null &&
            activeSetNumber > exercise.seriesObjetivo &&
            activeSavedSet === null;
          const isSetsOpen = Boolean(setsOpenByExercise[exercise.id]);
          const contentId = `free-exercise-${exercise.id}`;

          return (
            <section className="min-w-0 max-w-full py-3 first:pt-2" key={exercise.id}>
              <button
                aria-controls={contentId}
                aria-expanded={isExpanded}
                className="group flex min-h-12 w-full min-w-0 items-center justify-between gap-3 text-left focus-visible:outline-2 focus-visible:outline-focus"
                onClick={() => onVisibleExerciseChange(isExpanded ? null : exercise.id)}
                type="button"
              >
                <span className="min-w-0 flex-1">
                  <span className="block text-[0.75rem] font-medium uppercase tracking-[0.08em] text-text-muted tabular-nums">
                    {String(index + 1).padStart(2, "0")} /{" "}
                    {String(orderedExercises.length).padStart(2, "0")} EJERCICIOS
                  </span>
                  <span className="mt-0.5 block break-words font-brand text-[1.5625rem] font-bold leading-[1.15] tracking-[-0.02em] text-text-primary">
                    {exercise.nombre}
                  </span>
                  <span className="mt-1 flex flex-wrap items-baseline justify-between gap-2 tabular-nums">
                    <span className="text-[0.875rem] font-semibold text-thermal-accent">
                      {exercise.omitido
                        ? "Omitido"
                        : activeSavedSet
                          ? `Editando serie ${activeSetNumber}`
                          : activeSetNumber !== null
                            ? formatSetPositionLabel(activeSetNumber, exercise.seriesObjetivo)
                            : `${completedTargetCount} de ${exercise.seriesObjetivo} completas`}
                    </span>
                    <span className="text-[0.8125rem] text-text-secondary">
                      {exercise.repeticionesMinimasObjetivo}–{exercise.repeticionesMaximasObjetivo}{" "}
                      reps · RIR {exercise.rirObjetivoMinimo}–{exercise.rirObjetivoMaximo}
                    </span>
                  </span>
                </span>

                <span className="flex shrink-0 items-center gap-1.5">
                  {isComplete && !exercise.omitido ? (
                    <Check aria-hidden="true" className="text-success" size={16} strokeWidth={2.25} />
                  ) : null}
                  <ChevronDown
                    aria-hidden="true"
                    className={cn(
                      "text-text-secondary transition-transform duration-150 motion-reduce:transition-none",
                      isExpanded && "rotate-180",
                    )}
                    size={18}
                  />
                </span>
              </button>

              {isExpanded ? (
                <div className="min-w-0 pt-2" id={contentId}>
                  {exercise.omitido ? (
                    <div className="space-y-2.5 pt-2">
                      <p className="text-sm leading-5 text-text-secondary">
                        {completedTargetCount}/{exercise.seriesObjetivo} series registradas ·
                        Ejercicio omitido en esta sesión.
                      </p>
                      {reactivationError ? (
                        <p className="text-sm text-error" role="alert">
                          {reactivationError}
                        </p>
                      ) : null}
                      <Button
                        isLoading={reactivatingExerciseId === exercise.id}
                        onClick={() => void reactivateExercise(exercise.id)}
                        size="md"
                        variant="secondary"
                      >
                        Reactivar ejercicio
                      </Button>
                    </div>
                  ) : (
                    <>
                      <div className="border-t border-border/50">
                        {activeSetNumber !== null ? (
                          <div>
                            {isUnsavedExtra ? (
                              <div className="flex justify-end pt-2">
                                <button
                                  aria-label={`Quitar serie extra ${activeSetNumber}`}
                                  className="inline-flex min-h-9 items-center gap-1 rounded-control-sm px-2 text-xs font-semibold text-text-secondary hover:bg-error/10 hover:text-error"
                                  onClick={() =>
                                    setExtraCounts((current) => ({
                                      ...current,
                                      [exercise.id]: Math.max(0, (current[exercise.id] ?? 0) - 1),
                                    }))
                                  }
                                  type="button"
                                >
                                  <Trash2 aria-hidden="true" size={14} />
                                  Quitar serie extra
                                </button>
                              </div>
                            ) : null}

                            <TrainingSetEditor
                              exercise={exercise}
                              key={`${exercise.id}-${activeSetNumber}-${activeSavedSet?.id ?? "new"}`}
                              onDirtyChange={(dirty) =>
                                handleEditorDirty(`${exercise.id}:${activeSetNumber}`, dirty)
                              }
                              onMissing={onMissing}
                              onSaved={(savedSet) => {
                                onSaved(exercise.id, savedSet);
                                setEditingSetByExercise((current) => ({
                                  ...current,
                                  [exercise.id]: null,
                                }));
                              }}
                              onUnauthenticated={onUnauthenticated}
                              previousSet={previousSet}
                              savedSet={activeSavedSet}
                              secondaryAction={
                                activeSavedSet
                                  ? {
                                      label: "Cancelar edición",
                                      onClick: () =>
                                        setEditingSetByExercise((current) => ({
                                          ...current,
                                          [exercise.id]: null,
                                        })),
                                      variant: "secondary",
                                    }
                                  : undefined
                              }
                              sessionId={session.id}
                              setNumber={activeSetNumber}
                            />
                          </div>
                        ) : (
                          <div className="flex flex-wrap items-center justify-between gap-3 py-4">
                            <p className="text-sm font-medium text-success">
                              Series objetivo completadas
                            </p>
                            <Button
                              onClick={() =>
                                setExtraCounts((current) => ({
                                  ...current,
                                  [exercise.id]: (current[exercise.id] ?? 0) + 1,
                                }))
                              }
                              size="sm"
                              variant="secondary"
                            >
                              <Plus aria-hidden="true" size={15} />
                              Agregar serie
                            </Button>
                          </div>
                        )}
                      </div>

                      {/* Quiet secondary actions row */}
                      <div className="mt-2.5 flex flex-wrap items-center justify-center gap-x-4 gap-y-1">
                        <ExerciseHistoryTrigger
                          exercise={exercise}
                          onUnauthenticated={onUnauthenticated}
                          sessionId={session.id}
                          variant="ghost"
                        />
                        <TrainingTechniqueTrigger
                          exerciseName={exercise.nombre}
                          variant="ghost"
                          workoutGuideId={workoutGuideIds[exercise.ejercicioId]}
                        />
                        {sortedCompletedSets.length > 0 ? (
                          <button
                            aria-expanded={isSetsOpen}
                            className="inline-flex min-h-10 items-center gap-1 rounded-control-sm px-2 text-[0.8125rem] font-medium text-text-secondary transition-colors hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
                            onClick={() =>
                              setSetsOpenByExercise((current) => ({
                                ...current,
                                [exercise.id]: !isSetsOpen,
                              }))
                            }
                            type="button"
                          >
                            <span>Series ({sortedCompletedSets.length})</span>
                            <ChevronDown
                              aria-hidden="true"
                              className={isSetsOpen ? "rotate-180 transition-transform" : "transition-transform"}
                              size={14}
                            />
                          </button>
                        ) : null}
                      </div>

                      {isSetsOpen && sortedCompletedSets.length > 0 ? (
                        <ul className="mt-2 divide-y divide-border/40 rounded-control-sm bg-surface px-3.5 py-1">
                          {sortedCompletedSets.map((set) => {
                            const isBeingEdited = activeEditNumber === set.numeroSerie;
                            return (
                              <li
                                className="flex min-h-11 items-center justify-between gap-2 text-[0.8125rem] tabular-nums"
                                key={set.numeroSerie}
                              >
                                <span className="text-text-primary">
                                  Serie {set.numeroSerie} · {set.peso} kg × {set.repeticiones} ·
                                  RIR {set.rir ?? "—"}
                                </span>
                                <button
                                  aria-label={`Editar serie ${set.numeroSerie} de ${exercise.nombre}`}
                                  className={cn(
                                    "inline-flex min-h-9 items-center gap-1 rounded-control-sm px-2 font-semibold transition-colors",
                                    isBeingEdited
                                      ? "text-thermal-accent"
                                      : "text-text-secondary hover:text-text-primary",
                                  )}
                                  onClick={() =>
                                    setEditingSetByExercise((current) => ({
                                      ...current,
                                      [exercise.id]: isBeingEdited ? null : set.numeroSerie,
                                    }))
                                  }
                                  type="button"
                                >
                                  <Pencil aria-hidden="true" size={13} />
                                  {isBeingEdited ? "Editando" : "Editar"}
                                </button>
                              </li>
                            );
                          })}
                        </ul>
                      ) : null}
                    </>
                  )}
                </div>
              ) : null}
            </section>
          );
        })}
      </div>

      <div className="pt-2">
        <Button fullWidth onClick={onFinish} size="lg" variant="secondary">
          Finalizar entrenamiento
        </Button>
      </div>
    </div>
  );
}
