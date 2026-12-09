"use client";

import { ArrowLeftRight, Check, ChevronDown, ChevronRight, Ellipsis, X } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { BottomSheet } from "@/components/ui/bottom-sheet";
import { Button } from "@/components/ui/button";
import { Spinner } from "@/components/ui/spinner";
import { getExercisesAction } from "@/features/exercises/actions/get-exercises.action";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import {
  cancelTrainingSessionAction,
  completeTrainingSessionAction,
  getActiveTrainingSessionAction,
} from "../actions/training.actions";
import { formatElapsedSessionTime } from "../active-session-time";
import { areTargetSetsComplete, getFirstMissingTarget } from "../training-position";
import type { LiveCoachClientAction } from "@/features/coach/types/live-coach.types";
import type { TrainingSession, TrainingSet } from "../types/training.types";
import { FreeTrainingView } from "./free-training-view";
import { GuidedTrainingView, type GuidedRestState } from "./guided-training-view";
import { LiveCoachPrototype } from "./live-coach-prototype";

type ViewState =
  | { status: "loading" | "empty" | "error" }
  | { status: "ready"; session: TrainingSession };
type FinishMode = "complete" | "cancel";
type TrainingMode = "guided" | "free" | null;
type PendingNavigation = "home" | "mode";

export function ActiveTrainingContent() {
  const router = useRouter();
  const { invalidateSession } = useTrainingProfileGate();
  const [view, setView] = useState<ViewState>({ status: "loading" });
  const [requestKey, setRequestKey] = useState(0);
  const [mode, setMode] = useState<TrainingMode>(null);
  const [finishMode, setFinishMode] = useState<FinishMode | null>(null);
  const [finishPending, setFinishPending] = useState(false);
  const [finishError, setFinishError] = useState(false);
  const [isDirty, setIsDirty] = useState(false);
  const [pendingNavigation, setPendingNavigation] = useState<PendingNavigation | null>(null);
  const [sessionNotice, setSessionNotice] = useState<string | null>(null);
  const [guidedRest, setGuidedRest] = useState<GuidedRestState | null>(null);
  const [visibleExerciseSessionId, setVisibleExerciseSessionId] = useState<string | null>(null);
  const [workoutGuideIds, setWorkoutGuideIds] = useState<Record<string, string>>({});
  const [muscleGroupByExerciseId, setMuscleGroupByExerciseId] = useState<Record<string, string>>(
    {},
  );
  const [nowMs, setNowMs] = useState<number>(() => Date.now());
  const catalogRequestedRef = useRef(false);
  const dialogRef = useRef<HTMLDialogElement>(null);
  const finishPendingRef = useRef(false);
  const actionsRef = useRef<HTMLDetailsElement>(null);
  const actionsTriggerRef = useRef<HTMLElement>(null);

  useEffect(() => {
    if (view.status !== "ready") return;
    const interval = window.setInterval(() => setNowMs(Date.now()), 1000);
    return () => window.clearInterval(interval);
  }, [view.status]);

  useEffect(() => {
    function closeOnOutside(event: PointerEvent) {
      if (
        actionsRef.current?.open &&
        event.target instanceof Node &&
        !actionsRef.current.contains(event.target)
      ) {
        actionsRef.current.open = false;
      }
    }

    function closeOnEscape(event: KeyboardEvent) {
      if (event.key === "Escape" && actionsRef.current?.open) {
        actionsRef.current.open = false;
        actionsTriggerRef.current?.focus();
      }
    }

    document.addEventListener("pointerdown", closeOnOutside);
    document.addEventListener("keydown", closeOnEscape);
    return () => {
      document.removeEventListener("pointerdown", closeOnOutside);
      document.removeEventListener("keydown", closeOnEscape);
    };
  }, []);

  useEffect(() => {
    let active = true;
    void getActiveTrainingSessionAction().then(
      (result) => {
        if (!active) return;
        if (result.status === "unauthenticated") {
          invalidateSession();
          router.replace("/login");
        } else if (result.status === "success") {
          setView({ status: "ready", session: result.data });
          setVisibleExerciseSessionId(
            getFirstMissingTarget(result.data)?.exercise.id ?? result.data.ejercicios[0]?.id ?? null,
          );
        } else {
          setView({ status: result.status === "not-found" ? "empty" : "error" });
        }
      },
      () => {
        if (active) setView({ status: "error" });
      },
    );
    return () => {
      active = false;
    };
  }, [invalidateSession, requestKey, router]);

  useEffect(() => {
    if (mode === null || view.status !== "ready" || catalogRequestedRef.current) return;
    catalogRequestedRef.current = true;

    void getExercisesAction().then(
      (result) => {
        if (result.status === "unauthenticated") {
          invalidateSession();
          router.replace("/login");
        } else if (result.status === "ready") {
          const ids: Record<string, string> = {};
          const groups: Record<string, string> = {};
          for (const exercise of result.exercises) {
            if (exercise.workoutGuideId) ids[exercise.id] = exercise.workoutGuideId;
            if (exercise.grupoMuscularPrincipal) {
              groups[exercise.id] = exercise.grupoMuscularPrincipal;
            }
          }
          setWorkoutGuideIds(ids);
          setMuscleGroupByExerciseId(groups);
        }
      },
      () => {
        // Technique and muscle group metadata are optional; never interrupt training.
      },
    );
  }, [invalidateSession, mode, router, view.status]);

  useEffect(() => {
    if (!guidedRest || guidedRest.remaining === 0) return;
    const interval = window.setInterval(() => {
      setGuidedRest((current) =>
        current ? { ...current, remaining: Math.max(0, current.remaining - 1) } : null,
      );
    }, 1000);
    return () => window.clearInterval(interval);
  }, [guidedRest]);

  function reload() {
    setIsDirty(false);
    setGuidedRest(null);
    setView({ status: "loading" });
    setRequestKey((key) => key + 1);
  }

  function openFinish(requestedMode: FinishMode) {
    if (finishPendingRef.current) return;
    setFinishError(false);
    setFinishMode(requestedMode);
    dialogRef.current?.showModal();
  }

  function completeNavigation(action: PendingNavigation) {
    setPendingNavigation(null);
    setIsDirty(false);

    if (action === "home") {
      router.push("/home");
    } else {
      setGuidedRest(null);
      setMode(null);
    }
  }

  function requestNavigation(action: PendingNavigation) {
    actionsRef.current?.removeAttribute("open");

    if (isDirty) {
      setPendingNavigation(action);
      return;
    }

    completeNavigation(action);
  }

  async function finish() {
    if (view.status !== "ready" || !finishMode || finishPendingRef.current) return;
    const sessionId = view.session.id;
    const requestedFinishMode = finishMode;
    finishPendingRef.current = true;
    setFinishPending(true);
    setFinishError(false);
    try {
      const result =
        requestedFinishMode === "complete"
          ? await completeTrainingSessionAction(sessionId)
          : await cancelTrainingSessionAction(sessionId);
      if (result.status === "success") {
        dialogRef.current?.close();
        setGuidedRest(null);
        setView({ status: "empty" });
        setSessionNotice(null);
        router.replace(requestedFinishMode === "complete" ? `/history/${sessionId}` : "/home");
      } else if (result.status === "unauthenticated") {
        invalidateSession();
        router.replace("/login");
      } else if (result.status === "not-found") {
        dialogRef.current?.close();
        setSessionNotice("La sesión ya no está disponible.");
        setView({ status: "empty" });
      } else if (result.status === "conflict") {
        dialogRef.current?.close();
        setSessionNotice("La sesión ya no está en curso. Actualizamos tu entrenamiento activo.");
        reload();
      } else {
        setFinishError(true);
      }
    } catch {
      setFinishError(true);
    } finally {
      finishPendingRef.current = false;
      setFinishPending(false);
    }
  }

  function recordSet(exerciseId: string, set: TrainingSet) {
    setView((current) =>
      current.status === "ready"
        ? {
            status: "ready",
            session: {
              ...current.session,
              ejercicios: current.session.ejercicios.map((exercise) =>
                exercise.id === exerciseId
                  ? {
                      ...exercise,
                      series: [
                        ...exercise.series.filter((item) => item.numeroSerie !== set.numeroSerie),
                        set,
                      ],
                    }
                  : exercise,
              ),
            },
          }
        : current,
    );
  }

  function applyLiveCoachClientAction(
    action: LiveCoachClientAction,
    updatedSession?: TrainingSession | null,
  ): boolean {
    if (action.type === "StopRestTimer") {
      setGuidedRest(null);
      return true;
    }

    if (action.type === "StartRestTimer") {
      const currentSession = updatedSession ?? (view.status === "ready" ? view.session : null);
      const next = currentSession ? getFirstMissingTarget(currentSession) : null;
      if (!next || action.durationSeconds <= 0) return false;

      setGuidedRest((current) =>
        current && current.remaining > 0
          ? current
          : {
              next,
              remaining: action.durationSeconds,
              sourceExerciseSessionId: action.exerciseSessionId ?? next.exercise.id,
              startedAtUtc: new Date().toISOString(),
            },
      );
      return true;
    }

    if (
      action.type === "NavigateNextExercise" ||
      action.type === "NavigatePreviousExercise" ||
      action.type === "NavigateToExercise"
    ) {
      const currentSession = updatedSession ?? (view.status === "ready" ? view.session : null);
      if (!currentSession?.ejercicios.some((exercise) => exercise.id === action.exerciseSessionId))
        return false;
      setVisibleExerciseSessionId(action.exerciseSessionId);
      return true;
    }

    return false;
  }

  function synchronizeLiveCoachSession(
    updatedSession: TrainingSession,
    clientAction?: LiveCoachClientAction | null,
  ): boolean {
    const authoritativeTarget = getFirstMissingTarget(updatedSession);
    setView({ status: "ready", session: updatedSession });
    setIsDirty(false);
    setGuidedRest((current) =>
      current && authoritativeTarget ? { ...current, next: authoritativeTarget } : null,
    );

    if (!clientAction || !clientAction.type.startsWith("Navigate")) {
      setVisibleExerciseSessionId(authoritativeTarget?.exercise.id ?? null);
    }

    return clientAction ? applyLiveCoachClientAction(clientAction, updatedSession) : true;
  }

  const session = view.status === "ready" ? view.session : null;
  const elapsedLabel = session ? formatElapsedSessionTime(session.horaInicio, nowMs) : null;

  const hasIncompleteTargets = session ? !areTargetSetsComplete(session) : false;
  const targetsComplete = Boolean(session && !hasIncompleteTargets);
  const shouldShowRecoveredFinalState = targetsComplete && mode === null;
  const showTrainingActions = Boolean(
    session && (mode === "free" || (mode === "guided" && !targetsComplete)),
  );
  const showModeSelectionActions = Boolean(session && mode === null && !targetsComplete);

  return (
    <section
      aria-labelledby="training-title"
      className="mx-auto flex min-h-[calc(100dvh-2rem)] min-w-0 w-full max-w-[37.5rem] flex-col overflow-x-clip pb-2"
    >
      {/* Minimalist header: back, centered elapsed time, actions menu */}
      <header className="grid min-w-0 grid-cols-[2.75rem_minmax(0,1fr)_2.75rem] items-center gap-1 pb-1">
        <button
          aria-label="Salir y continuar después"
          className="flex size-11 items-center justify-center rounded-control-sm text-text-secondary transition-colors hover:bg-surface hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
          onClick={() => requestNavigation("home")}
          type="button"
        >
          <ChevronDown aria-hidden="true" size={19} strokeWidth={2} />
        </button>

        <div className="min-w-0 text-center">
          <h1 className="sr-only" id="training-title">
            Entrenamiento en curso
          </h1>
          <p className="font-brand text-[0.8125rem] font-normal leading-5 tracking-[0.04em] text-text-muted tabular-nums">
            {elapsedLabel ?? "Entrenamiento en curso"}
          </p>
        </div>

        {showTrainingActions || showModeSelectionActions ? (
          <details className="group relative justify-self-end" ref={actionsRef}>
            <summary
              aria-label="Acciones del entrenamiento"
              className="flex size-11 cursor-pointer list-none items-center justify-center rounded-control-sm text-text-secondary transition-colors hover:bg-surface-active hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus group-open:bg-surface-active group-open:text-text-primary [&::-webkit-details-marker]:hidden"
              ref={actionsTriggerRef}
            >
              <Ellipsis aria-hidden="true" size={20} strokeWidth={1.75} />
            </summary>
            <div className="absolute right-0 z-20 mt-1.5 w-56 max-w-[calc(100vw-2rem)] rounded-card border border-border bg-surface-elevated p-2 shadow-elevated">
              {showTrainingActions ? (
                <>
                  <button
                    className="flex min-h-12 w-full items-center gap-3 rounded-control-sm px-3 text-left text-sm font-medium text-text-primary transition-colors hover:bg-surface-active focus-visible:outline-2 focus-visible:outline-focus"
                    onClick={() => requestNavigation("mode")}
                    type="button"
                  >
                    <ArrowLeftRight
                      aria-hidden="true"
                      className="shrink-0 text-text-secondary"
                      size={17}
                      strokeWidth={1.75}
                    />
                    Cambiar modo
                  </button>
                  <button
                    className="flex min-h-12 w-full items-center gap-3 rounded-control-sm px-3 text-left text-sm font-medium text-text-primary transition-colors hover:bg-surface-active focus-visible:outline-2 focus-visible:outline-focus"
                    onClick={() => {
                      actionsRef.current?.removeAttribute("open");
                      openFinish("complete");
                    }}
                    type="button"
                  >
                    <Check
                      aria-hidden="true"
                      className="shrink-0 text-thermal-accent"
                      size={17}
                      strokeWidth={2}
                    />
                    Finalizar entrenamiento
                  </button>
                  <div className="my-1 border-t border-border/60" />
                </>
              ) : null}
              <button
                className="flex min-h-12 w-full items-center gap-3 rounded-control-sm px-3 text-left text-sm font-medium text-error transition-colors hover:bg-error/10 focus-visible:outline-2 focus-visible:outline-focus"
                onClick={() => {
                  actionsRef.current?.removeAttribute("open");
                  openFinish("cancel");
                }}
                type="button"
              >
                <X aria-hidden="true" className="shrink-0" size={17} strokeWidth={1.9} />
                Cancelar entrenamiento
              </button>
            </div>
          </details>
        ) : session ? (
          <button
            className="min-h-11 justify-self-end px-1 text-[0.75rem] font-medium text-text-secondary hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
            onClick={() => openFinish("cancel")}
            type="button"
          >
            Cancelar
          </button>
        ) : (
          <span aria-hidden="true" />
        )}
      </header>

      {sessionNotice ? (
        <p className="mt-4 text-sm text-text-secondary" role="status">
          {sessionNotice}
        </p>
      ) : null}

      {view.status === "loading" ? (
        <div className="grid min-h-48 place-items-center">
          <Spinner className="size-6 text-primary" label="Cargando entrenamiento" />
        </div>
      ) : null}

      {view.status === "empty" ? (
        <div className="mt-6 rounded-card border border-border bg-surface p-5">
          <p className="text-sm font-medium text-text-primary">
            No tenés un entrenamiento activo.
          </p>
          <Link
            className="mt-3 inline-flex min-h-11 items-center text-sm font-semibold text-thermal-accent hover:underline"
            href="/routines"
          >
            Ver mis rutinas
          </Link>
        </div>
      ) : null}

      {view.status === "error" ? (
        <div className="mt-6 rounded-card border border-border bg-surface p-5">
          <p className="text-sm font-medium text-text-primary">
            No pudimos cargar tu entrenamiento.
          </p>
          <Button className="mt-4" onClick={reload} variant="secondary">
            Reintentar
          </Button>
        </div>
      ) : null}

      {session ? (
        <>
          {shouldShowRecoveredFinalState ? (
            <GuidedTrainingView
              muscleGroupByExerciseId={muscleGroupByExerciseId}
              onDirtyChange={setIsDirty}
              onFinish={() => openFinish("complete")}
              onMissing={reload}
              onSaved={recordSet}
              onUnauthenticated={() => {
                invalidateSession();
                router.replace("/login");
              }}
              onVisibleExerciseChange={setVisibleExerciseSessionId}
              rest={guidedRest}
              session={session}
              setRest={setGuidedRest}
              visibleExerciseSessionId={visibleExerciseSessionId}
              workoutGuideIds={workoutGuideIds}
            />
          ) : mode === null ? (
            <div className="mt-6 min-w-0 max-w-full space-y-4">
              <div>
                <p className="text-[0.75rem] font-semibold uppercase tracking-[0.08em] text-thermal-accent">
                  Modo de entrenamiento
                </p>
                <h2 className="mt-1.5 font-brand text-[1.75rem] font-bold leading-tight text-text-primary">
                  ¿Cómo querés entrenar?
                </h2>
              </div>

              <div className="space-y-3">
                <button
                  aria-describedby="guided-mode-description"
                  className="group flex min-h-[5.5rem] w-full min-w-0 items-center gap-4 rounded-card border border-border bg-surface px-4 py-4 text-left transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:border-border-control hover:bg-surface-elevated/60 active:scale-[0.99] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none motion-reduce:active:scale-100"
                  onClick={() => setMode("guided")}
                  type="button"
                >
                  <span className="min-w-0 flex-1">
                    <span className="block font-brand text-xl font-bold leading-6 text-text-primary">
                      Modo guiado
                    </span>
                    <span
                      className="mt-1 block text-sm leading-5 text-text-secondary"
                      id="guided-mode-description"
                    >
                      Paso a paso, serie por serie, con descansos controlados.
                    </span>
                  </span>
                  <ChevronRight
                    aria-hidden="true"
                    className="shrink-0 text-text-secondary transition-colors group-hover:text-text-primary"
                    size={20}
                    strokeWidth={1.75}
                  />
                </button>

                <button
                  aria-describedby="free-mode-description"
                  className="group flex min-h-[5.5rem] w-full min-w-0 items-center gap-4 rounded-card border border-border bg-surface px-4 py-4 text-left transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:border-border-control hover:bg-surface-elevated/60 active:scale-[0.99] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none motion-reduce:active:scale-100"
                  onClick={() => setMode("free")}
                  type="button"
                >
                  <span className="min-w-0 flex-1">
                    <span className="block font-brand text-xl font-bold leading-6 text-text-primary">
                      Carga libre
                    </span>
                    <span
                      className="mt-1 block text-sm leading-5 text-text-secondary"
                      id="free-mode-description"
                    >
                      Registrá tus series a tu ritmo, en el orden que prefieras.
                    </span>
                  </span>
                  <ChevronRight
                    aria-hidden="true"
                    className="shrink-0 text-text-secondary transition-colors group-hover:text-text-primary"
                    size={20}
                    strokeWidth={1.75}
                  />
                </button>
              </div>
            </div>
          ) : null}

          {mode === "guided" ? (
            <GuidedTrainingView
              muscleGroupByExerciseId={muscleGroupByExerciseId}
              onDirtyChange={setIsDirty}
              onFinish={() => openFinish("complete")}
              onMissing={reload}
              onSaved={recordSet}
              onUnauthenticated={() => {
                invalidateSession();
                router.replace("/login");
              }}
              onVisibleExerciseChange={setVisibleExerciseSessionId}
              rest={guidedRest}
              session={session}
              setRest={setGuidedRest}
              visibleExerciseSessionId={visibleExerciseSessionId}
              workoutGuideIds={workoutGuideIds}
            />
          ) : null}

          {mode === "free" ? (
            <FreeTrainingView
              muscleGroupByExerciseId={muscleGroupByExerciseId}
              onDirtyChange={setIsDirty}
              onFinish={() => openFinish("complete")}
              onMissing={reload}
              onSaved={recordSet}
              onSessionUpdated={(updatedSession) => {
                setView({ status: "ready", session: updatedSession });
                setIsDirty(false);
              }}
              onUnauthenticated={() => {
                invalidateSession();
                router.replace("/login");
              }}
              onVisibleExerciseChange={setVisibleExerciseSessionId}
              session={session}
              visibleExerciseSessionId={visibleExerciseSessionId}
              workoutGuideIds={workoutGuideIds}
            />
          ) : null}

          {/* Bottom Live Coach dock composition (preserving current LiveCoachPrototype engine until 04.3) */}
          <LiveCoachPrototype
            isTrainingInputDirty={isDirty}
            onClientAction={applyLiveCoachClientAction}
            onSessionUpdated={synchronizeLiveCoachSession}
            restTimer={
              guidedRest
                ? {
                    isActive: guidedRest.remaining > 0,
                    remainingSeconds: guidedRest.remaining,
                    sourceExerciseSessionId: guidedRest.sourceExerciseSessionId,
                    startedAtUtc: guidedRest.startedAtUtc,
                  }
                : {
                    isActive: false,
                    remainingSeconds: null,
                    sourceExerciseSessionId: null,
                    startedAtUtc: null,
                  }
            }
            session={session}
            triggerVariant="dock"
            visibleExerciseSessionId={visibleExerciseSessionId}
          />
        </>
      ) : null}

      {/* Existing finish/cancel dialog preserved operational until subphase 04.4 */}
      <dialog
        aria-labelledby="finish-title"
        aria-modal="true"
        className="m-auto w-[calc(100%-2rem)] max-w-[calc(100vw-2rem)] rounded-card border border-border bg-surface-elevated p-5 text-text-primary shadow-elevated backdrop:bg-black/75 sm:max-w-sm"
        onCancel={(event) => {
          if (finishPendingRef.current) event.preventDefault();
        }}
        onClick={(event) => {
          if (event.target === event.currentTarget && !finishPendingRef.current)
            event.currentTarget.close();
        }}
        onClose={() => setFinishMode(null)}
        ref={dialogRef}
      >
        <h2 className="font-brand text-lg font-bold" id="finish-title">
          {finishMode === "cancel" ? "¿Cancelar entrenamiento?" : "¿Finalizar entrenamiento?"}
        </h2>
        <p className="mt-2 text-sm leading-6 text-text-secondary">
          {finishMode === "cancel"
            ? "La sesión se guardará como cancelada."
            : "Las series registradas quedarán guardadas en tu historial."}
        </p>
        {finishMode === "complete" && hasIncompleteTargets ? (
          <p className="mt-2 text-sm text-warning">Todavía hay series sin completar.</p>
        ) : null}
        {finishError ? (
          <p className="mt-3 text-sm text-error" role="alert">
            No pudimos actualizar el entrenamiento. Intentá nuevamente.
          </p>
        ) : null}
        <div className="mt-5 flex flex-wrap justify-end gap-2">
          <Button
            disabled={finishPending}
            onClick={() => dialogRef.current?.close()}
            variant="secondary"
          >
            Seguir entrenando
          </Button>
          <Button
            isLoading={finishPending}
            onClick={() => void finish()}
            variant={finishMode === "cancel" ? "destructive" : "primary"}
          >
            {finishMode === "cancel" ? "Cancelar sesión" : "Finalizar"}
          </Button>
        </div>
      </dialog>

      <BottomSheet
        closeLabel="Seguir entrenando"
        description="Los datos que escribiste en esta serie todavía no se guardaron."
        footer={
          <div className="flex flex-col gap-2 sm:flex-row sm:justify-end">
            <Button
              fullWidth
              onClick={() => setPendingNavigation(null)}
              size="md"
              variant="secondary"
            >
              Seguir entrenando
            </Button>
            <Button
              fullWidth
              onClick={() => pendingNavigation && completeNavigation(pendingNavigation)}
              size="md"
            >
              {pendingNavigation === "mode" ? "Descartar y cambiar" : "Descartar y salir"}
            </Button>
          </div>
        }
        onClose={() => setPendingNavigation(null)}
        open={pendingNavigation !== null}
        title="¿Descartar cambios sin guardar?"
      >
        <p className="text-sm leading-6 text-text-secondary">
          Si salís ahora, perderás los valores editados en la serie actual. Las series ya
          registradas permanecen guardadas.
        </p>
      </BottomSheet>
    </section>
  );
}
