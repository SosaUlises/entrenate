"use client";

import { ChevronDown } from "lucide-react";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { useActiveTrainingSession } from "../context/active-training-session-context";
import { formatSetPositionLabel } from "../training-set-validation";
import { getFirstMissingTarget } from "../training-position";
import type { TrainingSession, TrainingSet } from "../types/training.types";
import { ExerciseHistoryTrigger } from "./exercise-history-sheet";
import { RestTimerView } from "./rest-timer-view";
import { TrainingCompletionView } from "./training-completion-view";
import { TrainingProgressRail } from "./training-progress-rail";
import { TrainingSetEditor } from "./training-set-editor";
import { TrainingTechniqueTrigger } from "./training-technique-sheet";

export function GuidedTrainingView({
  session,
  onDirtyChange,
  onFinish,
  onMissing,
  onRestDismissed,
  onReviewSets,
  onSaved,
  onUnauthenticated,
  onVisibleExerciseChange,
  visibleExerciseSessionId,
  workoutGuideIds,
}: {
  session: TrainingSession;
  onDirtyChange: (isDirty: boolean) => void;
  onFinish: () => void;
  onMissing: () => void;
  onRestDismissed?: () => void;
  onReviewSets: () => void;
  onSaved: (exerciseId: string, set: TrainingSet) => TrainingSession;
  onUnauthenticated: () => void;
  onVisibleExerciseChange: (exerciseSessionId: string | null) => void;
  visibleExerciseSessionId: string | null;
  workoutGuideIds: Record<string, string>;
  muscleGroupByExerciseId?: Record<string, string>;
}) {
  const {
    restTimer,
    remainingSeconds,
    startRest,
    pauseRest,
    resumeRest,
    adjustRest,
    resetRest,
    dismissRest,
  } = useActiveTrainingSession();
  const [showNotes, setShowNotes] = useState(false);

  const target = getFirstMissingTarget(session);
  const restMatchesAuthoritativeTarget = Boolean(
    restTimer &&
      restTimer.sessionId === session.id &&
      target &&
      restTimer.targetExerciseSessionId === target.exercise.id &&
      restTimer.targetSetNumber === target.setNumber,
  );
  const previewExercise =
    visibleExerciseSessionId && visibleExerciseSessionId !== target?.exercise.id
      ? session.ejercicios.find((exercise) => exercise.id === visibleExerciseSessionId) ?? null
      : null;

  if (restTimer && target && restMatchesAuthoritativeTarget) {
    return (
      <RestTimerView
        nextTarget={target}
        onAdjust={adjustRest}
        onContinue={() => {
          onRestDismissed?.();
          dismissRest();
        }}
        onPause={pauseRest}
        onReset={resetRest}
        onResume={resumeRest}
        remainingSeconds={remainingSeconds}
        restTimer={restTimer}
        session={session}
      />
    );
  }

  if (!target) {
    return (
      <TrainingCompletionView
        onFinish={onFinish}
        onReviewSets={onReviewSets}
        session={session}
      />
    );
  }

  if (previewExercise) {
    const position =
      [...session.ejercicios]
        .sort((first, second) => first.orden - second.orden)
        .findIndex((exercise) => exercise.id === previewExercise.id) + 1;
    return (
      <div className="mt-1 flex min-w-0 w-full flex-col gap-4">
        <TrainingProgressRail activeExerciseId={previewExercise.id} session={session} />
        <div className="space-y-1.5 pt-2">
          <p className="text-[0.75rem] font-medium uppercase tracking-[0.08em] text-thermal-accent tabular-nums">
            Vista previa · {String(position).padStart(2, "0")} /{" "}
            {String(session.ejercicios.length).padStart(2, "0")} ejercicios
          </p>
          <h2 className="break-words font-brand text-2xl font-bold leading-tight text-text-primary">
            {previewExercise.nombre}
          </h2>
          <p className="text-sm leading-6 text-text-secondary tabular-nums">
            {previewExercise.seriesObjetivo} series · {previewExercise.repeticionesMinimasObjetivo}–
            {previewExercise.repeticionesMaximasObjetivo} reps · RIR{" "}
            {previewExercise.rirObjetivoMinimo}–{previewExercise.rirObjetivoMaximo} ·{" "}
            {previewExercise.descansoObjetivoSegundos} s
          </p>
        </div>
        <p className="text-sm leading-6 text-text-secondary">
          La próxima serie sigue siendo{" "}
          <span className="font-semibold text-text-primary">{target.exercise.nombre}</span>, serie{" "}
          {target.setNumber}.
        </p>
        <Button
          fullWidth
          onClick={() => onVisibleExerciseChange(target.exercise.id)}
          size="md"
          variant="secondary"
        >
          Volver al ejercicio actual
        </Button>
      </div>
    );
  }

  const { exercise, exercisePosition, setNumber } = target;
  const previousSet = exercise.series
    .filter((set) => set.completada && set.numeroSerie < setNumber)
    .sort((first, second) => second.numeroSerie - first.numeroSerie)[0];

  function handleSaved(set: TrainingSet) {
    const updatedSession = onSaved(exercise.id, set);
    const next = getFirstMissingTarget(updatedSession);
    if (next) {
      onVisibleExerciseChange(next.exercise.id);
      startRest({
        session: updatedSession,
        sourceExerciseSessionId: exercise.id,
        targetExerciseSessionId: next.exercise.id,
        targetSetNumber: next.setNumber,
        totalSeconds: exercise.descansoObjetivoSegundos,
        lastRegisteredSet: {
          exerciseName: exercise.nombre,
          setNumber: set.numeroSerie,
          peso: set.peso,
          repeticiones: set.repeticiones,
          rir: set.rir,
        },
      });
    } else {
      dismissRest();
      onVisibleExerciseChange(null);
    }
  }

  return (
    <div className="mt-1 flex min-w-0 w-full flex-col">
      <TrainingProgressRail activeExerciseId={exercise.id} session={session} />

      {/* Exercise block directly on Obsidiana */}
      <div className="min-w-0 border-b border-border/50 pb-4 pt-4">
        <p className="text-[0.75rem] font-medium uppercase tracking-[0.08em] text-text-muted tabular-nums">
          {String(exercisePosition).padStart(2, "0")} /{" "}
          {String(session.ejercicios.length).padStart(2, "0")} EJERCICIOS
        </p>
        <h2 className="mt-1 break-words font-brand text-[1.6875rem] font-bold leading-[1.15] tracking-[-0.02em] text-text-primary">
          {exercise.nombre}
        </h2>
        <div className="mt-2 flex flex-wrap items-baseline justify-between gap-2 tabular-nums">
          <p className="text-[0.9375rem] font-semibold text-thermal-accent">
            {formatSetPositionLabel(setNumber, exercise.seriesObjetivo)}
          </p>
          <p className="text-[0.875rem] text-text-secondary">
            {exercise.repeticionesMinimasObjetivo}–{exercise.repeticionesMaximasObjetivo} reps · RIR{" "}
            {exercise.rirObjetivoMinimo}–{exercise.rirObjetivoMaximo}
          </p>
        </div>
      </div>

      {/* Borderless Weight & Reps + Discrete Reference + Horizontal RIR + Cerámica CTA */}
      <TrainingSetEditor
        exercise={exercise}
        key={`${exercise.id}-${setNumber}`}
        onDirtyChange={onDirtyChange}
        onMissing={onMissing}
        onSaved={handleSaved}
        onUnauthenticated={onUnauthenticated}
        previousSet={previousSet}
        sessionId={session.id}
        setNumber={setNumber}
      />

      {/* Quiet centered secondary actions: Historial · Técnica · Indicaciones */}
      <div className="mt-3.5 flex flex-wrap items-center justify-center gap-x-4 gap-y-1">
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
        {exercise.notas?.trim() ? (
          <button
            aria-expanded={showNotes}
            className="inline-flex min-h-10 items-center gap-1 rounded-control-sm px-2 text-[0.8125rem] font-medium text-text-secondary transition-colors hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
            onClick={() => setShowNotes((current) => !current)}
            type="button"
          >
            <span>Indicaciones</span>
            <ChevronDown
              aria-hidden="true"
              className={showNotes ? "rotate-180 transition-transform" : "transition-transform"}
              size={14}
            />
          </button>
        ) : null}
      </div>

      {showNotes && exercise.notas?.trim() ? (
        <p className="mt-1.5 rounded-control-sm bg-surface px-3.5 py-2.5 text-center text-[0.8125rem] leading-5 text-text-secondary">
          {exercise.notas}
        </p>
      ) : null}
    </div>
  );
}
