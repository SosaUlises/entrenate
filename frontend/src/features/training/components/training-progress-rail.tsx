import { cn } from "@/lib/class-names";
import {
  getCompletedTargetSetCount,
  getOrderedExercises,
  getSessionTargetProgress,
} from "../training-position";
import type { TrainingSession } from "../types/training.types";

/**
 * Minimal segmented exercise progress bar directly below the Training header (V3 Performance First).
 */
export function TrainingProgressRail({
  session,
  activeExerciseId,
}: {
  session: TrainingSession;
  activeExerciseId?: string | null;
}) {
  const ordered = getOrderedExercises(session);
  const { completed, total } = getSessionTargetProgress(session);
  const label = `${completed} de ${total} series objetivo completadas`;

  return (
    <div
      aria-label={label}
      aria-valuemax={total}
      aria-valuemin={0}
      aria-valuenow={completed}
      className="flex h-[2px] w-full items-center gap-1"
      role="progressbar"
    >
      {ordered.map((exercise) => {
        const doneSets = getCompletedTargetSetCount(exercise);
        const isCompleted = !exercise.omitido && doneSets >= exercise.seriesObjetivo;
        const isCurrent = exercise.id === activeExerciseId;
        return (
          <span
            className={cn(
              "h-full flex-1 rounded-full transition-colors duration-[var(--motion-standard)] motion-reduce:transition-none",
              isCompleted
                ? "bg-success"
                : isCurrent
                  ? "bg-primary"
                  : exercise.omitido
                    ? "bg-thermal-accent/45"
                    : "bg-surface-elevated",
            )}
            key={exercise.id}
          />
        );
      })}
    </div>
  );
}
