"use client";

import {
  AlertTriangle,
  ArrowRight,
  CheckCircle2,
  ChevronDown,
  SlidersHorizontal,
  XCircle,
} from "lucide-react";
import { useState } from "react";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { CoachEyes } from "@/components/ui/coach-eyes";
import { SegmentedControl } from "@/components/ui/segmented-control";
import { cn } from "@/lib/class-names";
import type {
  SessionAdaptationChange,
  SessionAdaptationExercise,
  SessionAdaptationProposalResponse,
  SessionAdaptationRequest,
} from "../types/adaptive-training.types";
import { AdaptiveTrainingConfirmationSheet } from "./adaptive-training-confirmation-sheet";
import { AdaptiveTrainingConversationSheet } from "./adaptive-training-conversation-sheet";

type WorkoutTab = "adapted" | "original";

type AdaptiveTrainingProposalReviewProps = {
  dayName: string;
  onEdit: () => void;
  onInvalidate: () => void;
  onRegenerate: () => Promise<void>;
  proposal: SessionAdaptationProposalResponse;
  request: SessionAdaptationRequest;
};

const WARNING_DIAGNOSTIC_CODES = new Set([
  "OptionalExerciseRemovedNoSubstitute",
  "RequiredExerciseHasNoSubstitute",
  "MinimumSessionExceedsAvailableTime",
]);

const CHANGE_COVERED_DIAGNOSTIC_CODES = new Set([
  "ExerciseSubstituted",
  "OptionalAccessoryRemovedForTime",
  "ExerciseSetsReducedForTime",
  "RirIncreased",
  "OptionalAccessorySetsReducedForLighter",
]);

/**
 * Pure presentational Adaptive Training proposal detail (duration comparison,
 * exercises/sets deltas, diagnostics, grouped changes and Adaptado/Original prescriptions).
 * Contains ZERO generation or confirmation actions so both specialized Adaptive Training
 * and Global Coach Proposal Experience share the exact same visual presentation safely.
 */
