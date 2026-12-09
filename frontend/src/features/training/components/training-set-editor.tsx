"use client";

import { History, Minus, Plus } from "lucide-react";
import { useEffect, useId, useRef, useState, type FormEvent } from "react";
import { Button } from "@/components/ui/button";
import { cn } from "@/lib/class-names";
import { upsertTrainingSetAction } from "../actions/training.actions";
import {
  buildInitialSetDraft,
  isSetDraftDirty,
  stepRepsValue,
  stepWeightValue,
  validateTrainingSetDraft,
  type TrainingSetDraft,
} from "../training-set-validation";
import type { TrainingSessionExercise, TrainingSet } from "../types/training.types";

const RIR_VALUES = [0, 1, 2, 3, 4, 5] as const;
const WEIGHT_STEP_KG = 2.5;

export type TrainingSetEditorProps = {
  exercise: TrainingSessionExercise;
  sessionId: string;
  setNumber: number;
  savedSet?: TrainingSet | null;
  previousSet?: TrainingSet | null;
  submitLabel?: string;
  secondaryAction?: {
    label: string;
    onClick: () => void;
    variant?: "secondary" | "ghost" | "destructive";
  };
  onDirtyChange: (isDirty: boolean) => void;
  onSaved: (set: TrainingSet) => void;
  onMissing: () => void;
  onUnauthenticated: () => void;
};

/**
 * Training Console V3 · Performance First manual set editor (aligned to 01-training-console.png):
 * - Weight (primary ~96px) & Reps (secondary ~76px) directly on Obsidiana without wrapping cards.
 * - Circular 48px −/+ tactile controls and direct numeric editing.
 * - Discrete single-line reference distinguishing current session from historical data.
 * - Centered horizontal RIR 0–5 selector with NO automatic preselection.
 * - Clean Cerámica primary CTA "Registrar serie N".
 */
