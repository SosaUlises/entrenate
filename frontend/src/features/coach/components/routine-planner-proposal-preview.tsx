"use client";

import {
  AlertTriangle,
  ArrowLeft,
  CheckCircle2,
  ChevronDown,
  Clock,
  RefreshCw,
  XCircle,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useRef, useState } from "react";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { CoachEyes } from "@/components/ui/coach-eyes";
import { Spinner } from "@/components/ui/spinner";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import { cn } from "@/lib/class-names";
import {
  generateRoutinePlannerProposalAction,
  type GenerateRoutinePlannerProposalActionResult,
} from "../actions/generate-routine-planner-proposal.action";
import type {
  RoutinePlannerDayOrigin,
  RoutinePlannerPrescriptionDiagnosticCode,
  RoutinePlannerProposalDay,
  RoutinePlannerProposalResponse,
  RoutinePlannerScheduledDay,
  RoutinePlannerSelectionDiagnosticCode,
  RoutinePlannerSessionFocus,
  RoutinePlannerSessionVariant,
  RoutineProposalFeasibility,
} from "../types/routine-planner.types";
import { RoutinePlannerConfirmationSheet } from "./routine-planner-confirmation-sheet";
import { RoutinePlannerConversationSheet } from "./routine-planner-conversation-sheet";

const GENERATED_ROUTINE_NAME = "Rutina Entrenate Coach";

type ProposalState =
  | { status: "error" }
  | { status: "loading" }
  | { proposal: RoutinePlannerProposalResponse; status: "ready" };

const feasibilityMeta: Record<
  RoutineProposalFeasibility,
  {
    badgeClassName: string;
    icon: typeof CheckCircle2;
    label: string;
    subtitle: string;
    title: string;
  }
> = {
  Feasible: {
    badgeClassName: "text-success",
    icon: CheckCircle2,
    label: "Propuesta factible",
    subtitle: "Revisá los días, los ejercicios y consultame cualquier duda antes de guardarla.",
    title: "Tu propuesta está lista.",
  },
  FeasibleWithWarnings: {
    badgeClassName: "text-warning",
    icon: AlertTriangle,
    label: "Factible con observaciones",
    subtitle: "Armé una propuesta válida con algunos ajustes para respetar tu disponibilidad.",
    title: "Tu propuesta está lista.",
  },
  NotFeasible: {
    badgeClassName: "text-error",
    icon: XCircle,
    label: "No confirmable",
    subtitle: "Con las restricciones actuales no se pudo completar una rutina válida.",
    title: "Necesitamos ajustar tu perfil.",
  },
};

const focusLabels: Record<RoutinePlannerSessionFocus, string> = {
  CoreCalves: "Core y gemelos",
  FullBody: "Full body",
  Legs: "Piernas",
  Lower: "Tren inferior",
  Pull: "Tracción",
  Push: "Empuje",
  Upper: "Tren superior",
};

const variantLabels: Record<RoutinePlannerSessionVariant, string> = {
  A: "Variante A",
  B: "Variante B",
  C: "Variante C",
  None: "",
};

const originLabels: Record<RoutinePlannerDayOrigin, string> = {
  Derived: "Sugerido",
  Preferred: "Preferido",
};

const weekDays: ReadonlyArray<{
  label: string;
  shortLabel: string;
  value: RoutinePlannerScheduledDay;
}> = [
  { label: "Lunes", shortLabel: "Lun", value: "Lunes" },
  { label: "Martes", shortLabel: "Mar", value: "Martes" },
  { label: "Miércoles", shortLabel: "Mié", value: "Miercoles" },
  { label: "Jueves", shortLabel: "Jue", value: "Jueves" },
  { label: "Viernes", shortLabel: "Vie", value: "Viernes" },
  { label: "Sábado", shortLabel: "Sáb", value: "Sabado" },
  { label: "Domingo", shortLabel: "Dom", value: "Domingo" },
];

