"use client";

import { History } from "lucide-react";
import { useCallback, useEffect, useRef, useState } from "react";
import { Alert } from "@/components/ui/alert";
import { BottomSheet } from "@/components/ui/bottom-sheet";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { getExerciseProgressAction } from "@/features/progress/actions/get-exercise-progress.action";
import {
  classifyExerciseHistoryResult,
  type ExerciseHistorySheetState,
} from "../training-set-validation";
import type { TrainingSessionExercise } from "../types/training.types";

function formatShortDate(rawDate: string): string {
  const parsed = new Date(rawDate);
  if (Number.isNaN(parsed.getTime())) return rawDate;
  return new Intl.DateTimeFormat("es-AR", {
    day: "2-digit",
    month: "short",
    year: "numeric",
  }).format(parsed);
}

export type ExerciseHistoryTriggerProps = {
  exercise: TrainingSessionExercise;
  sessionId: string;
  variant?: "pill" | "icon" | "ghost";
  onUnauthenticated: () => void;
};

/**
 * On-demand exercise history BottomSheet backed by the existing getExerciseProgressAction endpoint.
 * Shows current-session completed sets alongside previous sessions, cleanly distinguishing
 * absence of prior records ("empty") from unavailable history ("unavailable").
 */
export function ExerciseHistoryTrigger({
  exercise,
  sessionId,
  variant = "ghost",
  onUnauthenticated,
}: ExerciseHistoryTriggerProps) {
  const [open, setOpen] = useState(false);
  const [historyState, setHistoryState] = useState<ExerciseHistorySheetState>({
    status: "idle",
  });
  const loadedExerciseIdRef = useRef<string | null>(null);

  const loadHistory = useCallback(async () => {
    setHistoryState({ status: "loading" });
    try {
      const result = await getExerciseProgressAction(exercise.ejercicioId);
      const next = classifyExerciseHistoryResult(result, sessionId);
      if (next.status === "unauthenticated") {
        setOpen(false);
        onUnauthenticated();
        return;
      }
      loadedExerciseIdRef.current = exercise.ejercicioId;
      setHistoryState(next);
    } catch {
      setHistoryState({ status: "unavailable" });
    }
  }, [exercise.ejercicioId, onUnauthenticated, sessionId]);

  useEffect(() => {
    if (!open) return;
    if (
      loadedExerciseIdRef.current === exercise.ejercicioId &&
      (historyState.status === "ready" || historyState.status === "empty")
    ) {
      return;
    }
    const frame = window.requestAnimationFrame(() => {
      void loadHistory();
    });
    return () => window.cancelAnimationFrame(frame);
  }, [exercise.ejercicioId, historyState.status, loadHistory, open]);

  const currentCompletedSets = exercise.series
    .filter((set) => set.completada)
    .sort((first, second) => first.numeroSerie - second.numeroSerie);

  return (
    <>
      <button
        aria-label="Ver historial del ejercicio"
        className={
          variant === "icon"
            ? "inline-flex size-11 shrink-0 items-center justify-center rounded-control-sm border border-border/70 bg-surface text-text-secondary transition-colors hover:border-border-control hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
            : variant === "ghost"
              ? "inline-flex min-h-10 shrink-0 items-center gap-1.5 rounded-control-sm px-2 text-[0.8125rem] font-medium text-text-secondary transition-colors hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
              : "inline-flex min-h-11 shrink-0 items-center gap-1.5 rounded-control-sm border border-border/70 bg-surface px-3 text-[0.8125rem] font-semibold text-text-secondary transition-colors hover:border-border-control hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
        }
        onClick={() => setOpen(true)}
        type="button"
      >
        <History
          aria-hidden="true"
          className={variant === "pill" ? "text-info" : ""}
          size={variant === "icon" ? 18 : 14}
          strokeWidth={1.85}
        />
        {variant === "icon" ? null : "Historial"}
      </button>

      <BottomSheet
        closeLabel="Cerrar historial"
        description={`${exercise.seriesObjetivo} series · ${exercise.repeticionesMinimasObjetivo}–${exercise.repeticionesMaximasObjetivo} reps · RIR ${exercise.rirObjetivoMinimo}–${exercise.rirObjetivoMaximo}`}
        onClose={() => setOpen(false)}
        open={open}
        title={exercise.nombre}
      >
        <div className="space-y-6">
          <section aria-label="Series registradas en esta sesión">
            <h3 className="text-[0.75rem] font-semibold uppercase tracking-[0.08em] text-text-muted">
              Esta sesión
            </h3>
            {currentCompletedSets.length === 0 ? (
              <p className="mt-2 rounded-card bg-surface px-4 py-3 text-sm text-text-secondary">
                Todavía no registraste series de este ejercicio hoy.
              </p>
            ) : (
              <ul className="mt-2 divide-y divide-border/35 rounded-card bg-surface px-4">
                {currentCompletedSets.map((set) => (
                  <li
                    className="grid min-h-11 grid-cols-[4.75rem_minmax(0,1fr)_auto_4rem] items-baseline gap-x-2 py-2.5 text-sm tabular-nums"
                    key={set.numeroSerie}
                  >
                    <span className="font-medium text-text-muted">
                      Serie {String(set.numeroSerie).padStart(2, "0")}
                    </span>
                    <span className="text-right font-brand font-semibold text-text-primary">
                      {set.peso} kg
                    </span>
                    <span className="text-right text-text-secondary">
                      {set.repeticiones} reps
                    </span>
                    <span
                      className={
                        set.rir !== null
                          ? "text-right font-medium text-text-secondary"
                          : "text-right text-text-muted"
                      }
                    >
                      {set.rir !== null ? `RIR ${set.rir}` : "Sin RIR"}
                    </span>
                  </li>
                ))}
              </ul>
            )}
          </section>

          <section aria-label="Sesiones anteriores">
            <h3 className="text-[0.75rem] font-semibold uppercase tracking-[0.08em] text-text-muted">
              Sesiones anteriores
            </h3>

            {historyState.status === "loading" || historyState.status === "idle" ? (
              <div className="mt-2 space-y-2.5" aria-busy="true" aria-label="Cargando historial anterior">
                <Skeleton className="h-16 w-full rounded-card" />
                <Skeleton className="h-16 w-full rounded-card" />
              </div>
            ) : null}

            {historyState.status === "empty" ? (
              <p className="mt-2 rounded-card bg-surface px-4 py-3.5 text-sm leading-5 text-text-secondary">
                Todavía no hay registros anteriores de este ejercicio. Cuando completes sesiones, vas a ver tus referencias acá.
              </p>
            ) : null}

            {historyState.status === "unavailable" ? (
              <div className="mt-2 space-y-3">
                <Alert variant="warning">
                  No pudimos cargar el historial anterior en este momento. Podés seguir entrenando sin interrupciones.
                </Alert>
                <Button fullWidth onClick={() => void loadHistory()} size="md" variant="secondary">
                  Reintentar
                </Button>
              </div>
            ) : null}

            {historyState.status === "ready" ? (
              <ul className="mt-2 space-y-3">
                {historyState.entries.map((entry) => (
                  <li
                    className="rounded-card bg-surface px-4 py-3.5"
                    key={entry.sessionId}
                  >
                    <div className="flex flex-wrap items-baseline justify-between gap-2 pb-2.5">
                      <span className="font-brand text-sm font-bold text-text-primary">
                        {formatShortDate(entry.horaInicio || entry.fecha)}
                      </span>
                      {entry.mejorSerie ? (
                        <span className="text-[0.8125rem] font-medium text-info tabular-nums">
                          Mejor: {entry.mejorSerie.peso} kg × {entry.mejorSerie.repeticiones}
                        </span>
                      ) : null}
                    </div>
                    <ul className="divide-y divide-border/25 border-t border-border/35 pt-1">
                      {entry.series.map((set) => (
                        <li
                          className="grid grid-cols-[4.75rem_minmax(0,1fr)_auto_4rem] items-baseline gap-x-2 py-2 text-[0.8125rem] tabular-nums"
                          key={`${entry.sessionId}-${set.numeroSerie}`}
                        >
                          <span className="text-text-muted">
                            Serie {String(set.numeroSerie).padStart(2, "0")}
                          </span>
                          <span className="text-right font-brand font-semibold text-text-primary">
                            {set.peso} kg
                          </span>
                          <span className="text-right text-text-secondary">
                            {set.repeticiones} reps
                          </span>
                          <span
                            className={
                              set.rir !== null
                                ? "text-right text-text-secondary"
                                : "text-right text-text-muted"
                            }
                          >
                            {set.rir !== null ? `RIR ${set.rir}` : "Sin RIR"}
                          </span>
                        </li>
                      ))}
                    </ul>
                  </li>
                ))}
              </ul>
            ) : null}
          </section>
        </div>
      </BottomSheet>
    </>
  );
}