export function TrainingSetEditor({
  exercise,
  sessionId,
  setNumber,
  savedSet = null,
  previousSet = null,
  submitLabel,
  secondaryAction,
  onDirtyChange,
  onSaved,
  onMissing,
  onUnauthenticated,
}: TrainingSetEditorProps) {
  const initialDraft = buildInitialSetDraft(savedSet, previousSet);
  const [draft, setDraft] = useState<TrainingSetDraft>(initialDraft);
  const [showRirHelp, setShowRirHelp] = useState(false);
  const [pending, setPending] = useState(false);
  const [errorField, setErrorField] = useState<"weight" | "reps" | "rir" | "submit" | null>(null);
  const [errorMessage, setErrorMessage] = useState("");
  const pendingRef = useRef(false);
  const baseId = useId();
  const errorId = `${baseId}-error`;
  const rirHelpId = `${baseId}-rir-help`;

  const isDirty = isSetDraftDirty(draft, initialDraft);

  useEffect(() => {
    onDirtyChange(isDirty);
  }, [isDirty, onDirtyChange]);

  useEffect(() => () => onDirtyChange(false), [onDirtyChange]);

  function updateField(field: keyof TrainingSetDraft, value: string) {
    setDraft((current) => ({ ...current, [field]: value }));
    if (errorField === field || errorField === "submit") {
      setErrorField(null);
      setErrorMessage("");
    }
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pendingRef.current) return;

    const validation = validateTrainingSetDraft(draft);
    if (!validation.ok) {
      setErrorField(validation.field);
      setErrorMessage(validation.message);
      return;
    }

    pendingRef.current = true;
    setPending(true);
    setErrorField(null);
    setErrorMessage("");

    try {
      const result = await upsertTrainingSetAction(
        sessionId,
        exercise.id,
        setNumber,
        validation.input,
      );

      if (result.status === "success") {
        onDirtyChange(false);
        onSaved(result.data);
        return;
      }

      if (result.status === "unauthenticated") {
        onUnauthenticated();
        return;
      }

      if (result.status === "not-found" || result.status === "conflict") {
        onMissing();
        return;
      }

      setErrorField("submit");
      setErrorMessage(
        result.status === "validation-error"
          ? "Revisá los valores ingresados antes de guardar la serie."
          : "No pudimos guardar esta serie. Intentá nuevamente.",
      );
    } catch {
      setErrorField("submit");
      setErrorMessage("No pudimos guardar esta serie. Intentá nuevamente.");
    } finally {
      pendingRef.current = false;
      setPending(false);
    }
  }

  const resolvedSubmitLabel =
    submitLabel ?? (savedSet ? "Guardar cambios" : `Registrar serie ${setNumber}`);

  const hasWeightError = errorField === "weight";
  const hasRepsError = errorField === "reps";
  const hasRirError = errorField === "rir";

  const circleStepperClass =
    "flex size-12 shrink-0 items-center justify-center rounded-full bg-surface text-text-primary transition-colors duration-[var(--motion-instant)] hover:bg-surface-elevated active:scale-[0.95] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none motion-reduce:active:scale-100";

  return (
    <form
      className="flex min-w-0 w-full flex-col"
      noValidate
      onSubmit={(event) => void handleSubmit(event)}
    >
      {/* Sculptural borderless Weight (primary) & Reps (secondary at 75–80%) directly on Obsidiana */}
      <div className="grid min-w-0 grid-cols-2 items-stretch gap-3 pt-5 pb-4">
        {/* Weight — Primary metric (68px on 320px, 88px on 390px, 96px on >=640px) */}
        <div className="flex min-w-0 flex-col items-center">
          <label
            className="text-[0.8125rem] font-medium leading-4 text-text-secondary"
            htmlFor={`${baseId}-weight`}
          >
            Carga
          </label>
          <div className="mt-2 flex h-[4.5rem] w-full min-w-0 items-center justify-center min-[375px]:h-[5.75rem] sm:h-[6.25rem]">
            <input
              aria-describedby={hasWeightError ? errorId : undefined}
              aria-invalid={hasWeightError}
              aria-label={`Peso en kilogramos de la serie ${setNumber}`}
              className={cn(
                "w-full min-w-0 bg-transparent text-center font-brand font-bold leading-none tabular-nums text-text-primary placeholder:text-text-muted/45 outline-none focus:text-primary [&::-webkit-inner-spin-button]:appearance-none [&::-webkit-outer-spin-button]:appearance-none",
                draft.weight.length >= 4
                  ? "text-[3.75rem] min-[375px]:text-[4.75rem] sm:text-[5.5rem]"
                  : "text-[4.25rem] min-[375px]:text-[5.5rem] sm:text-[6rem]",
                hasWeightError && "text-error",
              )}
              id={`${baseId}-weight`}
              inputMode="decimal"
              max="1000"
              min="0"
              onChange={(event) => updateField("weight", event.target.value)}
              placeholder="—"
              step="0.01"
              type="number"
              value={draft.weight}
            />
          </div>
          <span aria-hidden="true" className="mt-1.5 text-[0.8125rem] leading-4 text-text-secondary">
            kg
          </span>
          <div className="mt-3 flex items-center justify-center gap-2.5">
            <button
              aria-label={`Restar ${WEIGHT_STEP_KG} kg`}
              className={circleStepperClass}
              onClick={() => updateField("weight", stepWeightValue(draft.weight, -WEIGHT_STEP_KG))}
              type="button"
            >
              <Minus aria-hidden="true" size={18} strokeWidth={2} />
            </button>
            <button
              aria-label={`Sumar ${WEIGHT_STEP_KG} kg`}
              className={circleStepperClass}
              onClick={() => updateField("weight", stepWeightValue(draft.weight, WEIGHT_STEP_KG))}
              type="button"
            >
              <Plus aria-hidden="true" size={18} strokeWidth={2} />
            </button>
          </div>
        </div>

        {/* Reps — Secondary metric at 75–80% of Carga (52px / 68px / 74px) */}
        <div className="flex min-w-0 flex-col items-center">
          <label
            className="text-[0.8125rem] font-medium leading-4 text-text-secondary"
            htmlFor={`${baseId}-reps`}
          >
            Repeticiones
          </label>
          <div className="mt-2 flex h-[4.5rem] w-full min-w-0 items-center justify-center min-[375px]:h-[5.75rem] sm:h-[6.25rem]">
            <input
              aria-describedby={hasRepsError ? errorId : undefined}
              aria-invalid={hasRepsError}
              aria-label={`Repeticiones de la serie ${setNumber}`}
              className={cn(
                "w-full min-w-0 bg-transparent text-center font-brand text-[3.25rem] font-bold leading-none tabular-nums text-text-primary placeholder:text-text-muted/45 outline-none focus:text-primary min-[375px]:text-[4.25rem] sm:text-[4.625rem] [&::-webkit-inner-spin-button]:appearance-none [&::-webkit-outer-spin-button]:appearance-none",
                hasRepsError && "text-error",
              )}
              id={`${baseId}-reps`}
              inputMode="numeric"
              max="200"
              min="1"
              onChange={(event) => updateField("reps", event.target.value)}
              placeholder="—"
              step="1"
              type="number"
              value={draft.reps}
            />
          </div>
          <span aria-hidden="true" className="mt-1.5 text-[0.8125rem] leading-4 text-text-secondary">
            reps
          </span>
          <div className="mt-3 flex items-center justify-center gap-2.5">
            <button
              aria-label="Restar 1 repetición"
              className={circleStepperClass}
              onClick={() => updateField("reps", stepRepsValue(draft.reps, -1))}
              type="button"
            >
              <Minus aria-hidden="true" size={18} strokeWidth={2} />
            </button>
            <button
              aria-label="Sumar 1 repetición"
              className={circleStepperClass}
              onClick={() => updateField("reps", stepRepsValue(draft.reps, 1))}
              type="button"
            >
              <Plus aria-hidden="true" size={18} strokeWidth={2} />
            </button>
          </div>
        </div>
      </div>

      {/* Discrete centered single-line reference distinguishing current session from history */}
      <div className="flex items-center justify-center gap-1.5 border-b border-border/50 pb-5 pt-1.5 text-[0.8125rem] text-text-secondary tabular-nums">
        <History aria-hidden="true" className="shrink-0 text-text-muted" size={14} strokeWidth={1.85} />
        {previousSet && !savedSet ? (
          <span>
            En esta sesión: {previousSet.peso} kg × {previousSet.repeticiones} ·{" "}
            {previousSet.rir !== null ? `RIR ${previousSet.rir}` : "Sin RIR"}
          </span>
        ) : (
          <span>Descanso objetivo: {exercise.descansoObjetivoSegundos} s</span>
        )}
      </div>

      {/* Centered horizontal RIR selector without preselection */}
      <fieldset
        aria-describedby={hasRirError ? errorId : undefined}
        className="min-w-0 pt-5"
      >
        <legend className="sr-only">RIR opcional: ¿Cuántas más podías hacer?</legend>
        <p className="text-center text-[0.9375rem] font-semibold leading-5 text-text-primary">
          ¿Cuántas más podías hacer?
        </p>

        <div
          aria-label={`Seleccionar RIR opcional de la serie ${setNumber}`}
          className="mt-3.5 grid min-w-0 w-full grid-cols-6 gap-1.5"
          role="group"
        >
          {RIR_VALUES.map((value) => {
            const selected = draft.rir === String(value);
            return (
              <button
                aria-label={`RIR ${value}`}
                aria-pressed={selected}
                className={cn(
                  "min-h-12 min-w-0 rounded-control-sm font-brand text-[0.9375rem] font-bold tabular-nums transition-colors duration-[var(--motion-instant)] ease-[var(--ease-precise)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none",
                  selected
                    ? "bg-thermal-accent/20 text-text-primary ring-1 ring-thermal-accent"
                    : "bg-surface text-text-primary/90 hover:bg-surface-elevated",
                )}
                key={value}
                onClick={() => updateField("rir", selected ? "" : String(value))}
                type="button"
              >
                {value}
              </button>
            );
          })}
        </div>

        <div className="mt-2.5 flex justify-center">
          <button
            aria-controls={rirHelpId}
            aria-expanded={showRirHelp}
            aria-label="Qué significa RIR"
            className="inline-flex min-h-8 items-center rounded-control-sm px-2 text-[0.8125rem] text-text-secondary transition-colors hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
            onClick={() => setShowRirHelp((current) => !current)}
            type="button"
          >
            RIR · Opcional
          </button>
        </div>

        {showRirHelp ? (
          <p
            className="mt-1.5 rounded-control-sm bg-surface px-3 py-2 text-center text-[0.8125rem] leading-5 text-text-secondary"
            id={rirHelpId}
            role="note"
          >
            0 significa que llegaste al límite; 2 significa que podías hacer dos repeticiones más. Objetivo: RIR {exercise.rirObjetivoMinimo}–{exercise.rirObjetivoMaximo}.
          </p>
        ) : null}
      </fieldset>

      {errorMessage ? (
        <p
          className="mt-3 rounded-control-sm bg-error/10 px-3 py-2 text-center text-[0.875rem] leading-5 text-error"
          id={errorId}
          role="alert"
        >
          {errorMessage}
        </p>
      ) : null}

      <div className="mt-4 flex min-w-0 flex-col gap-2">
        <Button fullWidth isLoading={pending} size="lg" type="submit">
          {resolvedSubmitLabel}
        </Button>
        {secondaryAction ? (
          <Button
            disabled={pending}
            fullWidth
            onClick={secondaryAction.onClick}
            size="md"
            variant={secondaryAction.variant ?? "secondary"}
          >
            {secondaryAction.label}
          </Button>
        ) : null}
      </div>
    </form>
  );
}