export function AdaptiveTrainingProposalBody({
  dayName,
  isNoChanges = false,
  proposal,
}: {
  dayName: string;
  isNoChanges?: boolean;
  proposal: SessionAdaptationProposalResponse;
}) {
  const isNotFeasible = proposal.feasibility === "NotFeasible";
  const hasChanges =
    !isNoChanges &&
    (proposal.changes.length > 0 ||
      proposal.feasibility === "FeasibleWithChanges");

  const hasWarningDiagnostic = proposal.diagnostics.some(
    (diagnostic) =>
      WARNING_DIAGNOSTIC_CODES.has(diagnostic.code) ||
      diagnostic.severity === "Warning" ||
      diagnostic.severity === "Error",
  );

  const [activeTab, setActiveTab] = useState<WorkoutTab>(
    !isNotFeasible && proposal.adaptedExercises.length > 0 ? "adapted" : "original",
  );

  const feasibilityBadge = getFeasibilityBadge(
    proposal.feasibility,
    hasWarningDiagnostic,
  );
  const FeasibilityIcon = feasibilityBadge.icon;

  const originalExercises = [...proposal.originalExercises].sort(
    (a, b) => a.order - b.order,
  );
  const adaptedExercises = [...proposal.adaptedExercises].sort(
    (a, b) => a.order - b.order,
  );

  const originalSets = originalExercises.reduce((sum, ex) => sum + ex.sets, 0);
  const adaptedSets = adaptedExercises.reduce((sum, ex) => sum + ex.sets, 0);

  const maxDuration = Math.max(
    proposal.originalDurationSeconds,
    proposal.adaptedDurationSeconds,
    0,
  );
  const originalDurationPct =
    maxDuration > 0
      ? Math.round((proposal.originalDurationSeconds / maxDuration) * 100)
      : 0;
  const adaptedDurationPct =
    maxDuration > 0
      ? Math.round((proposal.adaptedDurationSeconds / maxDuration) * 100)
      : 0;

  const equalDurations =
    Math.round(proposal.originalDurationSeconds / 60) ===
    Math.round(proposal.adaptedDurationSeconds / 60);

  const changeGroups = buildGroupedChanges(proposal);
  const diagnosticMessages = getStandaloneDiagnosticMessages(
    proposal.diagnostics,
    changeGroups.length > 0,
    isNotFeasible,
  );

  const displayedExercises =
    isNoChanges || activeTab === "adapted" ? adaptedExercises : originalExercises;

  if (isNoChanges) {
    return (
      <>
        {/* Simplified Grafito card for verified no-changes workout */}
        <section
          aria-labelledby="adaptive-summary-heading"
          className="rounded-container border border-border bg-surface-elevated p-4 sm:p-5"
        >
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span className="inline-flex items-center gap-1.5 text-[0.8125rem] font-semibold leading-5 text-success">
              <CheckCircle2 aria-hidden="true" size={16} strokeWidth={2.2} />
              No requiere ajustes
            </span>
            <span className="text-[0.8125rem] font-medium leading-5 text-text-muted">
              Entrenamiento original
            </span>
          </div>

          <h2
            className="mt-2 break-words font-brand text-[1.375rem] font-semibold leading-[1.24] text-text-primary"
            id="adaptive-summary-heading"
          >
            {dayName}
          </h2>

          <p className="mt-1.5 text-sm leading-5 text-text-secondary">
            No fue necesario modificar ejercicios, series ni prescripciones para esta sesión.
          </p>

          <dl className="mt-4 grid grid-cols-3 gap-3 border-t border-border/70 pt-4">
            <div className="min-w-0">
              <dd className="font-brand text-xl font-bold leading-7 text-text-primary tabular-data">
                ~{formatDuration(proposal.adaptedDurationSeconds)}
              </dd>
              <dt className="mt-0.5 text-[0.75rem] font-medium leading-4 text-text-muted">
                Duración est.
              </dt>
            </div>
            <div className="min-w-0">
              <dd className="font-brand text-xl font-bold leading-7 text-text-primary tabular-data">
                {adaptedExercises.length}
              </dd>
              <dt className="mt-0.5 text-[0.75rem] font-medium leading-4 text-text-muted">
                Ejercicios
              </dt>
            </div>
            <div className="min-w-0">
              <dd className="font-brand text-xl font-bold leading-7 text-text-primary tabular-data">
                {adaptedSets}
              </dd>
              <dt className="mt-0.5 text-[0.75rem] font-medium leading-4 text-text-muted">
                Series
              </dt>
            </div>
          </dl>
        </section>

        {diagnosticMessages.length > 0 ? (
          <Alert title="Observaciones" variant="warning">
            <ul className="mt-1.5 list-disc space-y-1 pl-4">
              {diagnosticMessages.map((message, index) => (
                <li key={`${message}-${index}`}>{message}</li>
              ))}
            </ul>
          </Alert>
        ) : null}

        <section aria-labelledby="adaptive-workout-heading" className="space-y-3">
          <h2
            className="font-brand text-[1.125rem] font-semibold leading-6 text-text-primary"
            id="adaptive-workout-heading"
          >
            Ejercicios de la sesión
          </h2>
          <div className="rounded-card border border-border bg-surface-elevated px-4 py-2">
            <ol className="divide-y divide-border/60">
              {adaptedExercises.map((exercise) => (
                <ExercisePrescriptionRow
                  exercise={exercise}
                  key={`same-${exercise.order}-${exercise.exerciseId}`}
                />
              ))}
            </ol>
          </div>
        </section>
      </>
    );
  }

  return (
    <>
      {/* Protagonist Grafito summary & comparison card */}
      <section
        aria-labelledby="adaptive-summary-heading"
        className="rounded-container border border-border bg-surface-elevated p-4 sm:p-5"
      >
        <div className="flex flex-wrap items-center justify-between gap-2">
          <span
            className={cn(
              "inline-flex items-center gap-1.5 text-[0.8125rem] font-semibold leading-5",
              feasibilityBadge.className,
            )}
          >
            <FeasibilityIcon aria-hidden="true" size={16} strokeWidth={2.2} />
            {feasibilityBadge.label}
          </span>
          <span className="text-[0.8125rem] font-medium leading-5 text-text-muted">
            Solo para esta sesión
          </span>
        </div>

        <h2
          className="mt-2 break-words font-brand text-[1.375rem] font-semibold leading-[1.24] text-text-primary"
          id="adaptive-summary-heading"
        >
          {dayName}
        </h2>

        {/* Estimated duration comparison bars (Titanium = original, Thermal = adapted) */}
        <div className="mt-4 space-y-3 border-t border-border/70 pt-4">
          <p className="text-[0.8125rem] font-medium leading-5 text-text-muted">
            Duración estimada (escala comparativa)
          </p>

          <div className="space-y-2.5">
            <div className="space-y-1">
              <div className="flex items-baseline justify-between gap-2 text-sm">
                <span className="font-medium text-text-secondary">Original</span>
                <span className="font-brand text-[0.9375rem] font-semibold text-text-secondary tabular-data">
                  ~{formatDuration(proposal.originalDurationSeconds)} est.
                </span>
              </div>
              <div
                aria-hidden="true"
                className="h-1.5 w-full overflow-hidden rounded-full bg-surface-active"
              >
                <div
                  className="h-full rounded-full bg-text-muted"
                  style={{ width: `${originalDurationPct}%` }}
                />
              </div>
            </div>

            <div className="space-y-1">
              <div className="flex items-baseline justify-between gap-2 text-sm">
                <span className="font-semibold text-text-primary">Adaptada</span>
                <span className="font-brand text-[0.9375rem] font-bold text-text-primary tabular-data">
                  ~{formatDuration(proposal.adaptedDurationSeconds)} est.
                </span>
              </div>
              <div
                aria-hidden="true"
                className="h-1.5 w-full overflow-hidden rounded-full bg-surface-active"
              >
                <div
                  className={cn(
                    "h-full rounded-full",
                    hasChanges ? "bg-thermal-accent" : "bg-text-muted",
                  )}
                  style={{ width: `${adaptedDurationPct}%` }}
                />
              </div>
            </div>
          </div>

          {equalDurations ? (
            <p className="text-[0.8125rem] leading-5 text-text-muted">
              La duración estimada coincide con la original.
            </p>
          ) : null}
        </div>

        {/* Exercises & sets original -> adapted */}
        <dl className="mt-4 grid grid-cols-2 gap-4 border-t border-border/70 pt-4">
          <div className="min-w-0">
            <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
              Ejercicios
            </dt>
            <dd className="mt-0.5 flex items-baseline gap-1.5 font-brand text-lg font-bold leading-6 text-text-primary tabular-data">
              <span className="text-text-muted">{originalExercises.length}</span>
              <ArrowRight aria-hidden="true" className="text-text-muted" size={14} />
              <span className={hasChanges ? "text-text-primary" : "text-text-secondary"}>
                {adaptedExercises.length}
              </span>
            </dd>
          </div>
          <div className="min-w-0">
            <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
              Series totales
            </dt>
            <dd className="mt-0.5 flex items-baseline gap-1.5 font-brand text-lg font-bold leading-6 text-text-primary tabular-data">
              <span className="text-text-muted">{originalSets}</span>
              <ArrowRight aria-hidden="true" className="text-text-muted" size={14} />
              <span className={hasChanges ? "text-text-primary" : "text-text-secondary"}>
                {adaptedSets}
              </span>
            </dd>
          </div>
        </dl>

        <p className="mt-3.5 border-t border-border/60 pt-3 text-[0.8125rem] leading-5 text-text-muted">
          La adaptación se aplica solamente a esta sesión. Tu rutina original no cambia.
        </p>
      </section>

      {/* Diagnostics not already duplicated verbatim in change groups (blocking always shown) */}
      {diagnosticMessages.length > 0 ? (
        <Alert
          title={
            isNotFeasible
              ? "Qué impide iniciar esta sesión"
              : "Observaciones de la adaptación"
          }
          variant={isNotFeasible ? "error" : "warning"}
        >
          <ul className="mt-1.5 list-disc space-y-1 pl-4">
            {diagnosticMessages.map((message, index) => (
              <li key={`${message}-${index}`}>{message}</li>
            ))}
          </ul>
        </Alert>
      ) : null}

      {/* Grouped compact changes ("Qué cambié y por qué") */}
      {changeGroups.length > 0 ? (
        <section aria-labelledby="adaptive-changes-heading" className="space-y-3">
          <h2
            className="font-brand text-[1.125rem] font-semibold leading-6 text-text-primary"
            id="adaptive-changes-heading"
          >
            Qué cambié y por qué
          </h2>
          <div className="rounded-card border border-border bg-surface-elevated px-4 py-1">
            <ul className="divide-y divide-border/60">
              {changeGroups.map((group) => (
                <ChangeGroupRow group={group} key={group.key} />
              ))}
            </ul>
          </div>
        </section>
      ) : null}

      {/* Workout comparison ("Tu entrenamiento") */}
      <section aria-labelledby="adaptive-workout-heading" className="space-y-3">
        <h2
          className="font-brand text-[1.125rem] font-semibold leading-6 text-text-primary"
          id="adaptive-workout-heading"
        >
          Tu entrenamiento
        </h2>

        <SegmentedControl<WorkoutTab>
          ariaLabel="Comparar entrenamiento adaptado y original"
          fullWidth
          onChange={setActiveTab}
          options={[
            { label: "Adaptado", value: "adapted" },
            { label: "Original", value: "original" },
          ]}
          value={activeTab}
        />

        <div className="rounded-card border border-border bg-surface-elevated px-4 py-2">
          {displayedExercises.length === 0 ? (
            <p className="py-4 text-sm leading-6 text-text-secondary">
              {activeTab === "adapted"
                ? "No quedaron ejercicios disponibles en la sesión adaptada con las condiciones actuales."
                : "No hay ejercicios en la sesión original."}
            </p>
          ) : (
            <ol className="divide-y divide-border/60">
              {displayedExercises.map((exercise) => (
                <ExercisePrescriptionRow
                  exercise={exercise}
                  key={`${activeTab}-${exercise.order}-${exercise.exerciseId}`}
                />
              ))}
            </ol>
          )}
        </div>
      </section>
    </>
  );
}

