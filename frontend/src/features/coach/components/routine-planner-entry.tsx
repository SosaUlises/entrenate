"use client";

import { ArrowLeft, Dumbbell, Pencil } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useState, type ReactNode } from "react";
import { Alert } from "@/components/ui/alert";
import { Button, buttonClassName } from "@/components/ui/button";
import { CoachEyes } from "@/components/ui/coach-eyes";
import { Skeleton } from "@/components/ui/skeleton";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import {
  environmentLabels,
  experienceLabels,
  objectiveLabels,
} from "@/features/training-profile/shared/training-profile-options";
import type {
  TrainingProfileEquipment,
  TrainingProfileResponse,
} from "@/features/training-profile/shared/training-profile.types";
import {
  getRoutinePlannerProfileAction,
  type GetRoutinePlannerProfileActionResult,
} from "../actions/get-routine-planner-profile.action";

type PlannerEntryState =
  | { status: "error" }
  | { status: "loading" }
  | { profile: TrainingProfileResponse; status: "ready" };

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

export function RoutinePlannerEntry() {
  const router = useRouter();
  const { invalidateSession, recordPresence } = useTrainingProfileGate();
  const isCompactHeight = useCompactViewportHeight();
  const [state, setState] = useState<PlannerEntryState>({ status: "loading" });

  const handleResult = useCallback(
    (result: GetRoutinePlannerProfileActionResult) => {
      if (result.status === "unauthenticated") {
        invalidateSession();
        router.replace("/login");
        return;
      }

      if (result.status === "missing") {
        recordPresence("missing");
        router.replace("/onboarding");
        return;
      }

      setState(result.status === "ready" ? result : { status: "error" });
    },
    [invalidateSession, recordPresence, router],
  );

  useEffect(() => {
    let active = true;

    void getRoutinePlannerProfileAction().then(
      (result) => {
        if (active) handleResult(result);
      },
      () => {
        if (active) setState({ status: "error" });
      },
    );

    return () => {
      active = false;
    };
  }, [handleResult]);

  const retry = async () => {
    setState({ status: "loading" });

    try {
      handleResult(await getRoutinePlannerProfileAction());
    } catch {
      setState({ status: "error" });
    }
  };

  return (
    <section
      aria-busy={state.status === "loading"}
      aria-labelledby="routine-planner-greeting"
      className="mx-auto w-full min-w-0 max-w-[37.5rem]"
    >
      <header className="flex items-center gap-2">
        <Link
          aria-label="Volver al Coach"
          className="-ml-2 flex size-11 shrink-0 items-center justify-center rounded-control-sm text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
          href="/home"
        >
          <ArrowLeft aria-hidden="true" size={20} strokeWidth={2} />
        </Link>
        <p className="min-w-0 truncate font-brand text-lg font-semibold leading-6 text-text-primary">
          Tu rutina
        </p>
      </header>

      <div className="mt-4 flex flex-col items-center text-center [@media(min-height:701px)]:mt-6">
        <CoachEyes
          ambientMotion
          expression={state.status === "error" ? "concern" : "neutral"}
          operationalState="available"
          size={isCompactHeight ? 112 : 128}
        />
        <h1
          className="mt-2 font-brand text-[2rem] font-bold leading-[1.16] tracking-[-0.015em] text-text-primary [@media(max-height:700px)]:text-[1.75rem]"
          id="routine-planner-greeting"
        >
          Construyamos tu rutina.
        </h1>
        <p className="mt-2 max-w-md text-[0.9375rem] font-medium leading-6 text-text-secondary">
          Voy a preparar una planificación según tus objetivos y preferencias.
        </p>
      </div>

      <div className="mt-6">
        {state.status === "loading" ? (
          <PlannerContextSkeleton />
        ) : state.status === "error" ? (
          <div className="rounded-container border border-border bg-surface-elevated p-4 sm:p-5">
            <Alert variant="error">
              No pudimos cargar tu perfil de entrenamiento. Revisá tu conexión e intentá nuevamente.
            </Alert>
            <Button
              className="mt-4"
              fullWidth
              onClick={() => void retry()}
              size="lg"
              variant="secondary"
            >
              Reintentar
            </Button>
          </div>
        ) : (
          <PlannerContext profile={state.profile} />
        )}
      </div>
    </section>
  );
}

