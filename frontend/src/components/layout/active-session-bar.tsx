"use client";

import Link from "next/link";
import { useActiveTrainingSession } from "@/features/training/context/active-training-session-context";
import { formatRestClock } from "@/features/training/rest-timer-state";
import { getFirstMissingTarget } from "@/features/training/training-position";
import { cn } from "@/lib/class-names";

/**
 * Compact active training bar rendered above the primary bottom navigation
 * whenever an active session exists and the user is outside immersive surfaces.
 * Never includes destructive actions (no cancel/finish).
 */
export function ActiveSessionBar() {
  const { activeSession, restTimer, remainingSeconds } = useActiveTrainingSession();

  if (!activeSession) {
    return null;
  }

  const nextTarget = getFirstMissingTarget(activeSession);
  const isResting = Boolean(restTimer);
  const isRestRunning = restTimer?.status === "running" && remainingSeconds > 0;
  const isRestPaused = restTimer?.status === "paused" && remainingSeconds > 0;
  const isRestCompleted = Boolean(restTimer && (restTimer.status === "completed" || remainingSeconds <= 0));

  const primaryTitle = nextTarget ? nextTarget.exercise.nombre : "Entrenamiento listo";

  let statusLabel: string;
  let statusToneClass = "text-text-secondary";

  if (isRestRunning) {
    statusLabel = `Descanso · ${formatRestClock(remainingSeconds)}`;
    statusToneClass = "text-thermal-accent";
  } else if (isRestPaused) {
    statusLabel = `Descanso en pausa · ${formatRestClock(remainingSeconds)}`;
    statusToneClass = "text-text-secondary";
  } else if (isRestCompleted) {
    statusLabel = "Descanso cumplido · 00:00";
    statusToneClass = "text-success";
  } else if (nextTarget) {
    statusLabel = `Serie ${nextTarget.setNumber} de ${nextTarget.exercise.seriesObjetivo}`;
  } else {
    statusLabel = "Lista para finalizar";
    statusToneClass = "text-success";
  }

  return (
    <div
      aria-label="Entrenamiento activo"
      className="border-t border-border/80 bg-surface-elevated/95 backdrop-blur-sm"
      role="region"
    >
      <div className="mx-auto flex min-h-14 w-full max-w-[37.5rem] items-center justify-between gap-3 px-4 py-2">
        <div className="flex min-w-0 items-center gap-2.5">
          <span
            aria-hidden="true"
            className={cn(
              "size-2 shrink-0 rounded-full",
              isRestCompleted || !nextTarget
                ? "bg-success"
                : isRestPaused
                  ? "bg-text-muted"
                  : "bg-thermal-accent",
              isRestRunning && "animate-pulse motion-reduce:animate-none",
            )}
          />
          <div className="min-w-0">
            <p className="truncate font-brand text-[0.875rem] font-bold leading-5 text-text-primary">
              {primaryTitle}
            </p>
            <p className={cn("truncate text-[0.75rem] font-medium leading-4 tabular-nums", statusToneClass)}>
              {statusLabel}
            </p>
          </div>
        </div>

        <Link
          aria-label={
            isResting
              ? `Retomar entrenamiento, ${statusLabel}`
              : `Retomar entrenamiento: ${primaryTitle}`
          }
          className="inline-flex min-h-9 shrink-0 items-center justify-center rounded-control-sm bg-primary px-3.5 font-brand text-[0.8125rem] font-semibold text-primary-foreground transition-opacity hover:opacity-90 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
          href="/training"
        >
          Retomar
        </Link>
      </div>
    </div>
  );
}