export function AdaptiveTrainingProposalReview({
  dayName,
  onEdit,
  onInvalidate,
  onRegenerate,
  proposal,
  request,
}: AdaptiveTrainingProposalReviewProps) {
  const isNotFeasible = proposal.feasibility === "NotFeasible";
  const hasChanges =
    proposal.changes.length > 0 ||
    proposal.feasibility === "FeasibleWithChanges";

  const headingTitle = isNotFeasible
    ? "Necesitamos hacer un ajuste."
    : hasChanges
      ? "Ya adapté tu sesión."
      : "Tu sesión está lista.";

  const headingSubtitle = isNotFeasible
    ? "Con las condiciones actuales no se pudo armar una sesión válida."
    : hasChanges
      ? "Revisá los cambios antes de empezar. Tu rutina base no se modifica."
      : "No hicieron falta cambios para entrenar con las condiciones de hoy.";

  return (
    <div className="mt-5 space-y-6 pb-2">
      {/* Compact Coach presence */}
      <div className="flex flex-col items-center text-center">
        <CoachEyes
          ambientMotion
          expression={isNotFeasible ? "concern" : "neutral"}
          operationalState="available"
          size={40}
        />
        <h1
          className="mt-2 font-brand text-[1.75rem] font-semibold leading-[1.2] text-text-primary"
          id="adaptive-training-title"
        >
          {headingTitle}
        </h1>
        <p className="mt-1.5 max-w-md text-[0.9375rem] leading-6 text-text-secondary">
          {headingSubtitle}
        </p>
      </div>

      <AdaptiveTrainingProposalBody dayName={dayName} proposal={proposal} />

      {/* Actions */}
      <div className="space-y-3 border-t border-border/70 pt-5">
        {isNotFeasible ? (
          <>
            <Button
              fullWidth
              onClick={onEdit}
              size="lg"
              variant="primary"
            >
              <SlidersHorizontal aria-hidden="true" strokeWidth={2} />
              Revisar condiciones
            </Button>
            <AdaptiveTrainingConversationSheet
              onInvalidate={onInvalidate}
              onRegenerate={onRegenerate}
              proposal={proposal}
              request={request}
            />
          </>
        ) : (
          <>
            <AdaptiveTrainingConfirmationSheet
              dayName={dayName}
              hasChanges={hasChanges}
              onInvalidate={onInvalidate}
              onRegenerate={onRegenerate}
              proposal={proposal}
              request={request}
            />
            <AdaptiveTrainingConversationSheet
              onInvalidate={onInvalidate}
              onRegenerate={onRegenerate}
              proposal={proposal}
              request={request}
            />
            <Button
              fullWidth
              onClick={onEdit}
              size="md"
              variant="ghost"
            >
              Cambiar condiciones de hoy
            </Button>
            <p className="text-center text-[0.8125rem] leading-5 text-text-muted">
              Todavía no se inició el entrenamiento.
            </p>
          </>
        )}
      </div>
    </div>
  );
}

