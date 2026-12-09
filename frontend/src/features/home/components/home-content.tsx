"use client";

import {
  CalendarDays,
  ClipboardList,
  Play,
  SlidersHorizontal,
  TrendingUp,
  type LucideIcon,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useMemo, useState, type ReactNode } from "react";
import { ConversationComposer } from "@/components/conversation";
import { AppShellBottomSlot } from "@/components/layout/app-shell";
import { Alert } from "@/components/ui/alert";
import { Button, buttonClassName } from "@/components/ui/button";
import { Chip, chipClassName } from "@/components/ui/chip";
import {
  CoachEyes,
  type CoachExpression,
} from "@/components/ui/coach-eyes";
import { Skeleton } from "@/components/ui/skeleton";
import { useAuthenticatedUser } from "@/features/auth/context/authenticated-user-context";
import { useGlobalCoachStarter } from "@/features/coach/global/hooks/use-global-coach-conversation";
import { GLOBAL_COACH_MAX_MESSAGE_CHARS } from "@/features/coach/global/types/global-coach.types";
import { GlobalVoiceComposerLink } from "@/features/coach/global/voice/components/global-voice-composer-link";
import type { RoutineSummary } from "@/features/routines/types/routine.types";
import { useActiveTrainingSession } from "@/features/training/context/active-training-session-context";
import { formatRestClock } from "@/features/training/rest-timer-state";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import {
  formatActiveSessionStart,
  isStaleActiveSession,
} from "@/features/training/active-session-time";
import { ActiveSessionRecoveryDialog } from "@/features/training/components/active-session-recovery-dialog";
import type { TrainingSession } from "@/features/training/types/training.types";
import { cn } from "@/lib/class-names";
import { env } from "@/lib/env";
import { getHomeStateAction, type HomeState } from "../actions/get-home-state.action";
import {
  ACTIVE_SESSION_PROMPT_SUGGESTIONS,
  NO_ROUTINES_PROMPT_SUGGESTIONS,
  ROUTINES_AVAILABLE_PROMPT_SUGGESTIONS,
  type HomeCoachPromptSuggestion,
} from "../home-coach-suggestions";
import { SessionPickerSheet } from "./session-picker-sheet";

type HomeViewState = { status: "loading" } | HomeState;

type CardEyebrowTone = "thermal" | "warning" | "success" | "error";

type ToolSuggestion = {
  href: string;
  icon: LucideIcon;
  label: string;
};

const DEFAULT_COACH_SUGGESTIONS: readonly ToolSuggestion[] = [
  { href: "/coach/routines", icon: ClipboardList, label: "Generar una rutina" },
  { href: "/coach/progress", icon: TrendingUp, label: "Analizar mi progreso" },
  { href: "/routines", icon: SlidersHorizontal, label: "Adaptar un entrenamiento" },
];

const NO_ROUTINES_COACH_SUGGESTIONS: readonly ToolSuggestion[] = [
  { href: "/coach/progress", icon: TrendingUp, label: "Analizar mi progreso" },
  { href: "/coach", icon: SlidersHorizontal, label: "Herramientas del Coach" },
];

type ViewportHeightTier = "ultra-compact" | "compact" | "standard";

function useViewportHeightTier(): ViewportHeightTier {
  const [tier, setTier] = useState<ViewportHeightTier>("standard");

  useEffect(() => {
    if (typeof window === "undefined" || !window.matchMedia) return;
    const ultraCompact = window.matchMedia("(max-height: 620px)");
    const compact = window.matchMedia("(max-height: 780px)");
    const sync = () => {
      if (ultraCompact.matches) setTier("ultra-compact");
      else if (compact.matches) setTier("compact");
      else setTier("standard");
    };
    sync();
    ultraCompact.addEventListener("change", sync);
    compact.addEventListener("change", sync);
    return () => {
      ultraCompact.removeEventListener("change", sync);
      compact.removeEventListener("change", sync);
    };
  }, []);

  return tier;
}