function PlannerContext({ profile }: { profile: TrainingProfileResponse }) {
  return (
    <div className="space-y-5">
      <section
        aria-labelledby="planner-context-title"
        className="rounded-container border border-border bg-surface-elevated p-4 sm:p-5"
      >
        <div className="flex items-center justify-between gap-3">
          <h2
            className="font-brand text-[1.125rem] font-semibold leading-6 text-text-primary"
            id="planner-context-title"
          >
            Tu perfil de entrenamiento
          </h2>
          <Link
            className="-mr-2 inline-flex min-h-11 shrink-0 items-center gap-1.5 rounded-control-sm px-2.5 text-[0.8125rem] font-semibold text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-active hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
            href="/profile"
          >
            <Pencil aria-hidden="true" size={14} strokeWidth={2} />
            Editar mi perfil
          </Link>
        </div>

        <dl className="mt-3 divide-y divide-border/70 border-t border-border/70">
          <ContextRow label="Objetivo" value={objectiveLabels[profile.objetivo]} />
          <ContextRow
            label="Nivel de experiencia"
            value={experienceLabels[profile.nivelExperiencia]}
          />
          <ContextRow
            label="Frecuencia semanal"
            value={`${profile.diasEntrenamientoPorSemana} ${profile.diasEntrenamientoPorSemana === 1 ? "día" : "días"} por semana`}
          />
          <ContextRow
            label="Duración de sesión"
            value={`${profile.duracionSesionMinutos} min`}
          />
          <ContextRow
            label="Entorno"
            value={environmentLabels[profile.entornoEntrenamiento]}
          />
          <ContextRow
            label="Equipamiento"
            value={<EquipmentValue equipment={profile.equipamientos} />}
          />
        </dl>
      </section>

      <div className="flex flex-col items-center gap-2.5">
        <Link
          className={buttonClassName({
            fullWidth: true,
            size: "lg",
            variant: "primary",
          })}
          href="/coach/routines/proposal"
        >
          <Dumbbell aria-hidden="true" strokeWidth={2} />
          Preparar mi rutina
        </Link>
        <p className="text-center text-[0.8125rem] leading-5 text-text-muted">
          Vamos a revisar la propuesta antes de guardarla.
        </p>
      </div>
    </div>
  );
}

function ContextRow({ label, value }: { label: string; value: ReactNode }) {
  return (
    <div className="grid min-h-12 grid-cols-[minmax(7.5rem,0.85fr)_minmax(0,1.15fr)] items-center gap-4 py-2.5">
      <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
        {label}
      </dt>
      <dd className="min-w-0 break-words text-right text-sm font-semibold leading-5 text-text-primary tabular-data">
        {value}
      </dd>
    </div>
  );
}

function PlannerContextSkeleton() {
  return (
    <div
      aria-label="Cargando perfil de entrenamiento"
      className="space-y-5"
      role="status"
    >
      <div className="rounded-container border border-border bg-surface-elevated p-4 sm:p-5">
        <Skeleton className="h-5 w-48" rounded="sm" />
        <div className="mt-4 space-y-3 border-t border-border/70 pt-3">
          {[0, 1, 2, 3, 4, 5].map((item) => (
            <div className="flex items-center justify-between gap-4 py-1" key={item}>
              <Skeleton className="h-4 w-28" rounded="sm" />
              <Skeleton className="h-4 w-32" rounded="sm" />
            </div>
          ))}
        </div>
      </div>
      <Skeleton className="h-14 w-full" rounded="md" />
    </div>
  );
}

function EquipmentValue({
  equipment,
}: {
  equipment: TrainingProfileEquipment[];
}) {
  if (equipment.length === 0) return <>Sin equipamiento declarado</>;

  const visibleNames = equipment.slice(0, 3).map((item) => item.nombre);
  const remainingCount = equipment.length - visibleNames.length;

  return (
    <span className="inline-flex flex-wrap justify-end gap-x-1">
      <span>{visibleNames.join(", ")}</span>
      {remainingCount > 0 ? (
        <span className="font-medium text-text-muted">+{remainingCount}</span>
      ) : null}
    </span>
  );
}