function getFeasibilityBadge(
  feasibility: SessionAdaptationProposalResponse["feasibility"],
  hasWarningDiagnostic: boolean,
) {
  if (feasibility === "NotFeasible") {
    return {
      className: "text-error",
      icon: XCircle,
      label: "No confirmable",
    };
  }

  if (feasibility === "Feasible") {
    return {
      className: "text-success",
      icon: CheckCircle2,
      label: "Factible",
    };
  }

  if (hasWarningDiagnostic) {
    return {
      className: "text-warning",
      icon: AlertTriangle,
      label: "Adaptada con observaciones",
    };
  }

  return {
    className: "text-thermal-accent",
    icon: SlidersHorizontal,
    label: "Adaptada para hoy",
  };
}

type ChangeGroupItem = {
  adaptedValue: string;
  exerciseName: string;
  key: string;
  originalValue: string;
};

type ChangeGroup = {
  adaptedSummary: string;
  isBlocking: boolean;
  items: ChangeGroupItem[];
  key: string;
  label: string;
  originalSummary: string;
  reason: string | null;
};

function ChangeGroupRow({ group }: { group: ChangeGroup }) {
  const isGrouped = group.items.length > 1;
  const singleItem = group.items[0];

  if (!isGrouped && singleItem) {
    return (
      <li className="py-3.5">
        <span
          className={cn(
            "text-[0.75rem] font-semibold uppercase tracking-[0.06em]",
            group.isBlocking ? "text-error" : "text-thermal-accent",
          )}
        >
          {group.label}
        </span>
        {singleItem.exerciseName !== singleItem.originalValue ? (
          <p className="mt-1 break-words text-[0.9375rem] font-semibold leading-5 text-text-primary">
            {singleItem.exerciseName}
          </p>
        ) : null}
        <p className="mt-1 flex flex-wrap items-center gap-1.5 font-brand text-sm font-semibold leading-5 tabular-data">
          <span className="text-text-muted">{singleItem.originalValue}</span>
          <ArrowRight aria-hidden="true" className="text-text-muted" size={14} />
          <span className={group.isBlocking ? "text-error" : "text-text-primary"}>
            {singleItem.adaptedValue}
          </span>
        </p>
        {group.reason ? (
          <p className="mt-1 text-[0.8125rem] leading-5 text-text-secondary">
            {group.reason}
          </p>
        ) : null}
      </li>
    );
  }

  return (
    <li className="py-1">
      <details className="group py-2.5">
        <summary className="flex min-h-11 cursor-pointer list-none items-start justify-between gap-3 rounded-control-sm focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus [&::-webkit-details-marker]:hidden">
          <span className="min-w-0 flex-1">
            <span className="flex flex-wrap items-center gap-x-2 gap-y-0.5">
              <span className="text-[0.75rem] font-semibold uppercase tracking-[0.06em] text-thermal-accent">
                {group.label}
              </span>
              <span className="text-[0.8125rem] font-semibold text-text-secondary tabular-data">
                · {group.items.length} ejercicios
              </span>
            </span>
            <span className="mt-1 flex flex-wrap items-center gap-1.5 font-brand text-sm font-semibold leading-5 tabular-data">
              <span className="text-text-muted">{group.originalSummary}</span>
              <ArrowRight aria-hidden="true" className="text-text-muted" size={14} />
              <span className="text-text-primary">{group.adaptedSummary}</span>
            </span>
            {group.reason ? (
              <span className="mt-1 block text-[0.8125rem] leading-5 text-text-secondary">
                {group.reason}
              </span>
            ) : null}
          </span>
          <ChevronDown
            aria-hidden="true"
            className="mt-1 shrink-0 text-text-muted transition-transform duration-[var(--motion-standard)] ease-[var(--ease-precise)] group-open:rotate-180 motion-reduce:transition-none"
            size={18}
          />
        </summary>

        <ul className="mt-2.5 space-y-2 border-t border-border/60 pt-2.5">
          {group.items.map((item) => (
            <li
              className="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-0.5 text-[0.8125rem] leading-5"
              key={item.key}
            >
              <span className="min-w-0 break-words font-medium text-text-primary">
                {item.exerciseName}
              </span>
              <span className="shrink-0 font-brand font-semibold text-text-secondary tabular-data">
                {item.originalValue === item.exerciseName
                  ? item.adaptedValue
                  : `${item.originalValue} → ${item.adaptedValue}`}
              </span>
            </li>
          ))}
        </ul>
      </details>
    </li>
  );
}