export function HomeContent() {
  const router = useRouter();
  const user = useAuthenticatedUser();
  const { invalidateSession } = useTrainingProfileGate();
  const heightTier = useViewportHeightTier();
  const [state, setState] = useState<HomeViewState>({ status: "loading" });
  const [requestKey, setRequestKey] = useState(0);
  const [draft, setDraft] = useState("");

  const globalCoachEnabled = env.globalCoachEnabled;
  const { isStarting, startError, startWithMessage, clearStartError } =
    useGlobalCoachStarter({ userScope: user.userId });

  useEffect(() => {
    let active = true;

    void getHomeStateAction().then(
      (result) => {
        if (!active) return;

        if (result.status === "unauthenticated") {
          invalidateSession();
          router.replace("/login");
          return;
        }

        setState(result);
      },
      () => {
        if (active) setState({ status: "error" });
      },
    );

    return () => {
      active = false;
    };
  }, [invalidateSession, requestKey, router]);

  const handleUnauthenticated = useCallback(() => {
    invalidateSession();
    router.replace("/login");
  }, [invalidateSession, router]);

  const handleReload = useCallback(() => {
    setState({ status: "loading" });
    setRequestKey((key) => key + 1);
  }, []);

  const handleStartGlobalConversation = useCallback(
    async (message: string, clearDraftOnSuccess: boolean) => {
      const result = await startWithMessage(message);
      if (result.status === "ready") {
        if (clearDraftOnSuccess) {
          setDraft("");
        }
        router.push(`/coach/c/${result.conversationId}`);
        return;
      }

      if (result.status === "unauthenticated") {
        handleUnauthenticated();
      }
    },
    [handleUnauthenticated, router, startWithMessage],
  );

  const handleComposerChange = useCallback(
    (value: string) => {
      setDraft(value);
      if (startError) {
        clearStartError();
      }
    },
    [clearStartError, startError],
  );

  const handleComposerSubmit = useCallback(() => {
    void handleStartGlobalConversation(draft, true);
  }, [draft, handleStartGlobalConversation]);

  const handleSelectPromptSuggestion = useCallback(
    (suggestion: HomeCoachPromptSuggestion) => {
      void handleStartGlobalConversation(suggestion.message, false);
    },
    [handleStartGlobalConversation],
  );

  const composerDisabled =
    state.status === "loading" || state.status === "unauthenticated";

  const bottomComposerNode = useMemo(() => {
    if (!globalCoachEnabled) return null;
    return (
      <ConversationComposer
        disabled={composerDisabled}
        errorMessage={startError}
        inputLabel="Consultale al Coach"
        isSending={isStarting}
        maxLength={GLOBAL_COACH_MAX_MESSAGE_CHARS}
        onChange={handleComposerChange}
        onSubmit={handleComposerSubmit}
        placeholder="Decime qué necesitás..."
        sendLabel="Enviar al Coach"
        trailingSlot={
          env.globalCoachVoiceEnabled ? (
            <GlobalVoiceComposerLink
              disabled={composerDisabled || isStarting}
              href="/coach/voice"
            />
          ) : undefined
        }
        value={draft}
      />
    );
  }, [
    composerDisabled,
    draft,
    globalCoachEnabled,
    handleComposerChange,
    handleComposerSubmit,
    isStarting,
    startError,
  ]);

  let content: ReactNode;

  if (state.status === "loading" || state.status === "unauthenticated") {
    content = (
      <CoachHomeLayout
        expression="neutral"
        greeting="Cargando tu entrenamiento..."
        heightTier={heightTier}
        subtitle="Verificando tu estado actual."
      >
        <div
          aria-label="Cargando estado de entrenamiento"
          className="rounded-container border border-border bg-surface-elevated p-4 sm:p-5"
          role="status"
        >
          <Skeleton className="h-4 w-32" rounded="sm" />
          <Skeleton className="mt-3 h-7 w-3/4" rounded="sm" />
          <Skeleton className="mt-2 h-4 w-1/2" rounded="sm" />
          <Skeleton className="mt-5 h-14 w-full" rounded="md" />
        </div>
      </CoachHomeLayout>
    );
  } else if (state.status === "error") {
    content = (
      <CoachHomeLayout
        expression="concern"
        greeting="No pude cargar tu entrenamiento."
        heightTier={heightTier}
        subtitle="No podemos confirmar si tenés una sesión activa. Volvé a intentar."
      >
        <CoachHomeCard
          eyebrow="Sin conexión"
          eyebrowTone="error"
          primaryAction={
            <Button fullWidth onClick={handleReload} size="lg" variant="primary">
              Reintentar
            </Button>
          }
          title="No pudimos actualizar tu estado"
        >
          <Alert variant="error">
            Revisá tu conexión e intentá nuevamente antes de iniciar un entrenamiento.
          </Alert>
        </CoachHomeCard>
      </CoachHomeLayout>
    );
  } else if (state.status === "active-session") {
    content = (
      <ActiveSessionHome
        globalCoachEnabled={globalCoachEnabled}
        heightTier={heightTier}
        isStartingConversation={isStarting}
        onResolved={handleReload}
        onSelectPromptSuggestion={handleSelectPromptSuggestion}
        onUnauthenticated={handleUnauthenticated}
        state={state}
      />
    );
  } else if (state.status === "no-routines") {
    content = (
      <CoachHomeLayout
        expression="neutral"
        greeting="Empecemos juntos."
        heightTier={heightTier}
        isStartingConversation={isStarting}
        onSelectPromptSuggestion={handleSelectPromptSuggestion}
        promptSuggestions={
          globalCoachEnabled ? NO_ROUTINES_PROMPT_SUGGESTIONS : undefined
        }
        subtitle={
          globalCoachEnabled
            ? "Estoy acá para ayudarte a entrenar mejor."
            : "Vamos a encontrar tu forma de entrenar."
        }
        toolSuggestions={
          globalCoachEnabled ? undefined : NO_ROUTINES_COACH_SUGGESTIONS
        }
      >
        <CoachHomeCard
          eyebrow="Tu punto de partida"
          primaryAction={
            <Link
              className={buttonClassName({
                fullWidth: true,
                size: "lg",
                variant: "primary",
              })}
              href="/coach/routines"
            >
              Crear mi rutina con el Coach
            </Link>
          }
          secondaryAction={
            <Link
              className="inline-flex min-h-11 items-center justify-center rounded-control-sm px-3 text-sm font-semibold text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus motion-reduce:transition-none"
              href="/routines/new"
            >
              Prefiero crearla manualmente
            </Link>
          }
          title="Creemos tu primera rutina"
        >
          <p className="text-sm leading-5 text-text-secondary">
            Armamos una planificación adaptada a tu perfil, tus días y tu equipamiento.
          </p>
        </CoachHomeCard>
      </CoachHomeLayout>
    );
  } else {
    content = (
      <RoutinesAvailableHome
        globalCoachEnabled={globalCoachEnabled}
        heightTier={heightTier}
        isStartingConversation={isStarting}
        onResolved={handleReload}
        onSelectPromptSuggestion={handleSelectPromptSuggestion}
        onUnauthenticated={handleUnauthenticated}
        routines={state.routines}
      />
    );
  }

  return (
    <>
      {content}
      {bottomComposerNode ? (
        <AppShellBottomSlot>{bottomComposerNode}</AppShellBottomSlot>
      ) : null}
    </>
  );
}

