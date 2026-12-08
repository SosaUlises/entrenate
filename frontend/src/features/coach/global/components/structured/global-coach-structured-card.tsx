"use client";

import { ArrowRight } from "lucide-react";
import Link from "next/link";
import type { ReactNode } from "react";
import { cn } from "@/lib/class-names";
import type {
  GlobalCoachHandoff,
  GlobalCoachStructuredMetric,
} from "../../types/global-coach.types";
import { isCompactMetricValue } from "../../utils/global-coach-structured";
import { isAllowedGlobalCoachRoute } from "../../utils/global-coach-validation";

export type StructuredCardEyebrowTone = "muted" | "thermal" | "warning" | "success";

const EYEBROW_TONE_CLASSES: Record<StructuredCardEyebrowTone, string> = {
  muted: "text-text-muted",
  thermal: "text-thermal-accent",
  warning: "text-warning",
  success: "text-success",
};

export type GlobalCoachStructuredCardProps = {
  eyebrow: string;
  eyebrowTone?: StructuredCardEyebrowTone;
  title: string;
  subtitle?: string | null;
  badge?: ReactNode;
  children?: ReactNode;
  footer?: ReactNode;
  className?: string;
};

export function GlobalCoachStructuredCard({
  eyebrow,
  eyebrowTone = "muted",
  title,
  subtitle,
  badge,
  children,
  footer,
  className,
}: GlobalCoachStructuredCardProps) {
  return (
    <section
      className={cn(
        "w-full rounded-card border border-border bg-surface-elevated p-4",
        className,
      )}
    >
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p
          className={cn(
            "text-[0.8125rem] font-semibold leading-5",
            EYEBROW_TONE_CLASSES[eyebrowTone],
          )}
        >
          {eyebrow}
        </p>
        {badge}
      </div>

      <h3 className="mt-1 break-words font-brand text-[1.125rem] font-semibold leading-[1.28] text-text-primary">
        {title}
      </h3>

      {subtitle ? (
        <p className="mt-1 break-words text-sm leading-5 text-text-secondary">
          {subtitle}
        </p>
      ) : null}

      {children ? <div className="mt-3.5">{children}</div> : null}

      {footer ? (
        <div className="mt-3.5 border-t border-border/60 pt-1.5">{footer}</div>
      ) : null}
    </section>
  );
}

/**
 * Open, borderless metrics grid directly on the Grafito card surface.
 * Protagonist value on top (Space Grotesk tabular 24–26px), secondary label beneath (Manrope 12–13px).
 */
export function StructuredMetricsGrid({
  metrics,
  columns = 2,
}: {
  metrics: readonly GlobalCoachStructuredMetric[];
  columns?: 2 | 3;
}) {
  if (metrics.length === 0) return null;

  return (
    <dl
      className={cn(
        "grid gap-x-4 gap-y-3.5",
        columns === 3 ? "grid-cols-3" : "grid-cols-2",
      )}
    >
      {metrics.map((metric, idx) => {
        const isCompact = isCompactMetricValue(metric.value);
        const spanFull = columns === 2 && !isCompact;

        return (
          <div
            className={cn("min-w-0", spanFull && "col-span-2")}
            key={`${metric.label}-${idx}`}
          >
            <dd
              className={cn(
                "break-words text-text-primary",
                isCompact
                  ? columns === 3
                    ? "font-brand text-[1.375rem] font-bold leading-[1.15] tabular-data sm:text-[1.5rem]"
                    : "font-brand text-[1.5rem] font-bold leading-[1.15] tabular-data sm:text-[1.625rem]"
                  : "text-base font-semibold leading-5",
              )}
            >
              {metric.value}
            </dd>
            <dt className="mt-0.5 break-words text-[0.75rem] font-medium leading-4 text-text-muted sm:text-[0.8125rem]">
              {metric.label}
            </dt>
          </div>
        );
      })}
    </dl>
  );
}

export function GlobalCoachHandoffLink({
  handoff,
  variant = "standalone",
}: {
  handoff: GlobalCoachHandoff;
  variant?: "footer" | "standalone";
}) {
  if (!isAllowedGlobalCoachRoute(handoff.route)) {
    return null;
  }

  if (variant === "footer") {
    return (
      <Link
        className="inline-flex min-h-11 items-center gap-1.5 rounded-control-sm text-sm font-semibold text-text-primary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:text-thermal-accent focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
        href={handoff.route}
      >
        <span>{handoff.label}</span>
        <ArrowRight aria-hidden="true" size={16} strokeWidth={2} />
      </Link>
    );
  }

  return (
    <div>
      <Link
        className="inline-flex min-h-11 items-center gap-1.5 rounded-control-sm border border-border bg-surface-elevated px-4 text-sm font-semibold text-text-primary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:border-border-strong hover:bg-surface-active focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
        href={handoff.route}
      >
        <span>{handoff.label}</span>
        <ArrowRight aria-hidden="true" size={16} strokeWidth={2} />
      </Link>
    </div>
  );
}