function ExercisePrescriptionRow({
  exercise,
}: {
  exercise: SessionAdaptationExercise;
}) {
  return (
    <li className="flex items-start gap-3 py-3.5">
      <span className="mt-0.5 w-6 shrink-0 font-brand text-[0.8125rem] font-semibold leading-5 text-text-muted tabular-data">
        {String(exercise.order).padStart(2, "0")}
      </span>
      <div className="min-w-0 flex-1">
        <p className="break-words text-[0.9375rem] font-semibold leading-5 text-text-primary">
          {exercise.name}
        </p>
        <p className="mt-1 font-brand text-[0.9375rem] font-semibold leading-5 text-text-primary tabular-data">
          {formatSeries(exercise.sets)} × {formatRange(exercise.minReps, exercise.maxReps)} reps
        </p>
        <p className="mt-0.5 text-[0.8125rem] leading-5 text-text-muted tabular-data">
          RIR {formatRange(exercise.minRir, exercise.maxRir)} · Descanso{" "}
          {formatRest(exercise.restSeconds)}
        </p>
      </div>
    </li>
  );
}

function buildGroupedChanges(
  proposal: SessionAdaptationProposalResponse,
): ChangeGroup[] {
  const originalNames = new Map(
    proposal.originalExercises.map((ex) => [ex.exerciseId, ex.name]),
  );
  const adaptedNames = new Map(
    proposal.adaptedExercises.map((ex) => [ex.exerciseId, ex.name]),
  );

  const groups: ChangeGroup[] = [];
  const groupIndexByKey = new Map<string, number>();

  function pushGroupable(
    groupKey: string,
    template: Omit<ChangeGroup, "items" | "key">,
    item: ChangeGroupItem,
  ) {
    const existingIndex = groupIndexByKey.get(groupKey);
    if (existingIndex !== undefined) {
      groups[existingIndex].items.push(item);
      return;
    }
    groupIndexByKey.set(groupKey, groups.length);
    groups.push({ ...template, items: [item], key: groupKey });
  }

  for (const change of proposal.changes as SessionAdaptationChange[]) {
    const originalName = originalNames.get(change.originalExerciseId);
    const itemKey = `${change.sourceRoutineExerciseId}-${change.changeType}`;

    switch (change.changeType) {
      case "ExerciseSubstituted": {
        const adaptedName = change.adaptedExerciseId
          ? adaptedNames.get(change.adaptedExerciseId)
          : undefined;
        if (!originalName || !adaptedName) break;
        // Substitutions stay individual so each replacement is immediately readable.
        groups.push({
          adaptedSummary: adaptedName,
          isBlocking: false,
          items: [
            {
              adaptedValue: adaptedName,
              exerciseName: originalName,
              key: itemKey,
              originalValue: originalName,
            },
          ],
          key: itemKey,
          label: "Sustitución",
          originalSummary: originalName,
          reason: getSubstitutionReason(change.reason),
        });
        break;
      }

      case "ExerciseSetsReducedForTime":
      case "OptionalAccessorySetsReducedForLighter": {
        if (
          !originalName ||
          change.originalSets === null ||
          change.adaptedSets === null
        ) {
          break;
        }
        const origStr = formatSeries(change.originalSets);
        const adapStr = formatSeries(change.adaptedSets);
        const reason =
          change.changeType === "ExerciseSetsReducedForTime"
            ? "Se ajustaron las series para respetar el tiempo disponible."
            : "Se redujeron series accesorias para una sesión más liviana.";
        const groupKey = `${change.changeType}:${origStr}:${adapStr}:${reason}`;

        pushGroupable(
          groupKey,
          {
            adaptedSummary: adapStr,
            isBlocking: false,
            label: "Reducción de series",
            originalSummary: origStr,
            reason,
          },
          {
            adaptedValue: adapStr,
            exerciseName: originalName,
            key: itemKey,
            originalValue: origStr,
          },
        );
        break;
      }

      case "RirIncreased": {
        if (
          !originalName ||
          change.originalRirMin === null ||
          change.originalRirMax === null ||
          change.adaptedRirMin === null ||
          change.adaptedRirMax === null
        ) {
          break;
        }
        const origStr = `RIR ${formatRange(change.originalRirMin, change.originalRirMax)}`;
        const adapStr = `RIR ${formatRange(change.adaptedRirMin, change.adaptedRirMax)}`;
        const reason =
          "Se aumentaron las repeticiones en reserva (RIR) para entrenar más liviano hoy.";
        const groupKey = `RirIncreased:${origStr}:${adapStr}`;

        pushGroupable(
          groupKey,
          {
            adaptedSummary: adapStr,
            isBlocking: false,
            label: "Ajuste de esfuerzo",
            originalSummary: origStr,
            reason,
          },
          {
            adaptedValue: adapStr,
            exerciseName: originalName,
            key: itemKey,
            originalValue: origStr,
          },
        );
        break;
      }

      case "OptionalAccessoryRemovedNoSubstitute":
      case "OptionalAccessoryRemovedForTime": {
        if (!originalName) break;
        const reason =
          change.changeType === "OptionalAccessoryRemovedForTime"
            ? "Retirados solo de esta sesión para respetar el tiempo disponible."
            : getRemovalReason(change.reason);
        const groupKey = `${change.changeType}:${reason ?? ""}`;

        pushGroupable(
          groupKey,
          {
            adaptedSummary: "Retirados solo de esta sesión",
            isBlocking: false,
            label: "Accesorios retirados",
            originalSummary: "En sesión original",
            reason,
          },
          {
            adaptedValue: "Retirado solo hoy",
            exerciseName: originalName,
            key: itemKey,
            originalValue: originalName,
          },
        );
        break;
      }

      case "RequiredExerciseUnavailable": {
        if (!originalName) break;
        // Blocking restrictions are never grouped with optional adjustments.
        groups.push({
          adaptedSummary: "Sin reemplazo compatible",
          isBlocking: true,
          items: [
            {
              adaptedValue: "Sin reemplazo compatible",
              exerciseName: originalName,
              key: itemKey,
              originalValue: originalName,
            },
          ],
          key: itemKey,
          label: "Ejercicio requerido no disponible",
          originalSummary: originalName,
          reason: getRequiredUnavailableReason(change.reason),
        });
        break;
      }
    }
  }

  return groups;
}