export function RoutinePlannerProposalPreview() {
  const router = useRouter();
  const { invalidateSession } = useTrainingProfileGate();
  const [state, setState] = useState<ProposalState>({ status: "loading" });
  const requestEpochRef = useRef(0);
  const requestInFlightRef = useRef(false);

  const handleResult = useCallback(
    (result: GenerateRoutinePlannerProposalActionResult, epoch: number) => {
      if (epoch !== requestEpochRef.current) return;

      if (result.status === "unauthenticated") {
        invalidateSession();
        router.replace("/login");
        return;
      }

      setState(result.status === "ready" ? result : { status: "error" });
    },
    [invalidateSession, router],
  );

  const generateProposal = useCallback(async () => {
    if (requestInFlightRef.current) return;

    const epoch = ++requestEpochRef.current;
    requestInFlightRef.current = true;
    setState({ status: "loading" });

    try {
      const result = await generateRoutinePlannerProposalAction();
      handleResult(result, epoch);
    } catch {
      if (epoch === requestEpochRef.current) {
        setState({ status: "error" });
      }
    } finally {
      if (epoch === requestEpochRef.current) {
        requestInFlightRef.current = false;
      }
    }
  }, [handleResult]);

  useEffect(() => {
    const epoch = ++requestEpochRef.current;
    requestInFlightRef.current = true;

    void generateRoutinePlannerProposalAction()
      .then(
        (result) => handleResult(result, epoch),
        () => {
          if (epoch === requestEpochRef.current) {
            setState({ status: "error" });
          }
        },
      )
      .finally(() => {
        if (epoch === requestEpochRef.current) {
          requestInFlightRef.current = false;
        }
      });

    return () => {
      // Discards late responses locally on unmount without cancelling remote execution.
      requestEpochRef.current += 1;
      requestInFlightRef.current = false;
    };
  }, [handleResult]);

  return (
    <section
      aria-busy={state.status === "loading"}
      aria-labelledby="routine-proposal-title"
      className="mx-auto w-full min-w-0 max-w-[37.5rem]"
    >
      <header className="flex items-center justify-between gap-3">
        <div className="flex min-w-0 items-center gap-2">
          <Link
            aria-label="Volver al planificador de rutinas"
            className="-ml-2 flex size-11 shrink-0 items-center justify-center rounded-control-sm text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
            href="/coach/routines"
          >
            <ArrowLeft aria-hidden="true" size={20} strokeWidth={2} />
          </Link>
          <p className="min-w-0 truncate font-brand text-lg font-semibold leading-6 text-text-primary">
            Propuesta de rutina
          </p>
        </div>

        {state.status === "ready" ? (
          <button
            aria-label="Regenerar propuesta"
            className="-mr-2 flex size-11 shrink-0 items-center justify-center rounded-control-sm text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
            onClick={() => void generateProposal()}
            title="Regenerar propuesta"
            type="button"
          >
            <RefreshCw aria-hidden="true" size={18} strokeWidth={2} />
          </button>
        ) : null}
      </header>

      {state.status === "loading" ? (
        <ProposalGeneratingState />
      ) : state.status === "error" ? (
        <ProposalErrorState onRetry={() => void generateProposal()} />
      ) : (
        <ProposalContent
          onRegenerate={generateProposal}
          proposal={state.proposal}
        />
      )}
    </section>
  );
}

function ProposalGeneratingState() {
  return (
    <div
      aria-live="polite"
      className="mt-10 flex flex-col items-center px-2 py-8 text-center"
      role="status"
    >
      <CoachEyes
        ambientMotion={false}
        expression="concentration"
        operationalState="processing"
        size={96}
      />
      <h1
        className="mt-4 font-brand text-[1.75rem] font-semibold leading-[1.2] text-text-primary"
        id="routine-proposal-title"
      >
        Preparando tu rutina...
      </h1>
      <p className="mt-2 max-w-sm text-[0.9375rem] leading-6 text-text-secondary">
        Armamos la distribución semanal, los ejercicios y las series según tu perfil actual.
      </p>
      <div className="mt-6 flex items-center gap-2.5 text-sm font-medium text-text-muted">
        <Spinner className="size-4 text-primary" label="Generando propuesta de rutina" />
        <span>Calculando propuesta</span>
      </div>
    </div>
  );
}