function ActiveSessionHome({
  globalCoachEnabled,
  heightTier,
  isStartingConversation,
  onResolved,
  onSelectPromptSuggestion,
  onUnauthenticated,
  state,
}: {
  globalCoachEnabled: boolean;
  heightTier: ViewportHeightTier;
  isStartingConversation: boolean;
  onResolved: () => void;
  onSelectPromptSuggestion: (suggestion: HomeCoachPromptSuggestion) => void;
  onUnauthenticated: () => void;
  state: Extract<HomeState, { status: "active-session" }>;
}) {
  const [confirmingCancellation, setConfirmingCancellation] = useState(false);
  const { restTimer, remainingSeconds } = useActiveTrainingSession();
  const activeRestTimer =
    restTimer && restTimer.sessionId === state.sessionId ? restTimer : null;
  const hasRest = Boolean(activeRestTimer);
  const isRestRunning = activeRestTimer?.status === "running" && remainingSeconds > 0;
  const isRestPaused = activeRestTimer?.status === "paused" && remainingSeconds > 0;
  const isRestCompleted = Boolean(
    activeRestTimer && (activeRestTimer.status === "completed" || remainingSeconds <= 0),
  );

  const promptSuggestions = globalCoachEnabled
    ? ACTIVE_SESSION_PROMPT_SUGGESTIONS
    : undefined;
  const toolSuggestions = globalCoachEnabled ? undefined : DEFAULT_COACH_SUGGESTIONS;

  // Precedence preserved: stale recovery takes priority over ready-to-finish and active session.
  if (isStaleActiveSession(state.horaInicio)) {
    return (
      <CoachHomeLayout
        expression="neutral"
        greeting="Tenemos algo pendiente."
        heightTier={heightTier}
        isStartingConversation={isStartingConversation}
        onSelectPromptSuggestion={onSelectPromptSuggestion}
        promptSuggestions={promptSuggestions}
        subtitle="Tu entrenamiento sigue guardado."
        toolSuggestions={toolSuggestions}
      >
        <CoachHomeCard
          eyebrow="Sesión pendiente"
          eyebrowTone="warning"
          primaryAction={
            <Link
              className={buttonClassName({
                fullWidth: true,
                size: "lg",
                variant: "primary",
              })}
              href="/training"
            >
              <Play aria-hidden="true" strokeWidth={2} />
              Continuar entrenamiento
            </Link>
          }
          secondaryAction={
            <button
              className="inline-flex min-h-11 items-center justify-center rounded-control-sm px-3 text-sm font-semibold text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:text-error focus-visible:outline-2 focus-visible:outline-focus motion-reduce:transition-none"
              onClick={() => setConfirmingCancellation(true)}
              type="button"
            >
              Cancelar sesión
            </button>
          }
          title={state.exerciseName ?? "Tu entrenamiento"}
        >
          <div className="space-y-1 text-sm leading-5 text-text-secondary">
            <p>{formatActiveSessionStart(state.horaInicio)}</p>
            <p className="font-brand font-semibold text-text-primary tabular-data">
              {state.registeredSetCount}{" "}
              {state.registeredSetCount === 1 ? "serie registrada" : "series registradas"}
            </p>
          </div>
        </CoachHomeCard>

        {confirmingCancellation ? (
          <ActiveSessionRecoveryDialog
            initialStep="cancel"
            onClose={() => setConfirmingCancellation(false)}
            onResolved={onResolved}
            onUnauthenticated={onUnauthenticated}
            session={{ id: state.sessionId, horaInicio: state.horaInicio }}
          />
        ) : null}
      </CoachHomeLayout>
    );
  }

  if (state.readyToFinish) {
    return (
      <CoachHomeLayout
        expression="joy"
        greeting="¡Gran trabajo!"
        heightTier={heightTier}
        isStartingConversation={isStartingConversation}
        onSelectPromptSuggestion={onSelectPromptSuggestion}
        promptSuggestions={promptSuggestions}
        subtitle="Completaste las series previstas."
        toolSuggestions={toolSuggestions}
      >
        <CoachHomeCard
          eyebrow="Listo para finalizar"
          eyebrowTone="success"
          primaryAction={
            <Link
              className={buttonClassName({
                fullWidth: true,
                size: "lg",
                variant: "primary",
              })}
              href="/training"
            >
              Continuar al cierre
            </Link>
          }
          secondaryAction={
            <Link
              className="inline-flex min-h-11 items-center justify-center rounded-control-sm px-3 text-sm font-semibold text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus motion-reduce:transition-none"
              href="/history"
            >
              Ver mi historial
            </Link>
          }
          title="Series completadas"
        >
          <dl className="grid grid-cols-2 gap-4 border-t border-border/80 pt-3">
            <div className="min-w-0">
              <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
                Ejercicios
              </dt>
              <dd className="mt-0.5 font-brand text-xl font-bold text-text-primary tabular-data">
                {state.exerciseCount}
              </dd>
            </div>
            <div className="min-w-0">
              <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
                Series registradas
              </dt>
              <dd className="mt-0.5 font-brand text-xl font-bold text-text-primary tabular-data">
                {state.registeredSetCount}
              </dd>
            </div>
          </dl>
        </CoachHomeCard>
      </CoachHomeLayout>
    );
  }

  return (
    <CoachHomeLayout
      expression="attention"
      greeting="Sigamos entrenando."
      heightTier={heightTier}
      isStartingConversation={isStartingConversation}
      onSelectPromptSuggestion={onSelectPromptSuggestion}
      promptSuggestions={promptSuggestions}
      subtitle="Retomemos donde quedamos."
      toolSuggestions={toolSuggestions}
    >
      <CoachHomeCard
        eyebrow="Entrenamiento en curso"
        eyebrowTone="thermal"
        primaryAction={
          <Link
            className={buttonClassName({
              fullWidth: true,
              size: "lg",
              variant: "primary",
            })}
            href="/training"
          >
            <Play aria-hidden="true" strokeWidth={2} />
            Retomar entrenamiento
          </Link>
        }
        title={state.exerciseName}
      >
        <p className="text-[0.8125rem] font-medium leading-5 text-text-muted">
          {formatActiveSessionStart(state.horaInicio)}
        </p>
        <dl
          className={
            hasRest
              ? "mt-3 grid grid-cols-3 gap-3 border-t border-border/80 pt-3"
              : "mt-3 grid grid-cols-2 gap-4 border-t border-border/80 pt-3"
          }
        >
          <div className="min-w-0">
            <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
              Ejercicio
            </dt>
            <dd className="mt-0.5 font-brand text-xl font-bold text-text-primary tabular-data">
              {formatMetric(state.exercisePosition)}{" "}
              <span className="text-base font-semibold text-text-secondary">
                / {formatMetric(state.exerciseCount)}
              </span>
            </dd>
          </div>
          <div className="min-w-0">
            <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
              Serie
            </dt>
            <dd className="mt-0.5 font-brand text-xl font-bold text-text-primary tabular-data">
              {formatMetric(state.setNumber)}{" "}
              <span className="text-base font-semibold text-text-secondary">
                / {formatMetric(state.targetSetCount)}
              </span>
            </dd>
          </div>
          {hasRest ? (
            <div className="min-w-0">
              <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
                {isRestPaused ? "En pausa" : isRestCompleted ? "Listo" : "Descanso"}
              </dt>
              <dd
                className={`mt-0.5 font-brand text-xl font-bold tabular-data ${
                  isRestRunning
                    ? "text-thermal-accent"
                    : isRestCompleted
                      ? "text-success"
                      : "text-text-secondary"
                }`}
              >
                {formatRestClock(remainingSeconds)}
              </dd>
            </div>
          ) : null}
        </dl>
      </CoachHomeCard>
    </CoachHomeLayout>
  );
}

