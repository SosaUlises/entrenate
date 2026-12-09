"use client";

import { Check, ListChecks } from "lucide-react";
import { Button } from "@/components/ui/button";
import { CoachEyes } from "@/components/ui/coach-eyes";
import { buildTrainingCompletionSummary } from "../training-completion-summary";
import type { TrainingSession } from "../types/training.types";
import { TrainingProgressRail } from "./training-progress-rail";

export type TrainingCompletionViewProps = {
  session: TrainingSession;
  onFinish: () => void;
  onReviewSets: () => void;
};

/**
 * Training Completion ready state — Performance First V3 (aligned to 04-training-completion.png).
 * Never auto-finishes; waits explicitly for user confirmation via BottomSheet.
 */
export function TrainingCompletionView({
  session,
  onFinish,
  onReviewSets,
}: TrainingCompletionViewProps) {
  const summary = buildTrainingCompletionSummary(session);
  const isEmpty = summary.kind === "empty";

  return (
    <div className="mt-1 flex min-w-0 w-full flex-col">
      <TrainingProgressRail session={session} />

      {/* Circular success indicator + centered title */}
      <div className="flex flex-col items-center pb-6 pt-8 text-center">
        <div
          aria-hidden="true"
          className="flex size-16 items-center justify-center rounded-full border border-border/80 bg-surface/60"
        >
          <Check
            className={isEmpty ? "text-text-secondary" : "text-success"}
            size={28}
            strokeWidth={2.25}
          />
        </div>

        <p
          className={
            isEmpty
              ? "mt-4 text-[0.75rem] font-semibold uppercase tracking-[0.12em] text-text-muted"
              : "mt-4 text-[0.75rem] font-semibold uppercase tracking-[0.12em] text-success"
          }
        >
          Sesión lista
        </p>

        <h2 className="mt-2 font-brand text-[1.625rem] font-bold leading-tight tracking-[-0.02em] text-text-primary">
          {summary.readyTitle}
        </h2>

        <p className="mt-2 max-w-[20rem] text-[0.875rem] leading-5 text-text-secondary">
          {summary.readySubtitle}
        </p>

        {/* Borderless Exercises & Sets metrics directly on Obsidiana */}
        <div className="mt-7 grid w-full grid-cols-2 gap-4 tabular-nums">
          <div className="flex flex-col items-center">
            <span className="font-brand text-[2.25rem] font-bold leading-none text-text-primary">
              {summary.completedExercises}/{summary.totalExercises}
            </span>
            <span className="mt-1.5 text-[0.8125rem] text-text-muted">Ejercicios</span>
          </div>
          <div className="flex flex-col items-center">
            <span className="font-brand text-[2.25rem] font-bold leading-none text-text-primary">
              {summary.registeredSets}/{summary.plannedSets}
            </span>
            <span className="mt-1.5 text-[0.8125rem] text-text-muted">Series</span>
          </div>
        </div>
      </div>

      {/* Grounded brief Coach message */}
      <div className="flex flex-col items-center border-t border-border/50 pb-6 pt-6 text-center">
        <CoachEyes
          ambientMotion={false}
          expression="neutral"
          operationalState="available"
          size={44}
        />
        <p className="mt-3.5 max-w-[21rem] text-[0.9375rem] font-medium leading-6 text-text-primary">
          {summary.coachMessage}
        </p>
      </div>

      {/* Primary Cerámica CTA + quiet secondary review action */}
      <div className="flex flex-col items-center gap-2.5">
        <Button fullWidth onClick={onFinish} size="lg" type="button" variant="primary">
          <Check aria-hidden="true" size={18} strokeWidth={2.25} />
          <span>Finalizar entrenamiento</span>
        </Button>

        <button
          className="inline-flex min-h-10 items-center gap-1.5 rounded-control-sm px-3 text-[0.8125rem] font-medium text-text-secondary transition-colors hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
          onClick={onReviewSets}
          type="button"
        >
          <ListChecks aria-hidden="true" size={15} strokeWidth={1.85} />
          <span>Revisar series registradas</span>
        </button>
      </div>
    </div>
  );
}
