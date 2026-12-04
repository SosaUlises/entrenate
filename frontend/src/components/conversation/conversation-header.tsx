"use client";

import { ArrowLeft, X } from "lucide-react";
import type { ReactNode } from "react";
import {
  CoachEyes,
  type CoachExpression,
  type CoachOperationalState,
} from "@/components/ui/coach-eyes";
import { cn } from "@/lib/class-names";

export type ConversationHeaderProps = {
  /** Optional real action rendered on the right slot. Omit if no real action exists. */
  action?: ReactNode;
  backIcon?: "back" | "close";
  backLabel?: string;
  className?: string;
  /** Resource context shown beneath the Coach presence (e.g. exercise name). */
  contextLabel?: string;
  expression?: CoachExpression;
  onBack: () => void;
  operationalState?: CoachOperationalState;
  titleId?: string;
};

export function ConversationHeader({
  action,
  backIcon = "back",
  backLabel = "Volver",
  className,
  contextLabel,
  expression = "neutral",
  onBack,
  operationalState = "available",
  titleId,
}: ConversationHeaderProps) {
  const BackIcon = backIcon === "close" ? X : ArrowLeft;

  return (
    <header
      className={cn(
        "border-b border-border/70 bg-background px-4 pt-[max(0.625rem,env(safe-area-inset-top))] pb-2.5 min-[360px]:px-5",
        className,
      )}
    >
      <div className="grid grid-cols-[2.75rem_minmax(0,1fr)_2.75rem] items-center gap-2">
        <button
          aria-label={backLabel}
          className="flex size-11 items-center justify-center rounded-control-sm text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
          onClick={onBack}
          type="button"
        >
          <BackIcon aria-hidden="true" size={20} strokeWidth={2} />
        </button>

        <div className="flex min-w-0 flex-col items-center justify-center">
          <CoachEyes
            ambientMotion
            expression={expression}
            operationalState={operationalState}
            size={48}
          />
          {contextLabel ? (
            <h2
              className="mt-0.5 max-w-full truncate text-center text-[0.8125rem] font-semibold leading-4 text-text-secondary"
              id={titleId}
              title={contextLabel}
            >
              {contextLabel}
            </h2>
          ) : null}
        </div>

        <div className="flex size-11 items-center justify-end">{action}</div>
      </div>
    </header>
  );
}