function ProposalErrorState({ onRetry }: { onRetry: () => void }) {
  return (
    <div className="mt-8 flex flex-col items-center text-center">
      <CoachEyes
        ambientMotion
        expression="concern"
        operationalState="available"
        size={76}
      />
      <h1
        className="mt-3 font-brand text-[1.75rem] font-semibold leading-[1.2] text-text-primary"
        id="routine-proposal-title"
      >
        No pudimos generar tu propuesta
      </h1>
      <div className="mt-5 w-full rounded-container border border-border bg-surface-elevated p-4 text-left sm:p-5">
        <Alert variant="error">
          Revisá tu conexión e intentá nuevamente. Tu perfil de entrenamiento no fue modificado.
        </Alert>
        <Button
          className="mt-4"
          fullWidth
          onClick={onRetry}
          size="lg"
          variant="primary"
        >
          <RefreshCw aria-hidden="true" strokeWidth={2} />
          Reintentar
        </Button>
      </div>
    </div>
  );
}

/**
 * Pure presentational Routine Planner proposal detail (summary card, diagnostics,
 * expandable weekly days and weekly effective muscle volume).
 * Contains ZERO generation or confirmation actions so both specialized Routine Planner
 * and Global Coach Proposal Experience share the exact same visual presentation safely.
 */
export function RoutinePlannerProposalBody({
  proposal,
}: {
  proposal: RoutinePlannerProposalResponse;
}) {
  const meta = feasibilityMeta[proposal.feasibility];
  const FeasibilityIcon = meta.icon;
  const isNotFeasible = proposal.feasibility === "NotFeasible";

  const totalDays = proposal.days.length;
  const totalExerciseOccurrences = proposal.days.reduce(
    (sum, day) => sum + day.exercises.length,
    0,
  );
  const uniqueExerciseCount = new Set(
    proposal.days.flatMap((day) => day.exercises.map((item) => item.exerciseId)),
  ).size;
  const totalPlannedSets = proposal.days.reduce(
    (sum, day) =>
      sum + day.exercises.reduce((daySum, exercise) => daySum + exercise.sets, 0),
    0,
  );
  const estimatedDurationRange = formatDurationRange(
    proposal.days.map((day) => day.estimatedDurationSeconds),
  );
  const structure = proposal.days.length
    ? proposal.days.map(formatSessionIdentity).join(" · ")
    : "Sin estructura disponible";
  const observations = buildProposalObservations(proposal);

  return (
    <>
      {/* Protagonist summary card */}
      <section
        aria-labelledby="proposal-summary-heading"
        className="rounded-container border border-border bg-surface-elevated p-4 sm:p-5"
      >
        <div className="flex flex-wrap items-center justify-between gap-2">
          <span
            className={cn(
              "inline-flex items-center gap-1.5 text-[0.8125rem] font-semibold leading-5",
              meta.badgeClassName,
            )}
          >
            <FeasibilityIcon aria-hidden="true" size={16} strokeWidth={2.2} />
            {meta.label}
          </span>
          {proposal.days.length > 0 ? (
            <span className="inline-flex items-center gap-1 text-[0.8125rem] font-medium leading-5 text-text-muted tabular-data">
              <Clock aria-hidden="true" size={14} strokeWidth={2} />
              ~{estimatedDurationRange} est./sesión
            </span>
          ) : null}
        </div>

        <h2
          className="mt-2 font-brand text-[1.375rem] font-semibold leading-[1.24] text-text-primary"
          id="proposal-summary-heading"
        >
          {GENERATED_ROUTINE_NAME}
        </h2>
        <p className="mt-1 break-words text-sm leading-5 text-text-secondary">
          {structure}
        </p>

        <dl className="mt-4 grid grid-cols-3 gap-3 border-t border-border/70 pt-4">
          <div className="min-w-0">
            <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
              Días
            </dt>
            <dd className="mt-0.5 font-brand text-xl font-bold leading-7 text-text-primary tabular-data">
              {totalDays}
            </dd>
          </div>
          <div className="min-w-0">
            <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
              Ejercicios
            </dt>
            <dd className="mt-0.5 font-brand text-xl font-bold leading-7 text-text-primary tabular-data">
              {totalExerciseOccurrences}
            </dd>
            {uniqueExerciseCount > 0 &&
            uniqueExerciseCount !== totalExerciseOccurrences ? (
              <p className="text-[0.75rem] leading-4 text-text-muted tabular-data">
                {uniqueExerciseCount} únicos
              </p>
            ) : null}
          </div>
          <div className="min-w-0">
            <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
              Series
            </dt>
            <dd className="mt-0.5 font-brand text-xl font-bold leading-7 text-text-primary tabular-data">
              {totalPlannedSets}
            </dd>
          </div>
        </dl>
      </section>

      {/* Diagnostics — never hidden inside collapsed disclosures */}
      {observations.length > 0 ? (
        <Alert
          title={isNotFeasible ? "Qué limita esta propuesta" : "Observaciones del planificador"}
          variant={isNotFeasible ? "error" : "warning"}
        >
          <ul className="mt-1.5 list-disc space-y-1 pl-4">
            {observations.map((observation, index) => (
              <li key={`${observation}-${index}`}>{observation}</li>
            ))}
          </ul>
        </Alert>
      ) : null}

      {/* Expandable weekly distribution */}
      <SessionList days={proposal.days} />

      {/* Expandable weekly effective muscle volume */}
      {proposal.weeklyVolumes.length > 0 ? (
        <WeeklyVolumeSection volumes={proposal.weeklyVolumes} />
      ) : null}
    </>
  );
}

