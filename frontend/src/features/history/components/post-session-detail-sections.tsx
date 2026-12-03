"use client";

import {
  BarChart3,
  ChevronDown,
  Dumbbell,
  ListChecks,
  SlidersHorizontal,
} from "lucide-react";
import { type ReactNode, useId, useState } from "react";
import type {
  PostSessionAdaptation,
  PostSessionBestSet,
  PostSessionExerciseSummary,
} from "@/features/coach/types/live-coach.types";
import type { TrainingSessionExercise } from "@/features/training/types/training.types";

export type ExerciseEvaluationCoverage = {
  effortAssessedSets: number;
  repAssessedSets: number;
};

export type SessionEvaluationCoverage = {
  byExerciseSessionId: Record<string, ExerciseEvaluationCoverage>;
  totalEffortAssessedSets: number;
  totalRepAssessedSets: number;
};

export function computeSessionEvaluationCoverage(
  exercises: TrainingSessionExercise[],
): SessionEvaluationCoverage {
  const byExerciseSessionId: Record<string, ExerciseEvaluationCoverage> = {};
  let totalRepAssessedSets = 0;
  let totalEffortAssessedSets = 0;

  for (const exercise of exercises) {
    if (exercise.omitido) {
      byExerciseSessionId[exercise.id] = {
        effortAssessedSets: 0,
        repAssessedSets: 0,
      };
      continue;
    }

    const latestBySetNumber = new Map<number, (typeof exercise.series)[number]>();
    for (const set of exercise.series) {
      if (!set.completada) continue;
      const existing = latestBySetNumber.get(set.numeroSerie);
      if (
        !existing ||
        new Date(set.fechaHoraRegistro).getTime() >=
          new Date(existing.fechaHoraRegistro).getTime()
      ) {
        latestBySetNumber.set(set.numeroSerie, set);
      }
    }

    let repAssessedSets = 0;
    let effortAssessedSets = 0;

    for (const set of latestBySetNumber.values()) {
      const isPlanned =
        set.numeroSerie >= 1 && set.numeroSerie <= exercise.seriesObjetivo;
      const repMin =
        set.repeticionesObjetivoMinimas ??
        (isPlanned ? exercise.repeticionesMinimasObjetivo : null);
      const rirMin =
        set.rirObjetivoMinimo ??
        (isPlanned ? exercise.rirObjetivoMinimo : null);

      if (repMin !== null && repMin !== undefined) {
        repAssessedSets += 1;
      }
      if (rirMin !== null && rirMin !== undefined && set.rir !== null) {
        effortAssessedSets += 1;
      }
    }

    byExerciseSessionId[exercise.id] = {
      effortAssessedSets,
      repAssessedSets,
    };
    totalRepAssessedSets += repAssessedSets;
    totalEffortAssessedSets += effortAssessedSets;
  }

  return {
    byExerciseSessionId,
    totalEffortAssessedSets,
    totalRepAssessedSets,
  };
}

type CollapsibleDetailRowProps = {
  children: ReactNode;
  icon: ReactNode;
  metadata: string;
  title: string;
};

export function CollapsibleDetailRow({
  children,
  icon,
  metadata,
  title,
}: CollapsibleDetailRowProps) {
  const [open, setOpen] = useState(false);
  const panelId = useId();

  return (
    <div className="rounded-card border border-border bg-surface">
      <button
        aria-controls={panelId}
        aria-expanded={open}
        className="flex min-h-16 w-full items-center justify-between gap-3 rounded-card px-4 py-3 text-left transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive/50 focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-focus motion-reduce:transition-none"
        onClick={() => setOpen((current) => !current)}
        type="button"
      >
        <span className="flex min-w-0 items-center gap-3">
          <span aria-hidden="true" className="shrink-0 text-text-muted">
            {icon}
          </span>
          <span className="min-w-0">
            <span className="block text-[0.9375rem] font-semibold leading-5 text-text-primary">
              {title}
            </span>
            <span className="mt-0.5 block text-[0.8125rem] leading-5 text-text-muted tabular-data">
              {metadata}
            </span>
          </span>
        </span>
        <ChevronDown
          aria-hidden="true"
          className={`shrink-0 text-text-muted transition-transform duration-[var(--motion-standard)] ease-[var(--ease-precise)] motion-reduce:transition-none ${open ? "rotate-180" : ""}`}
          size={18}
        />
      </button>

      {open ? (
        <div
          className="border-t border-border/70 px-4 py-3.5"
          id={panelId}
        >
          {children}
        </div>
      ) : null}
    </div>
  );
}

type ExercisePerformanceRowProps = {
  coverageByExercise: Record<string, ExerciseEvaluationCoverage>;
  exercises: PostSessionExerciseSummary[];
  notableObservations: string[];
};