function RoutinesAvailableHome({
  globalCoachEnabled,
  heightTier,
  isStartingConversation,
  onResolved,
  onSelectPromptSuggestion,
  onUnauthenticated,
  routines,
}: {
  globalCoachEnabled: boolean;
  heightTier: ViewportHeightTier;
  isStartingConversation: boolean;
  onResolved: () => void;
  onSelectPromptSuggestion: (suggestion: HomeCoachPromptSuggestion) => void;
  onUnauthenticated: () => void;
  routines: RoutineSummary[];
}) {
  const [pickerOpen, setPickerOpen] = useState(false);
  const [recoverySession, setRecoverySession] = useState<TrainingSession | null>(null);

  const singleRoutine = routines.length === 1 ? routines[0] : null;

  return (
    <CoachHomeLayout
      expression="neutral"
      greeting={globalCoachEnabled ? "¿Cómo entrenamos hoy?" : "¿Entrenamos hoy?"}
      heightTier={heightTier}
      isStartingConversation={isStartingConversation}
      onSelectPromptSuggestion={onSelectPromptSuggestion}
      promptSuggestions={
        globalCoachEnabled ? ROUTINES_AVAILABLE_PROMPT_SUGGESTIONS : undefined
      }
      subtitle={
        globalCoachEnabled
          ? "Estoy acá para ayudarte a entrenar mejor."
          : "Elegí cómo querés entrenar hoy."
      }
      toolSuggestions={globalCoachEnabled ? undefined : DEFAULT_COACH_SUGGESTIONS}
    >
      <CoachHomeCard
        eyebrow="Tu entrenamiento"
        primaryAction={
          <Button
            fullWidth
            onClick={() => setPickerOpen(true)}
            size="lg"
            variant="primary"
          >
            <CalendarDays aria-hidden="true" strokeWidth={2} />
            Elegir sesión
          </Button>
        }
        secondaryAction={
          <Link
            className="inline-flex min-h-11 items-center justify-center rounded-control-sm px-3 text-sm font-semibold text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus motion-reduce:transition-none"
            href="/routines"
          >
            Ver mis rutinas
          </Link>
        }
        title={singleRoutine ? singleRoutine.nombre : "Elegí tu próxima sesión"}
      >
        <p className="text-sm font-medium leading-5 text-text-secondary">
          {singleRoutine
            ? `${singleRoutine.cantidadDias} ${singleRoutine.cantidadDias === 1 ? "día" : "días"} de entrenamiento`
            : `${routines.length} rutinas disponibles`}
        </p>
      </CoachHomeCard>

      {pickerOpen ? (
        <SessionPickerSheet
          onActiveSessionFound={(session) => setRecoverySession(session)}
          onClose={() => setPickerOpen(false)}
          onUnauthenticated={onUnauthenticated}
          open
          routines={routines}
        />
      ) : null}

      {recoverySession ? (
        <ActiveSessionRecoveryDialog
          onClose={() => setRecoverySession(null)}
          onResolved={() => {
            setRecoverySession(null);
            onResolved();
          }}
          onUnauthenticated={onUnauthenticated}
          session={recoverySession}
        />
      ) : null}
    </CoachHomeLayout>
  );
}