function ProposalContent({
  onRegenerate,
  proposal,
}: {
  onRegenerate: () => Promise<void>;
  proposal: RoutinePlannerProposalResponse;
}) {
  const meta = feasibilityMeta[proposal.feasibility];
  const isNotFeasible = proposal.feasibility === "NotFeasible";

  return (
    <div className="mt-5 space-y-6">
      <div className="flex flex-col items-center text-center">
        <CoachEyes
          ambientMotion
          expression={isNotFeasible ? "concern" : "neutral"}
          operationalState="available"
          size={40}
        />
        <h1
          className="mt-2 font-brand text-[1.75rem] font-semibold leading-[1.2] text-text-primary"
          id="routine-proposal-title"
        >
          {meta.title}
        </h1>
        <p className="mt-1.5 max-w-md text-[0.9375rem] leading-6 text-text-secondary">
          {meta.subtitle}
        </p>
      </div>

      <RoutinePlannerProposalBody proposal={proposal} />

      {/* Primary and secondary actions */}
      <div className="space-y-3 border-t border-border/70 pt-5 pb-2">
        <RoutinePlannerConfirmationSheet
          onRegenerate={onRegenerate}
          proposal={proposal}
        />
        <RoutinePlannerConversationSheet
          onRegenerate={onRegenerate}
          proposal={proposal}
        />
        {!isNotFeasible ? (
          <p className="text-center text-[0.8125rem] leading-5 text-text-muted">
            Todavía no se guardaron cambios.
          </p>
        ) : null}
      </div>
    </div>
  );
}

function SessionList({ days }: { days: RoutinePlannerProposalDay[] }) {
  return (
    <section aria-labelledby="proposal-sessions-title" className="space-y-3">
      <h2
        className="font-brand text-[1.125rem] font-semibold leading-6 text-text-primary"
        id="proposal-sessions-title"
      >
        Distribución semanal
      </h2>

      {days.length === 0 ? (
        <p className="rounded-card border border-border bg-surface-elevated p-4 text-sm leading-6 text-text-secondary">
          La propuesta no incluye sesiones.
        </p>
      ) : (
        <div className="space-y-2.5">
          {days.map((day, index) => (
            <SessionDisclosure
              day={day}
              defaultOpen={index === 0}
              key={day.order}
            />
          ))}
        </div>
      )}
    </section>
  );
}