export function ExercisePerformanceRow({
  coverageByExercise,
  exercises,
  notableObservations,
}: ExercisePerformanceRowProps) {
  if (exercises.length === 0) return null;

  const evaluatedCount = exercises.filter((ex) => ex.assessedSets > 0).length;
  const metadata =
    evaluatedCount > 0
      ? `${evaluatedCount} ${evaluatedCount === 1 ? "ejercicio evaluado" : "ejercicios evaluados"}`
      : `${exercises.length} ${exercises.length === 1 ? "ejercicio registrado" : "ejercicios registrados"}`;

  return (
    <CollapsibleDetailRow
      icon={<BarChart3 size={18} />}
      metadata={metadata}
      title="Rendimiento por ejercicio"
    >
      <ul className="divide-y divide-border/60">
        {exercises.map((ex) => {
          const coverage = coverageByExercise[ex.exerciseSessionId];
          const repDenom =
            coverage && coverage.repAssessedSets > 0
              ? coverage.repAssessedSets
              : ex.assessedSets;
          const effortAssessed = coverage?.effortAssessedSets ?? 0;

          const allRepsMet =
            ex.missedRepetitionSets === 0 &&
            repDenom > 0 &&
            ex.repetitionTargetMetSets === repDenom;

          const detailNotes: string[] = [];
          if (ex.missedRepetitionSets > 0) {
            detailNotes.push(
              `Repeticiones por debajo del objetivo en ${ex.missedRepetitionSets} ${ex.missedRepetitionSets === 1 ? "serie" : "series"}`,
            );
          }
          if (ex.excessiveEffortSets > 0) {
            detailNotes.push(
              `Mayor esfuerzo del previsto (RIR por debajo del objetivo en ${ex.excessiveEffortSets} ${ex.excessiveEffortSets === 1 ? "serie" : "series"})`,
            );
          }

          return (
            <li
              className="py-3 first:pt-0.5 last:pb-0.5"
              key={ex.exerciseSessionId}
            >
              <div className="flex flex-wrap items-baseline justify-between gap-2">
                <span className="min-w-0 break-words text-sm font-semibold text-text-primary">
                  {ex.exerciseName}
                </span>
                <span className="shrink-0 text-[0.8125rem] font-medium text-text-muted tabular-data">
                  {ex.omitted
                    ? "Omitido"
                    : `${ex.completedSets} ${ex.completedSets === 1 ? "serie" : "series"}`}
                </span>
              </div>

              {ex.omitted ? (
                <p className="mt-1 text-[0.8125rem] leading-5 text-text-secondary">
                  Ejercicio omitido durante la sesión.
                </p>
              ) : ex.assessedSets === 0 ? (
                <p className="mt-1 text-[0.8125rem] leading-5 text-text-muted">
                  Sin objetivos evaluables de repeticiones o RIR.
                </p>
              ) : (
                <div className="mt-1 space-y-0.5 text-[0.8125rem] leading-5 tabular-data">
                  <p className="text-text-secondary">
                    {allRepsMet
                      ? effortAssessed === 0 && ex.excessiveEffortSets === 0
                        ? "Repeticiones dentro del objetivo · esfuerzo no evaluable"
                        : ex.excessiveEffortSets === 0 &&
                            effortAssessed > 0 &&
                            effortAssessed < repDenom
                          ? `Repeticiones dentro del objetivo · esfuerzo evaluable en ${effortAssessed} de ${repDenom} series`
                          : ex.excessiveEffortSets === 0
                            ? "Repeticiones dentro del objetivo · esfuerzo dentro de lo previsto"
                            : "Repeticiones dentro del objetivo"
                      : `${ex.repetitionTargetMetSets} de ${repDenom} con repeticiones dentro del objetivo`}
                  </p>
                  {detailNotes.length > 0 ? (
                    <p className="text-warning/90">
                      {detailNotes.join(" · ")}
                    </p>
                  ) : null}
                </div>
              )}
            </li>
          );
        })}
      </ul>

      {notableObservations.length > 0 ? (
        <div className="mt-3.5 border-t border-border/60 pt-3">
          <p className="text-[0.75rem] font-semibold uppercase tracking-[0.06em] text-text-muted">
            Observaciones de la sesión
          </p>
          <ul className="mt-2 space-y-1.5">
            {notableObservations.map((observation) => (
              <li
                className="text-[0.8125rem] leading-5 text-text-secondary"
                key={observation}
              >
                {observation}
              </li>
            ))}
          </ul>
        </div>
      ) : null}
    </CollapsibleDetailRow>
  );
}

export type ConsolidatedBestSet = {
  criteriaLabels: string[];
  exerciseName: string;
  key: string;
  repetitions: number;
  rir: number | null;
  setNumber: number;
  volume: number;
  weightKg: number;
};

