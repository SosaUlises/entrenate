"use client";

import { CheckCircle2, Pause, Play, RotateCcw } from "lucide-react";
import { Button } from "@/components/ui/button";
import { cn } from "@/lib/class-names";
import {
  formatRestClock,
  type PersistedRestTimerState,
} from "../rest-timer-state";
import type { TrainingTarget } from "../training-position";
import type { TrainingSession } from "../types/training.types";
import { TrainingProgressRail } from "./training-progress-rail";

const RING_SIZE = 220;
const RING_STROKE = 4.5;
const RING_RADIUS = (RING_SIZE - RING_STROKE * 2) / 2 - 4;
const RING_CIRCUMFERENCE = 2 * Math.PI * RING_RADIUS;

export type RestTimerViewProps = {
  session: TrainingSession;
  restTimer: PersistedRestTimerState;
  remainingSeconds: number;
  nextTarget: TrainingTarget;
  onPause: () => void;
  onResume: () => void;
  onAdjust: (deltaSeconds: number) => void;
  onReset: () => void;
  onContinue: () => void;
};

/**
 * Rest Experience — Variante C circular timer matching Performance First V3.
 * Never auto-advances at 00:00; waits explicitly for user confirmation.
 */
export function RestTimerView({
  session,
  restTimer,
  remainingSeconds,
  nextTarget,
  onPause,
  onResume,
  onAdjust,
  onReset,
  onContinue,
}: RestTimerViewProps) {
  const isCompleted = restTimer.status === "completed" || remainingSeconds <= 0;
  const isPaused = restTimer.status === "paused" && !isCompleted;

  const progress = isCompleted
    ? 1
    : Math.min(1, Math.max(0, remainingSeconds / Math.max(1, restTimer.totalSeconds)));
  const strokeDashoffset = RING_CIRCUMFERENCE * (1 - progress);

  const lastSet = restTimer.lastRegisteredSet;
  const eyebrow = isCompleted
    ? "DESCANSO CUMPLIDO"
    : isPaused
      ? "DESCANSO EN PAUSA"
      : "DESCANSO";

  const ringStroke = isCompleted
    ? "var(--success)"
    : isPaused
      ? "var(--text-muted)"
      : "var(--thermal-accent)";

  const circleAdjustClass =
    "flex size-12 shrink-0 items-center justify-center rounded-full bg-surface font-brand text-[0.8125rem] font-semibold tabular-nums text-text-primary transition-colors duration-[var(--motion-instant)] hover:bg-surface-elevated active:scale-[0.95] disabled:cursor-not-allowed disabled:opacity-40 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none motion-reduce:active:scale-100";

  return (
    <div className="mt-1 flex min-w-0 w-full flex-col">
      <TrainingProgressRail activeExerciseId={nextTarget.exercise.id} session={session} />

      {/* Discrete confirmation of the just-registered set */}
      {lastSet ? (
        <div
          className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1 pt-3 text-[0.875rem] tabular-nums"
          role="status"
        >
          <span className="inline-flex items-center gap-1.5 text-text-secondary">
            <CheckCircle2
              aria-hidden="true"
              className="shrink-0 text-success"
              size={16}
              strokeWidth={2}
            />
            <span>Serie {lastSet.setNumber} registrada</span>
          </span>
          <span className="font-semibold text-text-primary">
            {lastSet.peso} kg × {lastSet.repeticiones} ·{" "}
            {lastSet.rir !== null ? `RIR ${lastSet.rir}` : "Sin RIR"}
          </span>
        </div>
      ) : null}

      {/* Dominant circular timer (Variante C) directly on Obsidiana */}
      <div className="flex flex-col items-center pb-5 pt-5">
        <p
          className={cn(
            "text-[0.75rem] font-semibold uppercase tracking-[0.12em]",
            isCompleted ? "text-success" : "text-text-muted",
          )}
        >
          {eyebrow}
        </p>

        <div className="relative mt-3 flex size-[12.75rem] items-center justify-center min-[375px]:size-[13.75rem]">
          <svg
            aria-hidden="true"
            className="size-full -rotate-90"
            viewBox={`0 0 ${RING_SIZE} ${RING_SIZE}`}
          >
            <circle
              cx={RING_SIZE / 2}
              cy={RING_SIZE / 2}
              fill="none"
              r={RING_RADIUS}
              stroke="var(--surface-elevated)"
              strokeWidth={RING_STROKE}
            />
            <circle
              className="transition-[stroke-dashoffset,stroke] duration-200 ease-linear motion-reduce:transition-none"
              cx={RING_SIZE / 2}
              cy={RING_SIZE / 2}
              fill="none"
              r={RING_RADIUS}
              stroke={ringStroke}
              strokeDasharray={RING_CIRCUMFERENCE}
              strokeDashoffset={strokeDashoffset}
              strokeLinecap="round"
              strokeWidth={RING_STROKE}
            />
          </svg>

          <div className="absolute inset-0 flex flex-col items-center justify-center text-center">
            <span
              aria-label={`Tiempo restante de descanso: ${formatRestClock(remainingSeconds)}`}
              className={cn(
                "font-brand text-[3.25rem] font-bold leading-none tracking-[-0.03em] tabular-nums min-[375px]:text-[3.625rem]",
                isCompleted ? "text-success" : "text-text-primary",
              )}
              role="timer"
            >
              {formatRestClock(remainingSeconds)}
            </span>
            <span className="mt-2 text-[0.8125rem] text-text-muted tabular-nums">
              {isCompleted
                ? "Listo para seguir"
                : isPaused
                  ? `En pausa · de ${formatRestClock(restTimer.totalSeconds)}`
                  : `de ${formatRestClock(restTimer.totalSeconds)}`}
            </span>
          </div>
        </div>

        {/* Polite non-intrusive completion announcement */}
        <span aria-live="polite" className="sr-only">
          {isCompleted ? "Descanso cumplido. Tocá Continuar cuando estés listo." : ""}
        </span>

        {/* Circular controls: -15s · Pause/Resume · +15s */}
        <div className="mt-5 flex items-center justify-center gap-4">
          <button
            aria-label="Restar 15 segundos al descanso"
            className={circleAdjustClass}
            disabled={remainingSeconds <= 0}
            onClick={() => onAdjust(-15)}
            type="button"
          >
            −15s
          </button>

          <button
            aria-label={
              isCompleted
                ? "Reiniciar descanso"
                : isPaused
                  ? "Reanudar descanso"
                  : "Pausar descanso"
            }
            className="flex size-16 shrink-0 items-center justify-center rounded-full bg-primary text-primary-foreground transition-transform duration-[var(--motion-instant)] hover:opacity-95 active:scale-[0.95] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none motion-reduce:active:scale-100"
            onClick={isCompleted ? onReset : isPaused ? onResume : onPause}
            type="button"
          >
            {isCompleted ? (
              <RotateCcw aria-hidden="true" size={22} strokeWidth={2} />
            ) : isPaused ? (
              <Play aria-hidden="true" className="translate-x-0.5" size={24} strokeWidth={2} />
            ) : (
              <Pause aria-hidden="true" size={24} strokeWidth={2} />
            )}
          </button>

          <button
            aria-label="Sumar 15 segundos al descanso"
            className={circleAdjustClass}
            onClick={() => onAdjust(15)}
            type="button"
          >
            +15s
          </button>
        </div>

        {/* Quiet secondary reset action */}
        <button
          className="mt-3 inline-flex min-h-10 items-center gap-1.5 rounded-control-sm px-3 text-[0.8125rem] font-medium text-text-secondary transition-colors hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
          onClick={onReset}
          type="button"
        >
          <RotateCcw aria-hidden="true" size={14} strokeWidth={1.85} />
          <span>Reiniciar descanso</span>
        </button>
      </div>

      {/* Next set / exercise preview */}
      <div className="min-w-0 border-t border-border/50 pt-4">
        <p className="text-[0.75rem] font-medium uppercase tracking-[0.08em] text-text-muted">
          A continuación
        </p>
        <h2 className="mt-1 break-words font-brand text-[1.25rem] font-bold leading-tight tracking-[-0.015em] text-text-primary">
          {nextTarget.exercise.nombre}
        </h2>
        <div className="mt-1.5 flex flex-wrap items-baseline justify-between gap-2 tabular-nums">
          <p className="text-[0.9375rem] font-semibold text-thermal-accent">
            Serie {nextTarget.setNumber} de {nextTarget.exercise.seriesObjetivo}
          </p>
          <p className="text-[0.875rem] text-text-secondary">
            {nextTarget.exercise.repeticionesMinimasObjetivo}–
            {nextTarget.exercise.repeticionesMaximasObjetivo} reps · RIR{" "}
            {nextTarget.exercise.rirObjetivoMinimo}–{nextTarget.exercise.rirObjetivoMaximo}
          </p>
        </div>
      </div>

      {/* Explicit user confirmation CTA: subtle outline while resting, solid Cerámica when completed */}
      <div className="mt-4">
        {isCompleted ? (
          <Button fullWidth onClick={onContinue} size="lg" type="button" variant="primary">
            Continuar
          </Button>
        ) : (
          <button
            className="flex min-h-12 w-full items-center justify-center rounded-control border border-border/75 bg-transparent px-4 font-brand text-[0.9375rem] font-semibold text-text-primary transition-colors duration-[var(--motion-fast)] hover:border-border-control hover:bg-surface active:scale-[0.99] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none motion-reduce:active:scale-100"
            onClick={onContinue}
            type="button"
          >
            Finalizar descanso
          </button>
        )}
      </div>
    </div>
  );
}
