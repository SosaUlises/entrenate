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
import { useEffect, useState, type ReactNode } from "react";
import { Alert } from "@/components/ui/alert";
import { Button, buttonClassName } from "@/components/ui/button";
import { chipClassName } from "@/components/ui/chip";
import {
  CoachEyes,
  type CoachExpression,
} from "@/components/ui/coach-eyes";
import { Skeleton } from "@/components/ui/skeleton";
import type { RoutineSummary } from "@/features/routines/types/routine.types";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import {
  formatActiveSessionStart,
  isStaleActiveSession,
} from "@/features/training/active-session-time";
import { ActiveSessionRecoveryDialog } from "@/features/training/components/active-session-recovery-dialog";
import type { TrainingSession } from "@/features/training/types/training.types";
import { cn } from "@/lib/class-names";
import { getHomeStateAction, type HomeState } from "../actions/get-home-state.action";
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

function useCompactViewportHeight(): boolean {
  const [isCompact, setIsCompact] = useState(false);

  useEffect(() => {
    if (typeof window === "undefined" || !window.matchMedia) return;
    const media = window.matchMedia("(max-height: 700px)");
    const sync = () => setIsCompact(media.matches);
    sync();
    media.addEventListener("change", sync);
    return () => media.removeEventListener("change", sync);
  }, []);

  return isCompact;
}

export function HomeContent() {
  const router = useRouter();
  const { invalidateSession } = useTrainingProfileGate();
  const isCompactHeight = useCompactViewportHeight();
  const [state, setState] = useState<HomeViewState>({ status: "loading" });
  const [requestKey, setRequestKey] = useState(0);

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

  const handleUnauthenticated = () => {
    invalidateSession();
    router.replace("/login");
  };

  const handleReload = () => {
    setState({ status: "loading" });
    setRequestKey((key) => key + 1);
  };

  if (state.status === "loading" || state.status === "unauthenticated") {
    return (
      <CoachHomeLayout
        expression="neutral"
        greeting="Cargando tu entrenamiento..."
        isCompactHeight={isCompactHeight}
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
  }

  if (state.status === "error") {
    return (
      <CoachHomeLayout
        expression="concern"
        greeting="No pude cargar tu entrenamiento."
        isCompactHeight={isCompactHeight}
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
  }

  if (state.status === "active-session") {
    return (
      <ActiveSessionHome
        isCompactHeight={isCompactHeight}
        onResolved={handleReload}
        onUnauthenticated={handleUnauthenticated}
        state={state}
      />
    );
  }

  if (state.status === "no-routines") {
    return (
      <CoachHomeLayout
        expression="neutral"
        greeting="Empecemos juntos."
        isCompactHeight={isCompactHeight}
        subtitle="Vamos a encontrar tu forma de entrenar."
        suggestions={NO_ROUTINES_COACH_SUGGESTIONS}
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
  }

  return (
    <RoutinesAvailableHome
      isCompactHeight={isCompactHeight}
      onResolved={handleReload}
      onUnauthenticated={handleUnauthenticated}
      routines={state.routines}
    />
  );
}

function ActiveSessionHome({
  isCompactHeight,
  onResolved,
  onUnauthenticated,
  state,
}: {
  isCompactHeight: boolean;
  onResolved: () => void;
  onUnauthenticated: () => void;
  state: Extract<HomeState, { status: "active-session" }>;
}) {
  const [confirmingCancellation, setConfirmingCancellation] = useState(false);

  // Precedence preserved: stale recovery takes priority over ready-to-finish and active session.
  if (isStaleActiveSession(state.horaInicio)) {
    return (
      <CoachHomeLayout
        expression="neutral"
        greeting="Tenemos algo pendiente."
        isCompactHeight={isCompactHeight}
        subtitle="Tu entrenamiento sigue guardado."
        suggestions={DEFAULT_COACH_SUGGESTIONS}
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
        isCompactHeight={isCompactHeight}
        subtitle="Completaste las series previstas."
        suggestions={DEFAULT_COACH_SUGGESTIONS}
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
          title="Objetivos completados"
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
      isCompactHeight={isCompactHeight}
      subtitle="Retomemos donde quedamos."
      suggestions={DEFAULT_COACH_SUGGESTIONS}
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
        <dl className="mt-3 grid grid-cols-2 gap-4 border-t border-border/80 pt-3">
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
        </dl>
      </CoachHomeCard>
    </CoachHomeLayout>
  );
}

function RoutinesAvailableHome({
  isCompactHeight,
  onResolved,
  onUnauthenticated,
  routines,
}: {
  isCompactHeight: boolean;
  onResolved: () => void;
  onUnauthenticated: () => void;
  routines: RoutineSummary[];
}) {
  const [pickerOpen, setPickerOpen] = useState(false);
  const [recoverySession, setRecoverySession] = useState<TrainingSession | null>(null);

  const singleRoutine = routines.length === 1 ? routines[0] : null;

  return (
    <CoachHomeLayout
      expression="neutral"
      greeting="¿Entrenamos hoy?"
      isCompactHeight={isCompactHeight}
      subtitle="Elegí cómo querés entrenar hoy."
      suggestions={DEFAULT_COACH_SUGGESTIONS}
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
  isCompactHeight,
  subtitle,
  suggestions,
}: {
  children: ReactNode;
  expression: CoachExpression;
  greeting: string;
  isCompactHeight: boolean;
  subtitle: string;
  suggestions?: readonly ToolSuggestion[];
}) {
  return (
    <div className="flex w-full flex-col gap-5 [@media(min-height:701px)]:gap-6">
      <section
        aria-labelledby="coach-home-greeting"
        className="flex flex-col items-center pt-1 text-center [@media(min-height:701px)]:pt-3"
      >
        <CoachEyes
          ambientMotion
          expression={expression}
          operationalState="available"
          size={isCompactHeight ? 112 : 128}
        />
        <h1
          className="mt-2 font-brand text-[2rem] font-bold leading-[1.16] tracking-[-0.015em] text-text-primary [@media(max-height:700px)]:text-[1.75rem]"
          id="coach-home-greeting"
        >
          {greeting}
        </h1>
        <p className="mt-2 max-w-md text-[0.9375rem] font-medium leading-6 text-text-secondary">
          {subtitle}
        </p>
      </section>

      {children}

      {suggestions && suggestions.length > 0 ? (
        <section aria-labelledby="coach-home-tools-heading" className="pt-1">
          <h2
            className="text-center text-[0.8125rem] font-semibold leading-5 text-text-muted"
            id="coach-home-tools-heading"
          >
            ¿En qué te ayudo?
          </h2>
          <div className="mt-3 flex flex-wrap justify-center gap-2">
            {suggestions.map((item) => {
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
      className="rounded-container border border-border bg-surface-elevated p-4 sm:p-5"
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
        className="mt-1.5 break-words font-brand text-[1.375rem] font-semibold leading-[1.24] text-text-primary"
        id="coach-home-card-title"
      >
        {title}
      </h2>

      {children ? <div className="mt-2">{children}</div> : null}

      <div className="mt-5 flex flex-col items-center gap-1.5">
        {primaryAction}
        {secondaryAction}
      </div>
    </section>
  );
}

function formatMetric(value: number): string {
  return String(value).padStart(2, "0");
}
