"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  ArrowLeft,
  Check,
  ChevronRight,
  Play,
  Search,
  SlidersHorizontal,
} from "lucide-react";
import { useCallback, useEffect, useRef, useState } from "react";
import { Alert } from "@/components/ui/alert";
import { BottomSheet } from "@/components/ui/bottom-sheet";
import { Button, buttonClassName } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Skeleton } from "@/components/ui/skeleton";
import { getRoutineDetailAction } from "@/features/routines/actions/get-routine-detail.action";
import type {
  RoutineDetail,
  RoutineSummary,
} from "@/features/routines/types/routine.types";
import {
  getActiveTrainingSessionAction,
  startTrainingSessionAction,
} from "@/features/training/actions/training.actions";
import type { TrainingSession } from "@/features/training/types/training.types";
import { cn } from "@/lib/class-names";

type SessionPickerSheetProps = {
  onActiveSessionFound: (session: TrainingSession) => void;
  onClose: () => void;
  onUnauthenticated: () => void;
  open: boolean;
  routines: RoutineSummary[];
};

type PickerError =
  | { kind: "detail"; routineId: string }
  | { kind: "verification" }
  | { kind: "start" };

export function SessionPickerSheet({
  onActiveSessionFound,
  onClose,
  onUnauthenticated,
  open,
  routines,
}: SessionPickerSheetProps) {
  const router = useRouter();
  const isSingleRoutine = routines.length === 1;
  const singleRoutineId = isSingleRoutine ? routines[0].id : null;

  const [selectedRoutine, setSelectedRoutine] = useState<RoutineDetail | null>(null);
  const [selectedDayId, setSelectedDayId] = useState<string | null>(null);
  const [loadingRoutineId, setLoadingRoutineId] = useState<string | null>(
    open && singleRoutineId ? singleRoutineId : null,
  );
  const [isStarting, setIsStarting] = useState(false);
  const [searchQuery, setSearchQuery] = useState("");
  const [error, setError] = useState<PickerError | null>(null);

  const startingRef = useRef(false);
  const activeFetchIdRef = useRef(0);

  const fetchRoutineDetail = useCallback(
    async (routineId: string, fetchId: number) => {
      try {
        const result = await getRoutineDetailAction(routineId);
        if (fetchId !== activeFetchIdRef.current) return;

        if (result.status === "unauthenticated") {
          onUnauthenticated();
          return;
        }
        if (result.status !== "ready") {
          setError({ kind: "detail", routineId });
          return;
        }

        const sortedDays = [...result.routine.dias].sort(
          (first, second) => first.orden - second.orden,
        );
        setSelectedRoutine({ ...result.routine, dias: sortedDays });
      } catch {
        if (fetchId === activeFetchIdRef.current) {
          setError({ kind: "detail", routineId });
        }
      } finally {
        if (fetchId === activeFetchIdRef.current) {
          setLoadingRoutineId(null);
        }
      }
    },
    [onUnauthenticated],
  );

  const loadRoutineDetail = useCallback(
    (routineId: string) => {
      if (startingRef.current) return;

      const fetchId = ++activeFetchIdRef.current;
      setLoadingRoutineId(routineId);
      setError(null);
      setSelectedDayId(null);
      void fetchRoutineDetail(routineId, fetchId);
    },
    [fetchRoutineDetail],
  );

  useEffect(() => {
    if (!open || !singleRoutineId) return;

    const fetchId = ++activeFetchIdRef.current;
    void fetchRoutineDetail(singleRoutineId, fetchId);

    return () => {
      activeFetchIdRef.current += 1;
    };
  }, [fetchRoutineDetail, open, singleRoutineId]);

  const recoverActiveSession = async (): Promise<
    "none" | "blocked" | "unauthenticated" | "error"
  > => {
    const result = await getActiveTrainingSessionAction();

    if (result.status === "success") {
      onClose();
      onActiveSessionFound(result.data);
      return "blocked";
    }
    if (result.status === "unauthenticated") {
      onUnauthenticated();
      return "unauthenticated";
    }
    if (result.status === "not-found") {
      return "none";
    }

    setError({ kind: "verification" });
    return "error";
  };

  const handleConfirmStart = async () => {
    if (startingRef.current || !selectedDayId) return;

    startingRef.current = true;
    setIsStarting(true);
    setError(null);

    try {
      const activeState = await recoverActiveSession();
      if (activeState !== "none") return;

      const result = await startTrainingSessionAction(selectedDayId);
      if (result.status === "success") {
        router.push("/training");
        return;
      }
      if (result.status === "unauthenticated") {
        onUnauthenticated();
        return;
      }
      if (result.status === "conflict") {
        const recoveryState = await recoverActiveSession();
        if (recoveryState === "none") {
          setError({ kind: "start" });
        }
        return;
      }

      setError({ kind: "start" });
    } catch {
      setError({ kind: "verification" });
    } finally {
      startingRef.current = false;
      setIsStarting(false);
    }
  };

  const isBusy = isStarting || Boolean(loadingRoutineId);
  const showSearch = !isSingleRoutine && !selectedRoutine && routines.length >= 7;
  const normalizedQuery = searchQuery.trim().toLocaleLowerCase("es-AR");
  const visibleRoutines = normalizedQuery
    ? routines.filter((routine) =>
        routine.nombre.toLocaleLowerCase("es-AR").includes(normalizedQuery),
      )
    : routines;

  const description = selectedRoutine
    ? selectedRoutine.nombre
    : isSingleRoutine
      ? routines[0].nombre
      : "Elegí una rutina para ver sus días.";

  const hasDaysToConfirm = Boolean(selectedRoutine && selectedRoutine.dias.length > 0);

  return (
    <BottomSheet
      closeLabel="Cerrar selector de sesiones"
      description={description}
      dismissible={!isBusy}
      footer={
        hasDaysToConfirm ? (
          <Button
            disabled={!selectedDayId || isStarting}
            fullWidth
            isLoading={isStarting}
            onClick={() => void handleConfirmStart()}
            size="lg"
            variant="primary"
          >
            {!isStarting ? <Play aria-hidden="true" strokeWidth={2} /> : null}
            {isStarting ? "Iniciando entrenamiento..." : "Empezar entrenamiento"}
          </Button>
        ) : undefined
      }
      onClose={onClose}
      open={open}
      title="¿Qué entrenamos hoy?"
    >
      {error ? (
        <div className="mb-4">
          <Alert variant="error">
            {error.kind === "detail"
              ? "No pudimos cargar los días de esta rutina. Intentá nuevamente."
              : error.kind === "verification"
                ? "No pudimos verificar si ya tenés un entrenamiento en curso. Intentá nuevamente."
                : "No pudimos iniciar el entrenamiento. Intentá nuevamente."}
          </Alert>
          {error.kind === "detail" ? (
            <Button
              className="mt-3"
              onClick={() => void loadRoutineDetail(error.routineId)}
              size="sm"
              variant="secondary"
            >
              Reintentar
            </Button>
          ) : null}
        </div>
      ) : null}

      {loadingRoutineId ? (
        <div aria-label="Cargando días de entrenamiento" className="space-y-3" role="status">
          <Skeleton className="h-[4.25rem] w-full" rounded="md" />
          <Skeleton className="h-[4.25rem] w-full" rounded="md" />
          <Skeleton className="h-[4.25rem] w-full" rounded="md" />
        </div>
      ) : selectedRoutine ? (
        <div>
          {!isSingleRoutine ? (
            <button
              className="mb-3 -ml-1 inline-flex min-h-11 items-center gap-2 rounded-control-sm px-2 text-sm font-semibold text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-active hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus disabled:opacity-50 motion-reduce:transition-none"
              disabled={isStarting}
              onClick={() => {
                setSelectedRoutine(null);
                setSelectedDayId(null);
                setError(null);
              }}
              type="button"
            >
              <ArrowLeft aria-hidden="true" size={16} strokeWidth={2} />
              Cambiar rutina
            </button>
          ) : null}

          {selectedRoutine.dias.length === 0 ? (
            <div className="py-2">
              <p className="text-sm leading-6 text-text-secondary">
                Esta rutina todavía no tiene días configurados.
              </p>
              <Link
                className={buttonClassName({
                  className: "mt-4",
                  size: "md",
                  variant: "secondary",
                })}
                href={`/routines/${encodeURIComponent(selectedRoutine.id)}/edit`}
              >
                Editar rutina
              </Link>
            </div>
          ) : (
            <div
              aria-label={`Días de ${selectedRoutine.nombre}`}
              className="space-y-2.5"
              role="radiogroup"
            >
              {selectedRoutine.dias.map((day) => {
                const isSelected = selectedDayId === day.id;
                const exerciseCount = day.ejercicios.length;

                return (
                  <div
                    className={cn(
                      "rounded-control border transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] motion-reduce:transition-none",
                      isSelected
                        ? "border-thermal-accent bg-surface-interactive"
                        : "border-border bg-surface hover:border-border-strong",
                    )}
                    key={day.id}
                  >
                    <button
                      aria-checked={isSelected}
                      className="flex min-h-[4.25rem] w-full min-w-0 items-center gap-3.5 rounded-control px-4 py-3 text-left focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-focus disabled:cursor-not-allowed disabled:opacity-60"
                      disabled={isStarting}
                      onClick={() => {
                        setSelectedDayId(day.id);
                        setError(null);
                      }}
                      role="radio"
                      type="button"
                    >
                      <span
                        aria-hidden="true"
                        className={cn(
                          "flex size-6 shrink-0 items-center justify-center rounded-full border transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] motion-reduce:transition-none",
                          isSelected
                            ? "border-thermal-accent bg-thermal-accent text-primary-foreground"
                            : "border-border-control bg-transparent text-transparent",
                        )}
                      >
                        <Check size={14} strokeWidth={2.75} />
                      </span>
                      <span className="min-w-0 flex-1">
                        <span className="block break-words font-brand text-[1.0625rem] font-semibold leading-6 text-text-primary">
                          {day.nombre}
                        </span>
                        <span className="mt-0.5 block text-[0.8125rem] font-medium leading-5 text-text-secondary">
                          {exerciseCount} {exerciseCount === 1 ? "ejercicio" : "ejercicios"}
                        </span>
                      </span>
                    </button>

                    {selectedRoutine.activa ? (
                      <div className="border-t border-border/70 px-3 py-1">
                        <Link
                          className="inline-flex min-h-11 items-center gap-2 rounded-control-sm px-1 text-[0.8125rem] font-semibold text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus motion-reduce:transition-none"
                          href={`/coach/adaptive-training/${encodeURIComponent(selectedRoutine.id)}/${encodeURIComponent(day.id)}`}
                        >
                          <SlidersHorizontal aria-hidden="true" className="text-info" size={15} />
                          Adaptar hoy
                        </Link>
                      </div>
                    ) : null}
                  </div>
                );
              })}
            </div>
          )}
        </div>
      ) : (
        <div>
          {showSearch ? (
            <div className="relative mb-4">
              <label className="sr-only" htmlFor="session-picker-routine-search">
                Buscar rutina por nombre
              </label>
              <Search
                aria-hidden="true"
                className="pointer-events-none absolute top-1/2 left-4 -translate-y-1/2 text-text-muted"
                size={18}
                strokeWidth={1.8}
              />
              <Input
                autoComplete="off"
                className="pl-11"
                id="session-picker-routine-search"
                onChange={(event) => setSearchQuery(event.target.value)}
                placeholder="Buscar rutina"
                type="search"
                value={searchQuery}
              />
            </div>
          ) : null}

          {visibleRoutines.length > 0 ? (
            <ul className="space-y-2.5">
              {visibleRoutines.map((routine) => (
                <li key={routine.id}>
                  <button
                    className="group flex min-h-[4.25rem] w-full min-w-0 items-center justify-between gap-4 rounded-control border border-border bg-surface px-4 py-3 text-left transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:border-border-strong hover:bg-surface-interactive focus-visible:outline-2 focus-visible:outline-focus disabled:cursor-wait disabled:opacity-60 motion-reduce:transition-none"
                    disabled={isBusy}
                    onClick={() => void loadRoutineDetail(routine.id)}
                    type="button"
                  >
                    <span className="min-w-0 flex-1">
                      <span className="line-clamp-2 break-words font-brand text-[1.0625rem] font-semibold leading-6 text-text-primary">
                        {routine.nombre}
                      </span>
                      <span className="mt-0.5 block text-[0.8125rem] font-medium leading-5 text-text-secondary">
                        {routine.cantidadDias}{" "}
                        {routine.cantidadDias === 1 ? "día" : "días"} de entrenamiento
                      </span>
                    </span>
                    <ChevronRight
                      aria-hidden="true"
                      className="shrink-0 text-text-muted transition-transform duration-[var(--motion-standard)] ease-[var(--ease-precise)] group-hover:translate-x-0.5 group-hover:text-text-primary motion-reduce:transition-none"
                      size={18}
                    />
                  </button>
                </li>
              ))}
            </ul>
          ) : (
            <p className="py-6 text-center text-sm leading-6 text-text-secondary" role="status">
              No encontramos rutinas con ese nombre.
            </p>
          )}
        </div>
      )}
    </BottomSheet>
  );
}
