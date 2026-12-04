"use client";

import type { ReactNode } from "react";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Chip } from "@/components/ui/chip";
import { CoachEyes } from "@/components/ui/coach-eyes";
import { cn } from "@/lib/class-names";

export type UserMessageProps = {
  className?: string;
  content: string;
  status?: "sent" | "sending" | "error";
};

export function UserMessage({
  className,
  content,
  status = "sent",
}: UserMessageProps) {
  return (
    <div className={cn("flex flex-col items-end gap-1", className)}>
      <div
        className={cn(
          "w-fit max-w-[86%] rounded-card bg-surface-interactive px-3.5 py-2.5 text-base leading-[1.5] whitespace-pre-wrap break-words text-text-primary",
          status === "error" && "border border-error/50",
        )}
      >
        {content}
      </div>
      {status === "sending" ? (
        <span className="pr-1 text-[0.8125rem] font-medium leading-5 text-text-muted">
          Enviando...
        </span>
      ) : status === "error" ? (
        <span className="pr-1 text-[0.8125rem] font-medium leading-5 text-error">
          No se pudo enviar
        </span>
      ) : null}
    </div>
  );
}

export type CoachMessageProps = {
  children: ReactNode;
  className?: string;
  metadata?: string;
  /** Compact static CoachEyes at the start of the intervention (32px). */
  showEyes?: boolean;
  /** Optional structured card/block provided by an authorized consumer. */
  structuredContent?: ReactNode;
};

export function CoachMessage({
  children,
  className,
  metadata,
  showEyes = true,
  structuredContent,
}: CoachMessageProps) {
  return (
    <div className={cn("flex flex-col items-start gap-2.5", className)}>
      {showEyes ? (
        <CoachEyes
          ambientMotion={false}
          expression="neutral"
          operationalState="available"
          size={32}
        />
      ) : null}
      <div className="w-full min-w-0 break-words text-base font-normal leading-[1.6] text-text-primary">
        {children}
      </div>
      {structuredContent ? (
        <div className="w-full min-w-0">{structuredContent}</div>
      ) : null}
      {metadata ? (
        <p className="text-[0.8125rem] font-medium leading-5 text-text-muted">
          {metadata}
        </p>
      ) : null}
    </div>
  );
}

export type ConversationProcessingProps = {
  className?: string;
  label?: string;
};

export function ConversationProcessing({
  className,
  label = "Analizando tu consulta...",
}: ConversationProcessingProps) {
  return (
    <div
      aria-live="polite"
      className={cn("flex items-center gap-3 py-1", className)}
      role="status"
    >
      <CoachEyes
        ambientMotion={false}
        expression="concentration"
        operationalState="processing"
        size={32}
      />
      <span className="text-sm font-medium leading-5 text-text-secondary">
        {label}
      </span>
    </div>
  );
}

export type ConversationErrorProps = {
  className?: string;
  isRetrying?: boolean;
  message: string;
  onRetry?: () => void;
  retryLabel?: string;
};

export function ConversationError({
  className,
  isRetrying = false,
  message,
  onRetry,
  retryLabel = "Reintentar",
}: ConversationErrorProps) {
  return (
    <div className={cn("space-y-3", className)}>
      <Alert variant="error">{message}</Alert>
      {onRetry ? (
        <div>
          <Button
            isLoading={isRetrying}
            onClick={onRetry}
            size="sm"
            variant="secondary"
          >
            {isRetrying ? "Reintentando..." : retryLabel}
          </Button>
        </div>
      ) : null}
    </div>
  );
}

export type ConversationSuggestion = {
  id: string;
  label: string;
  query: string;
};

export type ConversationEmptyStateProps = {
  className?: string;
  description: string;
  disabled?: boolean;
  ephemeralNotice?: string;
  onSelectSuggestion?: (suggestion: ConversationSuggestion) => void;
  suggestions?: readonly ConversationSuggestion[];
  title: string;
};

export function ConversationEmptyState({
  className,
  description,
  disabled = false,
  ephemeralNotice,
  onSelectSuggestion,
  suggestions,
  title,
}: ConversationEmptyStateProps) {
  return (
    <div
      className={cn(
        "flex flex-col items-center px-1 pt-4 pb-2 text-center sm:pt-8",
        className,
      )}
    >
      <h3 className="font-brand text-[1.375rem] font-semibold leading-[1.25] text-text-primary">
        {title}
      </h3>
      <p className="mt-2 max-w-md text-[0.9375rem] font-medium leading-6 text-text-secondary">
        {description}
      </p>

      {suggestions && suggestions.length > 0 && onSelectSuggestion ? (
        <div className="mt-6 flex flex-wrap justify-center gap-2">
          {suggestions.slice(0, 3).map((suggestion) => (
            <Chip
              disabled={disabled}
              key={suggestion.id}
              onClick={() => onSelectSuggestion(suggestion)}
              variant="suggestion"
            >
              {suggestion.label}
            </Chip>
          ))}
        </div>
      ) : null}

      {ephemeralNotice ? (
        <p className="mt-6 max-w-sm text-[0.8125rem] leading-5 text-text-muted">
          {ephemeralNotice}
        </p>
      ) : null}
    </div>
  );
}