function getKnownSubstitutionReasons(reason: string | null): Set<string> {
  return new Set(
    (reason ?? "")
      .split(",")
      .map((item) => item.trim())
      .filter(
        (item) =>
          item === "EquipmentUnavailable" || item === "UserExcludedExercise",
      ),
  );
}

function getSubstitutionReason(reason: string | null): string | null {
  const reasons = getKnownSubstitutionReasons(reason);

  if (reasons.has("EquipmentUnavailable") && reasons.has("UserExcludedExercise")) {
    return "El equipamiento necesario no está disponible y elegiste evitar el ejercicio original hoy.";
  }
  if (reasons.has("EquipmentUnavailable")) {
    return "El equipamiento necesario no está disponible hoy.";
  }
  if (reasons.has("UserExcludedExercise")) {
    return "Elegiste evitar el ejercicio original hoy.";
  }
  return null;
}

function getRemovalReason(reason: string | null): string {
  const naturalReason = getSubstitutionReason(reason);
  return naturalReason
    ? `${naturalReason} No había un reemplazo compatible para esta sesión.`
    : "No había un reemplazo compatible con las condiciones de hoy.";
}

function getRequiredUnavailableReason(reason: string | null): string {
  const naturalReason = getSubstitutionReason(reason);
  return naturalReason
    ? `${naturalReason} Este ejercicio es requerido y no tiene reemplazo compatible.`
    : "Este ejercicio es requerido y no tiene reemplazo compatible con las condiciones de hoy.";
}

