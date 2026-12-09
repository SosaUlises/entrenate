"use client";

import dynamic from "next/dynamic";
import { PlayCircle } from "lucide-react";
import { useState } from "react";
import { BottomSheet } from "@/components/ui/bottom-sheet";
import { hasEntrenateExerciseDemoV2 } from "@/features/exercises/components/exercise-demo-v2-registry";

const ExerciseMovementDemo = dynamic(
  () => import("@/features/exercises/components/exercise-movement-demo"),
  { ssr: false },
);

export type TrainingTechniqueTriggerProps = {
  exerciseName: string;
  workoutGuideId?: string | null;
  variant?: "pill" | "icon" | "ghost";
};

/**
 * On-demand ExerciseMovementDemo (Demo V2) presented in the shared Acero Térmico BottomSheet.
 */
export function TrainingTechniqueTrigger({
  exerciseName,
  workoutGuideId,
  variant = "ghost",
}: TrainingTechniqueTriggerProps) {
  const [open, setOpen] = useState(false);

  const hasVisualGuide =
    Boolean(workoutGuideId) || hasEntrenateExerciseDemoV2(exerciseName);

  if (!hasVisualGuide) {
    return null;
  }

  return (
    <>
      <button
        aria-label="Ver técnica del ejercicio"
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
        <PlayCircle
          aria-hidden="true"
          className={variant === "pill" ? "text-thermal-accent" : ""}
          size={variant === "icon" ? 18 : 14}
          strokeWidth={1.85}
        />
        {variant === "icon" ? null : "Técnica"}
      </button>

      <BottomSheet
        closeLabel="Cerrar técnica"
        description="Referencia visual del movimiento"
        onClose={() => setOpen(false)}
        open={open}
        title={exerciseName}
      >
        <div className="training-demo-stage rounded-card border border-border/60 bg-background/60 p-2">
          {open ? (
            <ExerciseMovementDemo
              exerciseName={exerciseName}
              workoutGuideId={workoutGuideId ?? null}
            />
          ) : null}
        </div>
      </BottomSheet>
    </>
  );
}
