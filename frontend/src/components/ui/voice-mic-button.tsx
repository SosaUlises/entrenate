"use client";

import { Mic, MicOff, RotateCcw, Square, X } from "lucide-react";
import { cn } from "@/lib/class-names";
import { Spinner } from "./spinner";

export const VOICE_MIC_STATES = [
  "available",
  "listening",
  "processing",
  "responding",
  "waitingConfirmation",
  "error",
  "disabled",
] as const;

export type VoiceMicState = (typeof VOICE_MIC_STATES)[number];
export type VoiceMicSize = "compact" | "primary" | "immersive";

export type VoiceMicButtonProps = {
  /** Override accessible name for the primary circular button. */
  ariaLabel?: string;
  /** Accessible name for the optional companion cancel-capture button. */
  cancelAriaLabel?: string;
  className?: string;
  /** Called to discard an active capture without sending (listening state). */
  onCancelCapture?: () => void;
  /** Optional generic fallback press handler when state-specific handler is omitted. */
  onPress?: () => void;
  /** Called in error state to retry voice capture. */
  onRetry?: () => void;
  /** Called in available (or waitingConfirmation if allowed) to start capture. */
  onStartListening?: () => void;
  /** Called in listening state to end capture and send. */
  onStopListening?: () => void;
  /** Called in responding state to stop audio playback without canceling confirmed mutations. */
  onStopResponding?: () => void;
  size?: VoiceMicSize;
  state: VoiceMicState;
};

const sizeClasses: Record<VoiceMicSize, { button: string; icon: number; spinner: string }> = {
  compact: { button: "size-11", icon: 20, spinner: "size-5" },
  primary: { button: "size-14", icon: 24, spinner: "size-6" },
  immersive: { button: "size-[4.75rem]", icon: 30, spinner: "size-7" },
};

const defaultAriaLabels: Record<VoiceMicState, string> = {
  available: "Iniciar escucha",
  listening: "Terminar captura",
  processing: "Procesando captura de voz",
  responding: "Detener respuesta",
  waitingConfirmation: "Esperando confirmación; tocar para hablar, no confirma la acción",
  error: "Reintentar captura por voz",
  disabled: "Captura por voz no disponible",
};

const stateClasses: Record<VoiceMicState, string> = {
  available:
    "border-transparent bg-primary text-primary-foreground hover:bg-[color-mix(in_srgb,var(--primary)_92%,var(--background))] active:bg-primary-pressed focus-visible:outline-focus",
  listening:
    "border-transparent bg-thermal-accent text-primary-foreground ring-2 ring-thermal-accent ring-offset-2 ring-offset-background hover:bg-[color-mix(in_srgb,var(--thermal-accent)_90%,var(--background))] active:bg-[color-mix(in_srgb,var(--thermal-accent)_82%,var(--background))] focus-visible:outline-focus",
  processing:
    "border-border-strong bg-surface-elevated text-text-primary cursor-wait focus-visible:outline-focus",
  responding:
    "border-border-strong bg-surface-elevated text-primary hover:bg-surface-active active:bg-surface-interactive focus-visible:outline-focus",
  waitingConfirmation:
    "border-thermal-accent/70 bg-surface-elevated text-text-primary hover:bg-surface-active active:bg-surface-interactive focus-visible:outline-focus",
  error:
    "border-error/55 bg-[color-mix(in_srgb,var(--error)_12%,var(--background))] text-error hover:border-error/75 hover:bg-[color-mix(in_srgb,var(--error)_18%,var(--background))] focus-visible:outline-error",
  disabled:
    "border-border bg-surface-active text-text-muted cursor-not-allowed",
};

export function VoiceMicButton({
  ariaLabel,
  cancelAriaLabel = "Cancelar captura",
  className,
  onCancelCapture,
  onPress,
  onRetry,
  onStartListening,
  onStopListening,
  onStopResponding,
  size = "primary",
  state,
}: VoiceMicButtonProps) {
  const dims = sizeClasses[size];
  const isDisabled = state === "disabled" || state === "processing";
  const resolvedLabel = ariaLabel ?? defaultAriaLabels[state];

  function handlePrimaryClick() {
    if (isDisabled) return;
    switch (state) {
      case "available":
      case "waitingConfirmation":
        (onStartListening ?? onPress)?.();
        break;
      case "listening":
        (onStopListening ?? onPress)?.();
        break;
      case "responding":
        (onStopResponding ?? onPress)?.();
        break;
      case "error":
        (onRetry ?? onPress)?.();
        break;
    }
  }

  function renderIcon() {
    switch (state) {
      case "available":
      case "waitingConfirmation":
        return <Mic aria-hidden="true" size={dims.icon} strokeWidth={2} />;
      case "listening":
        return (
          <Square
            aria-hidden="true"
            className="fill-current"
            size={Math.round(dims.icon * 0.78)}
            strokeWidth={2}
          />
        );
      case "processing":
        return <Spinner className={dims.spinner} label="Procesando" />;
      case "responding":
        return (
          <Square
            aria-hidden="true"
            className="fill-current"
            size={Math.round(dims.icon * 0.78)}
            strokeWidth={2}
          />
        );
      case "error":
        return <RotateCcw aria-hidden="true" size={dims.icon} strokeWidth={2} />;
      case "disabled":
        return <MicOff aria-hidden="true" size={dims.icon} strokeWidth={2} />;
    }
  }

  const hasCancelSlot = Boolean(onCancelCapture);
  const showCancelCapture = state === "listening" && hasCancelSlot;

  const primaryButton = (
    <button
      aria-busy={state === "processing" || undefined}
      aria-label={resolvedLabel}
      aria-pressed={state === "listening" ? true : undefined}
      className={cn(
        "relative inline-flex shrink-0 items-center justify-center rounded-full border transition-[background-color,border-color,color,transform] duration-[var(--motion-standard)] ease-[var(--ease-precise)] active:scale-[0.98] focus-visible:outline-2 focus-visible:outline-offset-2 disabled:active:scale-100 motion-reduce:transition-none motion-reduce:active:scale-100",
        dims.button,
        stateClasses[state],
      )}
      data-voice-state={state}
      disabled={isDisabled}
      onClick={handlePrimaryClick}
      type="button"
    >
      {renderIcon()}
      {state === "waitingConfirmation" ? (
        <span
          aria-hidden="true"
          className="absolute -right-0.5 -top-0.5 size-3 rounded-full border-2 border-background bg-thermal-accent"
        />
      ) : null}
    </button>
  );

  if (!hasCancelSlot) {
    return (
      <div className={cn("inline-flex items-center justify-center", className)}>
        {primaryButton}
      </div>
    );
  }

  return (
    <div
      className={cn(
        "inline-grid grid-cols-[2.75rem_auto_2.75rem] items-center justify-items-center gap-3",
        className,
      )}
    >
      <span aria-hidden="true" className="size-11 shrink-0" />
      {primaryButton}
      {showCancelCapture ? (
        <button
          aria-label={cancelAriaLabel}
          className="inline-flex size-11 shrink-0 items-center justify-center rounded-full border border-border-strong bg-surface-elevated text-text-secondary transition-[background-color,color,transform] duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-active hover:text-text-primary active:scale-[0.98] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none motion-reduce:active:scale-100"
          onClick={onCancelCapture}
          type="button"
        >
          <X aria-hidden="true" size={20} strokeWidth={2} />
        </button>
      ) : (
        <span aria-hidden="true" className="size-11 shrink-0" />
      )}
    </div>
  );
}