function CoachHomeLayout({
  children,
  expression,
  greeting,
  heightTier,
  isStartingConversation = false,
  onSelectPromptSuggestion,
  promptSuggestions,
  subtitle,
  toolSuggestions,
}: {
  children: ReactNode;
  expression: CoachExpression;
  greeting: string;
  heightTier: ViewportHeightTier;
  isStartingConversation?: boolean;
  onSelectPromptSuggestion?: (suggestion: HomeCoachPromptSuggestion) => void;
  promptSuggestions?: readonly HomeCoachPromptSuggestion[];
  subtitle: string;
  toolSuggestions?: readonly ToolSuggestion[];
}) {
  const eyesSize =
    heightTier === "ultra-compact" ? 96 : heightTier === "compact" ? 112 : 128;

  return (
    <div className="flex w-full flex-col gap-3.5 [@media(min-height:760px)]:gap-4">
      <section
        aria-labelledby="coach-home-greeting"
        className="flex flex-col items-center text-center"
      >
        <CoachEyes
          ambientMotion
          expression={expression}
          operationalState="available"
          size={eyesSize}
        />
        <h1
          className="mt-1.5 text-balance font-brand text-[1.75rem] font-bold leading-[1.15] tracking-[-0.015em] text-text-primary sm:text-[1.9375rem] [@media(max-height:620px)]:text-[1.5rem]"
          id="coach-home-greeting"
        >
          {greeting}
        </h1>
        <p className="mt-1 max-w-md text-[0.9375rem] font-medium leading-[1.45] text-text-secondary">
          {subtitle}
        </p>
      </section>

      {children}

      {promptSuggestions && promptSuggestions.length > 0 && onSelectPromptSuggestion ? (
        <section aria-labelledby="coach-home-prompts-heading">
          <h2
            className="text-center text-[0.8125rem] font-semibold leading-5 text-text-muted"
            id="coach-home-prompts-heading"
          >
            Podés preguntarme
          </h2>
          <div className="mt-2 flex flex-wrap justify-center gap-2">
            {promptSuggestions.slice(0, 3).map((item) => (
              <Chip
                disabled={isStartingConversation}
                key={item.id}
                onClick={() => onSelectPromptSuggestion(item)}
                variant="suggestion"
              >
                {item.label}
              </Chip>
            ))}
          </div>
        </section>
      ) : toolSuggestions && toolSuggestions.length > 0 ? (
        <section aria-labelledby="coach-home-tools-heading">
          <h2
            className="text-center text-[0.8125rem] font-semibold leading-5 text-text-muted"
            id="coach-home-tools-heading"
          >
            ¿En qué te ayudo?
          </h2>
          <div className="mt-2 flex flex-wrap justify-center gap-2">
            {toolSuggestions.map((item) => {
              const Icon = item.icon;
              return (
                <Link
                  className={chipClassName({ variant: "suggestion" })}
                  href={item.href}
                  key={item.href}
                >
                  <Icon aria-hidden="true" className="text-text-muted" strokeWidth={1.9} />
                  <span>{item.label}</span>
                </Link>
              );
            })}
          </div>
        </section>
      ) : null}
    </div>
  );
}

