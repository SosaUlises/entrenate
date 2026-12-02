"use client";

import { ArrowUp } from "lucide-react";
import {
  useEffect,
  useId,
  useRef,
  type FormEvent,
  type KeyboardEvent,
  type ReactNode,
  type RefObject,
} from "react";
import { Spinner } from "@/components/ui/spinner";
import { cn } from "@/lib/class-names";

const MAX_TEXTAREA_HEIGHT_PX = 144;

export type ConversationComposerProps = {
  className?: string;
  disabled?: boolean;
  errorMessage?: string | null;
  inputLabel?: string;
  inputRef?: RefObject<HTMLTextAreaElement | null>;
  isSending?: boolean;
  maxLength?: number;
  onChange: (value: string) => void;
  onSubmit: () => void;
  placeholder?: string;
  sendLabel?: string;
  /** Optional future slot for voice control (03.D); omitted when voice is unavailable. */
  trailingSlot?: ReactNode;
  value: string;
};

export function ConversationComposer({
  className,
  disabled = false,
  errorMessage,
  inputLabel = "Tu consulta",
  inputRef,
  isSending = false,
  maxLength = 500,
  onChange,
  onSubmit,
  placeholder = "Escribí tu consulta...",
  sendLabel = "Enviar consulta",
  trailingSlot,
  value,
}: ConversationComposerProps) {
  const internalRef = useRef<HTMLTextAreaElement>(null);
  const textareaRef = inputRef ?? internalRef;
  const textareaId = useId();

  const trimmed = value.trim();
  const isTooLong = value.length > maxLength;
  const isNearLimit = !isTooLong && value.length >= Math.floor(maxLength * 0.85);
  const showCounter = value.length > 0;
  const canSubmit = trimmed.length > 0 && !isTooLong && !isSending && !disabled;

  // Bounded auto-grow with internal scroll past max height.
  useEffect(() => {
    const el = textareaRef.current;
    if (!el) return;
    el.style.height = "auto";
    const nextHeight = Math.min(el.scrollHeight, MAX_TEXTAREA_HEIGHT_PX);
    el.style.height = `${nextHeight}px`;
    el.style.overflowY =
      el.scrollHeight > MAX_TEXTAREA_HEIGHT_PX ? "auto" : "hidden";
  }, [textareaRef, value]);

  function handleFormSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!canSubmit) return;
    onSubmit();
  }

  function handleKeyDown(event: KeyboardEvent<HTMLTextAreaElement>) {
    if (event.key !== "Enter" || event.shiftKey) return;
    if (event.nativeEvent.isComposing || event.keyCode === 229) return;

    event.preventDefault();
    if (canSubmit) {
      onSubmit();
    }
  }

  const counterId = `${textareaId}-counter`;
  const errorId = `${textareaId}-error`;
  const activeError = isTooLong
    ? `La consulta no puede superar los ${maxLength} caracteres.`
    : errorMessage;
  const describedBy = activeError ? `${counterId} ${errorId}` : counterId;

  return (
    <form
      aria-busy={isSending}
      className={cn("w-full", className)}
      noValidate
      onSubmit={handleFormSubmit}
    >
      <label className="sr-only" htmlFor={textareaId}>
        {inputLabel}
      </label>

      <div
        className={cn(
          "flex items-end gap-2 rounded-container border bg-surface-elevated p-2 pl-4 transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] motion-reduce:transition-none",
          isTooLong
            ? "border-error"
            : "border-border-control focus-within:border-focus",
        )}
      >
        <textarea
          aria-describedby={describedBy}
          aria-invalid={isTooLong || undefined}
          className="max-h-36 min-h-11 w-full min-w-0 resize-none bg-transparent py-2.5 text-base leading-[1.5] text-text-primary caret-thermal-accent outline-none placeholder:text-text-muted disabled:cursor-wait disabled:opacity-65"
          disabled={disabled || isSending}
          id={textareaId}
          onChange={(event) => onChange(event.target.value)}
          onKeyDown={handleKeyDown}
          placeholder={placeholder}
          ref={textareaRef}
          rows={1}
          value={value}
        />

        {trailingSlot}

        <button
          aria-label={isSending ? "Enviando consulta" : sendLabel}
          className={cn(
            "flex size-11 shrink-0 items-center justify-center rounded-full transition-[background-color,color,transform] duration-[var(--motion-standard)] ease-[var(--ease-precise)] active:scale-[0.98] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none motion-reduce:active:scale-100",
            canSubmit
              ? "bg-primary text-primary-foreground hover:bg-[color-mix(in_srgb,var(--primary)_92%,var(--background))] active:bg-primary-pressed"
              : "cursor-not-allowed bg-surface-active text-text-muted",
          )}
          disabled={!canSubmit}
          type="submit"
        >
          {isSending ? (
            <Spinner className="size-4 text-text-muted" label="Enviando consulta" />
          ) : (
            <ArrowUp aria-hidden="true" size={20} strokeWidth={2.25} />
          )}
        </button>
      </div>

      <div className="mt-1.5 flex min-h-5 items-start justify-between gap-3 px-1">
        <div className="min-w-0 flex-1">
          {activeError ? (
            <p
              className="text-[0.8125rem] leading-5 text-error"
              id={errorId}
              role="alert"
            >
              {activeError}
            </p>
          ) : null}
        </div>
        <span
          className={cn(
            "shrink-0 text-[0.8125rem] tabular-data",
            !showCounter
              ? "sr-only"
              : isTooLong
                ? "font-semibold text-error"
                : isNearLimit
                  ? "font-semibold text-warning"
                  : "font-medium text-text-muted",
          )}
          id={counterId}
        >
          {value.length}/{maxLength}
        </span>
      </div>
    </form>
  );
}