function getStandaloneDiagnosticMessages(
  diagnostics: SessionAdaptationProposalResponse["diagnostics"],
  hasChangeGroups: boolean,
  isNotFeasible: boolean,
): string[] {
  const messages: Array<string | null> = diagnostics.map((diagnostic) => {
    // Avoid duplicating generic summaries when the same adjustment is already detailed in "Qué cambié y por qué".
    if (
      !isNotFeasible &&
      hasChangeGroups &&
      CHANGE_COVERED_DIAGNOSTIC_CODES.has(diagnostic.code)
    ) {
      return null;
    }

    switch (diagnostic.code) {
      case "ExerciseSubstituted":
        return "Se reemplazó al menos un ejercicio para respetar las condiciones de hoy.";
      case "OptionalExerciseRemovedNoSubstitute":
        return "Se retiró un accesorio opcional sin reemplazo compatible para esta sesión.";
      case "RequiredExerciseHasNoSubstitute":
        return "Un ejercicio requerido no tiene un reemplazo válido con las condiciones de hoy.";
      case "OptionalAccessoryRemovedForTime":
        return "Se retiró trabajo accesorio para respetar el tiempo disponible.";
      case "ExerciseSetsReducedForTime":
        return "Se ajustaron series para respetar el tiempo disponible.";
      case "MinimumSessionExceedsAvailableTime":
        return "Incluso la sesión mínima permitida supera el tiempo disponible.";
      case "RirIncreased":
        return "Se aumentaron las repeticiones en reserva (RIR) para preparar una sesión más liviana.";
      case "OptionalAccessorySetsReducedForLighter":
        return "Se redujo trabajo accesorio para preparar una sesión más liviana.";
      case "NeutralLighterTransformation":
        return "La preferencia más liviana no requirió cambios adicionales en la prescripción.";
      default:
        return null;
    }
  });

  return [...new Set(messages.filter((m): m is string => m !== null))];
}

function formatDuration(totalSeconds: number): string {
  const safeSeconds = Math.max(0, Math.round(totalSeconds));
  const minutes = Math.floor(safeSeconds / 60);
  const seconds = safeSeconds % 60;

  if (minutes === 0) return `${seconds} s`;
  if (seconds === 0) return `${minutes} min`;
  return `${minutes} min ${seconds} s`;
}

function formatRange(minimum: number, maximum: number): string {
  return minimum === maximum ? `${minimum}` : `${minimum}–${maximum}`;
}

function formatRest(totalSeconds: number): string {
  if (totalSeconds < 60) return `${totalSeconds} s`;
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;
  return seconds === 0 ? `${minutes} min` : `${minutes} min ${seconds} s`;
}

function formatSeries(value: number): string {
  return `${value} ${value === 1 ? "serie" : "series"}`;
}