export function consolidateBestSets(
  bestSets: PostSessionBestSet[],
): ConsolidatedBestSet[] {
  const results: ConsolidatedBestSet[] = [];
  const bySignature = new Map<string, ConsolidatedBestSet>();

  for (const item of bestSets) {
    let criterionLabel: string | null = null;
    if (item.criterion === "Volume" && item.volume > 0) {
      criterionLabel = "Mayor volumen de una serie de esta sesión";
    } else if (item.criterion === "Repetitions" && item.repetitions > 0) {
      criterionLabel = "Mayor cantidad de repeticiones de esta sesión";
    } else if (item.criterion === "Weight" && item.weightKg > 0) {
      criterionLabel = "Mayor carga de una serie de esta sesión";
    }

    if (!criterionLabel) continue;

    const signature = `${item.exerciseName}|${item.setNumber}|${item.weightKg}|${item.repetitions}`;
    const existing = bySignature.get(signature);
    if (existing) {
      if (!existing.criteriaLabels.includes(criterionLabel)) {
        existing.criteriaLabels.push(criterionLabel);
      }
      continue;
    }

    const entry: ConsolidatedBestSet = {
      criteriaLabels: [criterionLabel],
      exerciseName: item.exerciseName,
      key: signature,
      repetitions: item.repetitions,
      rir: item.rir,
      setNumber: item.setNumber,
      volume: item.volume,
      weightKg: item.weightKg,
    };
    bySignature.set(signature, entry);
    results.push(entry);
  }

  return results;
}

export function BestSetsRow({
  bestSets,
}: {
  bestSets: ConsolidatedBestSet[];
}) {
  if (bestSets.length === 0) return null;

  const metadata = `${bestSets.length} ${bestSets.length === 1 ? "serie destacada" : "series destacadas"} de esta sesión`;

  return (
    <CollapsibleDetailRow
      icon={<Dumbbell size={18} />}
      metadata={metadata}
      title="Series destacadas"
    >
      <ul className="divide-y divide-border/60">
        {bestSets.map((item) => (
          <li className="py-3 first:pt-0.5 last:pb-0.5" key={item.key}>
            <p className="text-[0.8125rem] font-semibold leading-5 text-thermal-accent">
              {item.criteriaLabels.join(" · ")}
            </p>
            <p className="mt-1 break-words text-[0.9375rem] font-semibold leading-5 text-text-primary">
              {item.exerciseName}{" "}
              <span className="font-normal text-text-muted tabular-data">
                · Serie {item.setNumber}
              </span>
            </p>
            <p className="mt-1 font-brand text-base font-bold leading-6 text-text-primary tabular-data">
              {item.weightKg > 0
                ? `${formatNumber(item.weightKg)} kg × ${item.repetitions} reps`
                : `${item.repetitions} ${item.repetitions === 1 ? "repetición" : "repeticiones"}`}
            </p>
            <p className="mt-0.5 text-[0.8125rem] leading-5 text-text-muted tabular-data">
              {[
                item.rir !== null ? `RIR ${item.rir}` : null,
                item.volume > 0
                  ? `Volumen ${formatNumber(item.volume)} kg`
                  : null,
              ]
                .filter(Boolean)
                .join(" · ")}
            </p>
          </li>
        ))}
      </ul>
    </CollapsibleDetailRow>
  );
}

export function AdaptationsRow({
  adaptations,
}: {
  adaptations: PostSessionAdaptation[];
}) {
  if (adaptations.length === 0) return null;

  const metadata = `${adaptations.length} ${adaptations.length === 1 ? "ajuste aplicado" : "ajustes aplicados"}`;

  return (
    <CollapsibleDetailRow
      icon={<SlidersHorizontal size={18} />}
      metadata={metadata}
      title="Adaptaciones registradas"
    >
      <ul className="divide-y divide-border/60">
        {adaptations.map((adaptation, index) => (
          <li
            className="py-3 first:pt-0.5 last:pb-0.5"
            key={`${adaptation.type}-${adaptation.label}-${index}`}
          >
            <p className="text-sm font-semibold leading-5 text-text-primary">
              {adaptation.label}
            </p>
            {adaptation.detail ? (
              <p className="mt-1 text-[0.8125rem] leading-5 text-text-secondary">
                {adaptation.detail}
              </p>
            ) : null}
          </li>
        ))}
      </ul>
    </CollapsibleDetailRow>
  );
}

export function ExerciseLogRow({
  children,
  exerciseCount,
  registeredSetCount,
}: {
  children: ReactNode;
  exerciseCount: number;
  registeredSetCount: number;
}) {
  const metadata = `${exerciseCount} ${exerciseCount === 1 ? "ejercicio" : "ejercicios"} · ${registeredSetCount} ${registeredSetCount === 1 ? "serie registrada" : "series registradas"}`;

  return (
    <CollapsibleDetailRow
      icon={<ListChecks size={18} />}
      metadata={metadata}
      title="Registro de series"
    >
      {children}
    </CollapsibleDetailRow>
  );
}

function formatNumber(value: number): string {
  return new Intl.NumberFormat("es-AR", {
    maximumFractionDigits: 2,
    minimumFractionDigits: 0,
  }).format(value);
}