const EYEBROW_TONE_CLASSES: Record<CardEyebrowTone, string> = {
  thermal: "text-thermal-accent",
  warning: "text-warning",
  success: "text-success",
  error: "text-error",
};

function CoachHomeCard({
  children,
  eyebrow,
  eyebrowTone = "thermal",
  primaryAction,
  secondaryAction,
  title,
}: {
  children?: ReactNode;
  eyebrow: string;
  eyebrowTone?: CardEyebrowTone;
  primaryAction: ReactNode;
  secondaryAction?: ReactNode;
  title: string;
}) {
  return (
    <section
      aria-labelledby="coach-home-card-title"
      className="rounded-container border border-border bg-surface-elevated p-3.5 sm:p-4"
    >
      <p
        className={cn(
          "text-[0.8125rem] font-semibold leading-5",
          EYEBROW_TONE_CLASSES[eyebrowTone],
        )}
      >
        {eyebrow}
      </p>
      <h2
        className="mt-1 break-words font-brand text-[1.25rem] font-semibold leading-[1.24] text-text-primary sm:text-[1.375rem]"
        id="coach-home-card-title"
      >
        {title}
      </h2>

      {children ? <div className="mt-1.5">{children}</div> : null}

      <div className="mt-3.5 flex flex-col items-center gap-1">
        {primaryAction}
        {secondaryAction}
      </div>
    </section>
  );
}

function formatMetric(value: number): string {
  return String(value).padStart(2, "0");
}
