"use client";

import { Check, ChevronDown } from "lucide-react";
import { useEffect, useRef, useState, type Dispatch, type SetStateAction } from "react";
import { Button } from "@/components/ui/button";
import { getFirstMissingTarget, type TrainingTarget } from "../training-position";
import type { TrainingSession, TrainingSet } from "../types/training.types";
import { ExerciseHistoryTrigger } from "./exercise-history-sheet";
import { TrainingProgressRail } from "./training-progress-rail";
import { TrainingSetEditor } from "./training-set-editor";
import { TrainingTechniqueTrigger } from "./training-technique-sheet";

export type GuidedRestState = {
  remaining: number;
  next: TrainingTarget;
  sourceExerciseSessionId: string;
  startedAtUtc: string;
};

type RestAdjustmentFeedback = { amount: number; id: number };

function formatTime(seconds: number): string {
  return `${String(Math.floor(seconds / 60)).padStart(2, "0")}:${String(seconds % 60).padStart(2, "0")}`;
}

export function GuidedTrainingView({
  rest,
  setRest,
  session,
  onDirtyChange,
  onFinish,
  onMissing,
  onSaved,
  onUnauthenticated,
  onVisibleExerciseChange,
  visibleExerciseSessionId,
  workoutGuideIds,
}: {
  rest: GuidedRestState | null;
  setRest: Dispatch<SetStateAction<GuidedRestState | null>>;
  session: TrainingSession;
  onDirtyChange: (isDirty: boolean) => void;
  onFinish: () => void;
  onMissing: () => void;
  onSaved: (exerciseId: string, set: TrainingSet) => void;
  onUnauthenticated: () => void;
  onVisibleExerciseChange: (exerciseSessionId: string | null) => void;
  visibleExerciseSessionId: string | null;
  workoutGuideIds: Record<string, string>;
  muscleGroupByExerciseId?: Record<string, string>;
}) {
  const [showSavedNotice, setShowSavedNotice] = useState(false);
  const [showNotes, setShowNotes] = useState(false);
  const target = getFirstMissingTarget(session);
  const restMatchesAuthoritativeTarget = Boolean(
    rest &&
      target &&
      rest.next.exercise.id === target.exercise.id &&
      rest.next.setNumber === target.setNumber,
  );
  const previewExercise =
    visibleExerciseSessionId && visibleExerciseSessionId !== target?.exercise.id
      ? session.ejercicios.find((exercise) => exercise.id === visibleExerciseSessionId) ?? null
      : null;

  useEffect(() => {
    if (!showSavedNotice) return;
    const timeout = window.setTimeout(() => setShowSavedNotice(false), 360);
    return () => window.clearTimeout(timeout);
  }, [showSavedNotice]);

  useEffect(() => {
    if (rest && !restMatchesAuthoritativeTarget) setRest(null);
  }, [rest, restMatchesAuthoritativeTarget, setRest]);

  function adjustRest(seconds: number) {
    setRest((current) =>
      current ? { ...current, remaining: Math.max(0, current.remaining + seconds) } : null,
    );
  }

  if (rest && restMatchesAuthoritativeTarget) {
    return (
      <RestView
        onAdjust={adjustRest}
        onContinue={() => setRest(null)}
        remaining={rest.remaining}
        session={session}
        showSavedNotice={showSavedNotice}
        target={rest.next}
      />
    );
  }

  if (!target) {
    const registeredSets = session.ejercicios.reduce(
      (total, exercise) => total + exercise.series.length,
      0,
    );
    const omittedExercises = session.ejercicios.filter((exercise) => exercise.omitido);
    return (
      <div className="mt-1 min-w-0 w-full space-y-5">
        <TrainingProgressRail session={session} />
        <div className="pt-3">
          <p className="text-[0.75rem] font-semibold uppercase tracking-[0.08em] text-success">
            Sesión lista
          </p>
          <h2 className="mt-1.5 font-brand text-[1.75rem] font-bold leading-tight text-text-primary">
            Entrenamiento listo
          </h2>
          <p className="mt-2 text-[0.9375rem] leading-6 text-text-secondary tabular-nums">
            {session.ejercicios.length}{" "}
            {session.ejercicios.length === 1 ? "ejercicio" : "ejercicios"}
            {omittedExercises.length > 0
              ? ` (${omittedExercises.length} ${omittedExercises.length === 1 ? "omitido" : "omitidos"})`
              : ""}
            {" · "}
            {registeredSets}{" "}
            {registeredSets === 1 ? "serie registrada" : "series registradas"}
          </p>
          <Button className="mt-6" fullWidth onClick={onFinish} size="lg">
            Finalizar entrenamiento
          </Button>
        </div>
      </div>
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
    const next = getFirstMissingTarget(session, { exerciseId: exercise.id, set });
    onSaved(exercise.id, set);
    if (next) {
      onVisibleExerciseChange(next.exercise.id);
      setShowSavedNotice(true);
      setRest({
        next,
        remaining: exercise.descansoObjetivoSegundos,
        sourceExerciseSessionId: exercise.id,
        startedAtUtc: new Date().toISOString(),
      });
    } else {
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
            Serie {setNumber} de {exercise.seriesObjetivo}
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

/**
 * Existing operational RestView preserved until subphase 04.2 (Rest Experience Variante C).
 */
function RestView({
  onAdjust,
  onContinue,
  remaining,
  session,
  showSavedNotice,
  target,
}: {
  onAdjust: (seconds: number) => void;
  onContinue: () => void;
  remaining: number;
  session: TrainingSession;
  showSavedNotice: boolean;
  target: TrainingTarget;
}) {
  const [feedback, setFeedback] = useState<RestAdjustmentFeedback | null>(null);
  const feedbackRef = useRef<HTMLSpanElement>(null);
  const feedbackSequenceRef = useRef(0);

  useEffect(() => {
    if (!feedback || !feedbackRef.current) return;

    const element = feedbackRef.current;
    const prefersReducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const animation = prefersReducedMotion
      ? null
      : element.animate(
          [
            { opacity: 0, transform: "translateY(4px)" },
            { opacity: 1, transform: "translateY(0)", offset: 0.25 },
            { opacity: 0, transform: "translateY(-4px)" },
          ],
          { duration: 200, easing: "cubic-bezier(0.22, 1, 0.36, 1)" },
        );

    if (prefersReducedMotion) element.style.opacity = "1";
    const timeout = window.setTimeout(() => setFeedback(null), 220);

    return () => {
      animation?.cancel();
      element.style.opacity = "";
      window.clearTimeout(timeout);
    };
  }, [feedback]);

  function adjust(seconds: number) {
    onAdjust(seconds);
    feedbackSequenceRef.current += 1;
    setFeedback({ amount: seconds, id: feedbackSequenceRef.current });
  }

  return (
    <div className="mt-1 flex min-h-[calc(100dvh-10rem)] min-w-0 w-full flex-col text-center">
      <TrainingProgressRail activeExerciseId={target.exercise.id} session={session} />
      <div aria-live="polite" className="mt-3 flex h-5 items-center justify-center" role="status">
        {showSavedNotice ? (
          <p className="inline-flex items-center gap-1.5 text-[0.8125rem] font-semibold text-success">
            <Check aria-hidden="true" size={15} strokeWidth={2.25} />
            Serie registrada
          </p>
        ) : null}
      </div>
      <div className="flex flex-1 flex-col items-center justify-center py-4">
        <p
          aria-live="polite"
          className="text-[0.8125rem] font-semibold leading-5 tracking-[0.08em] text-text-secondary/85"
        >
          {remaining > 0 ? "DESCANSO" : "DESCANSO TERMINADO"}
        </p>
        <p
          aria-label={`${remaining} segundos restantes de descanso`}
          className={`mt-3 font-brand text-[5.25rem] font-bold leading-none tabular-nums sm:text-[6.5rem] ${
            remaining > 0 && remaining <= 5 ? "text-warning" : "text-text-primary"
          }`}
          role="timer"
        >
          {formatTime(remaining)}
        </p>
        <div className="mt-4 flex w-full max-w-xs items-center justify-center gap-3">
          <button
            aria-label="Restar 15 segundos al descanso"
            className="training-rest-adjust min-h-12 min-w-24 rounded-control-sm px-3 text-sm font-semibold text-text-secondary transition-colors duration-150 focus-visible:outline-2 focus-visible:outline-focus disabled:cursor-not-allowed disabled:opacity-35 motion-reduce:transition-none"
            disabled={remaining === 0}
            onClick={() => adjust(-15)}
            type="button"
          >
            −15 s
          </button>
          <button
            aria-label="Agregar 15 segundos al descanso"
            className="training-rest-adjust min-h-12 min-w-24 rounded-control-sm px-3 text-sm font-semibold text-text-primary transition-colors duration-150 focus-visible:outline-2 focus-visible:outline-focus motion-reduce:transition-none"
            onClick={() => adjust(15)}
            type="button"
          >
            +15 s
          </button>
        </div>
        <div
          aria-live="polite"
          className="training-accent-text mt-1 flex h-5 items-center justify-center text-[0.8125rem] font-semibold"
        >
          {feedback ? (
            <span className="opacity-0" key={feedback.id} ref={feedbackRef}>
              {feedback.amount > 0 ? "+15 s" : "−15 s"}
            </span>
          ) : null}
        </div>
      </div>
      <div className="min-w-0 border-t border-border/50 pt-5 text-left">
        <div className="flex min-w-0 items-center justify-between gap-3">
          <p className="text-[0.8125rem] font-semibold leading-5 tracking-[0.08em] text-text-secondary/85">
            SIGUE
          </p>
          <p className="font-brand text-[0.8125rem] font-semibold leading-5 tabular-nums text-text-secondary">
            EJERCICIO {String(target.exercisePosition).padStart(2, "0")} /{" "}
            {String(session.ejercicios.length).padStart(2, "0")}
          </p>
        </div>
        <p className="mt-2 break-words font-brand text-xl font-bold leading-tight text-text-primary">
          {target.exercise.nombre}
        </p>
        <p className="mt-1 font-brand text-[0.9375rem] font-semibold leading-5 tabular-nums text-text-secondary">
          Serie {String(target.setNumber).padStart(2, "0")} /{" "}
          {String(target.exercise.seriesObjetivo).padStart(2, "0")}
        </p>
        {remaining > 0 ? (
          <button
            className="training-secondary-action mt-4 inline-flex min-h-12 w-full items-center justify-center rounded-control-sm text-sm font-semibold text-text-secondary transition-colors duration-150 focus-visible:outline-2 focus-visible:outline-focus motion-reduce:transition-none"
            onClick={onContinue}
            type="button"
          >
            Terminar descanso
          </button>
        ) : (
          <Button className="mt-4" fullWidth onClick={onContinue} size="lg">
            Continuar
          </Button>
        )}
      </div>
    </div>
  );
}