function SessionDisclosure({
  day,
  defaultOpen,
}: {
  day: RoutinePlannerProposalDay;
  defaultOpen: boolean;
}) {
  const dayLabel = formatDayName(day.scheduledDay);

  return (
    <details
      className="group rounded-card border border-border bg-surface-elevated"
      open={defaultOpen || undefined}
    >
      <summary className="flex min-h-[4.5rem] cursor-pointer list-none items-center gap-3 rounded-card px-4 py-3.5 transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive/60 focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-focus motion-reduce:transition-none [&::-webkit-details-marker]:hidden">
        <span className="min-w-0 flex-1">
          <span className="flex flex-wrap items-center gap-x-2 gap-y-0.5">
            <span className="font-brand text-[1.0625rem] font-semibold leading-6 text-text-primary">
              {formatSessionIdentity(day)}
            </span>
          </span>
          <span className="mt-0.5 flex flex-wrap items-center gap-x-2 gap-y-0.5 text-[0.8125rem] leading-5 text-text-secondary">
            {dayLabel ? (
              <span>
                {dayLabel} · {originLabels[day.dayOrigin]}
              </span>
            ) : null}
            <span className="text-text-muted tabular-data">
              {day.exercises.length}{" "}
              {day.exercises.length === 1 ? "ejercicio" : "ejercicios"} · ~
              {formatDuration(day.estimatedDurationSeconds)} est.
            </span>
          </span>
        </span>
        <ChevronDown
          aria-hidden="true"
          className="shrink-0 text-text-muted transition-transform duration-[var(--motion-standard)] ease-[var(--ease-precise)] group-open:rotate-180 motion-reduce:transition-none"
          size={18}
        />
      </summary>

      <div className="border-t border-border/70 px-4 py-2">
        {day.exercises.length === 0 ? (
          <p className="py-3 text-sm leading-6 text-text-secondary">
            No hay ejercicios asignados a esta sesión.
          </p>
        ) : (
          <ol className="divide-y divide-border/60">
            {day.exercises.map((exercise) => (
              <li
                className="flex items-start gap-3 py-3.5"
                key={`${day.order}-${exercise.order}-${exercise.exerciseId}`}
              >
                <span className="mt-0.5 w-6 shrink-0 font-brand text-[0.8125rem] font-semibold leading-5 text-text-muted tabular-data">
                  {String(exercise.order).padStart(2, "0")}
                </span>
                <div className="min-w-0 flex-1">
                  <p className="break-words text-[0.9375rem] font-semibold leading-5 text-text-primary">
                    {exercise.name}
                  </p>
                  <p className="mt-1 font-brand text-[0.9375rem] font-semibold leading-5 text-text-primary tabular-data">
                    {formatSets(exercise.sets)} × {formatRange(exercise.minReps, exercise.maxReps)} reps
                  </p>
                  <p className="mt-0.5 text-[0.8125rem] leading-5 text-text-muted tabular-data">
                    RIR {formatRange(exercise.minRir, exercise.maxRir)} · Descanso{" "}
                    {formatRest(exercise.restSeconds)}
                  </p>
                </div>
              </li>
            ))}
          </ol>
        )}
      </div>
    </details>
  );
}

function WeeklyVolumeSection({
  volumes,
}: {
  volumes: RoutinePlannerProposalResponse["weeklyVolumes"];
}) {
  const sorted = [...volumes].sort(
    (first, second) => second.effectiveSets - first.effectiveSets,
  );
  const maxSets = Math.max(...sorted.map((item) => item.effectiveSets), 1);

  return (
    <details className="group rounded-card border border-border bg-surface-elevated">
      <summary className="flex min-h-14 cursor-pointer list-none items-center justify-between gap-3 rounded-card px-4 py-3.5 transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive/60 focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-focus motion-reduce:transition-none [&::-webkit-details-marker]:hidden">
        <span className="min-w-0">
          <span className="block font-brand text-[1.0625rem] font-semibold leading-6 text-text-primary">
            Volumen muscular semanal
          </span>
          <span className="block text-[0.8125rem] leading-5 text-text-muted">
            Series efectivas por grupo muscular ({sorted.length})
          </span>
        </span>
        <ChevronDown
          aria-hidden="true"
          className="shrink-0 text-text-muted transition-transform duration-[var(--motion-standard)] ease-[var(--ease-precise)] group-open:rotate-180 motion-reduce:transition-none"
          size={18}
        />
      </summary>

      <div className="border-t border-border/70 px-4 py-4">
        <p className="mb-3 text-[0.8125rem] leading-5 text-text-muted">
          Comparación relativa entre los grupos musculares de esta propuesta.
        </p>
        <ul className="space-y-3">
          {sorted.map((item) => {
            const widthPercent = Math.max(
              0,
              Math.min(100, (item.effectiveSets / maxSets) * 100),
            );

            return (
              <li className="space-y-1.5" key={item.muscleGroup}>
                <div className="flex items-baseline justify-between gap-3 text-sm">
                  <span className="min-w-0 break-words font-medium text-text-primary">
                    {item.muscleGroup}
                  </span>
                  <span className="shrink-0 font-brand text-[0.875rem] font-semibold text-text-secondary tabular-data">
                    {formatVolumeValue(item.effectiveSets)} series efectivas
                  </span>
                </div>
                <div
                  aria-hidden="true"
                  className="h-1.5 w-full overflow-hidden rounded-full bg-surface-active"
                >
                  <div
                    className="h-full rounded-full bg-text-muted"
                    style={{ width: `${widthPercent}%` }}
                  />
                </div>
              </li>
            );
          })}
        </ul>
      </div>
    </details>
  );
}

function formatSessionIdentity(day: RoutinePlannerProposalDay): string {
  const variant = variantLabels[day.variant];
  return variant
    ? `${focusLabels[day.focus]} · ${variant}`
    : focusLabels[day.focus];
}

function formatDayName(day: RoutinePlannerScheduledDay): string {
  return weekDays.find((item) => item.value === day)?.label ?? day;
}

function formatDurationRange(durations: number[]): string {
  if (durations.length === 0) return "—";

  const minimum = Math.min(...durations);
  const maximum = Math.max(...durations);

  return minimum === maximum
    ? formatDuration(minimum)
    : `${formatDuration(minimum)}–${formatDuration(maximum)}`;
}

function formatDuration(totalSeconds: number): string {
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;

  if (minutes === 0) return `${seconds} s`;
  if (seconds === 0) return `${minutes} min`;
  return `${minutes} min ${seconds} s`;
}

function formatRest(restSeconds: number): string {
  if (restSeconds < 60) return `${restSeconds} s`;
  const minutes = Math.floor(restSeconds / 60);
  const seconds = restSeconds % 60;
  return seconds === 0 ? `${minutes} min` : `${minutes} min ${seconds} s`;
}

function formatSets(sets: number): string {
  return `${sets} ${sets === 1 ? "serie" : "series"}`;
}

function formatRange(minimum: number, maximum: number): string {
  return minimum === maximum ? String(minimum) : `${minimum}–${maximum}`;
}

function formatVolumeValue(value: number): string {
  return new Intl.NumberFormat("es-AR", {
    maximumFractionDigits: 1,
    minimumFractionDigits: 0,
  }).format(value);
}

function buildProposalObservations(
  proposal: RoutinePlannerProposalResponse,
): string[] {
  const observations = [
    ...proposal.selectionDiagnostics.map((diagnostic) =>
      describeSelectionDiagnostic(diagnostic.code),
    ),
    ...proposal.prescriptionDiagnostics.map((diagnostic) =>
      describePrescriptionDiagnostic(diagnostic.code),
    ),
  ];
  const uniqueObservations = [...new Set(observations)];

  if (uniqueObservations.length > 0) return uniqueObservations;

  if (proposal.feasibility === "FeasibleWithWarnings") {
    return [
      "La propuesta es factible, pero incluye observaciones para revisar antes de confirmarla.",
    ];
  }

  if (proposal.feasibility === "NotFeasible") {
    return [
      "No se pudo construir una rutina utilizable con las restricciones actuales.",
    ];
  }

  return [];
}

function describeSelectionDiagnostic(
  code: RoutinePlannerSelectionDiagnosticCode,
): string {
  switch (code) {
    case "MissingRequiredExercise":
      return "No se encontró una opción compatible para cubrir todos los movimientos necesarios.";
    case "MissingOptionalExercise":
      return "No se encontró una opción compatible para uno de los complementos opcionales.";
    case "ExerciseReusedAcrossVariants":
      return "Se reutilizó un ejercicio entre sesiones porque no había una alternativa compatible equivalente.";
    default:
      return "La propuesta incluye una observación adicional del planificador.";
  }
}

function describePrescriptionDiagnostic(
  code: RoutinePlannerPrescriptionDiagnosticCode,
): string {
  switch (code) {
    case "SelectionNotFeasible":
      return "La selección no cubre todos los ejercicios necesarios para completar la rutina.";
    case "WeeklyVolumeTargetUnreachable":
      return "No se pudo alcanzar todo el volumen semanal previsto con las restricciones actuales.";
    case "OptionalExerciseRemovedForDuration":
      return "Se retiraron complementos opcionales para respetar el tiempo disponible.";
    case "ExerciseSetsReducedForDuration":
      return "Se redujeron algunas series para ajustar las sesiones al tiempo disponible.";
    case "SessionDurationExceeded":
      return "Al menos una sesión supera la duración objetivo incluso después de los ajustes.";
    default:
      return "La propuesta incluye una observación adicional del planificador.";
  }
}
