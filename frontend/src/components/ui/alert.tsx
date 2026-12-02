import {
  AlertCircle,
  AlertTriangle,
  CheckCircle2,
  Info,
  type LucideIcon,
} from "lucide-react";
import type { ReactNode } from "react";
import { cn } from "@/lib/class-names";

export type AlertVariant = "error" | "info" | "success" | "warning";

type AlertProps = {
  children: ReactNode;
  className?: string;
  title?: string;
  variant?: AlertVariant;
};

const variantClasses: Record<AlertVariant, string> = {
  error:
    "border-error/45 bg-[color-mix(in_srgb,var(--error)_8%,var(--surface-elevated))]",
  info:
    "border-info/45 bg-[color-mix(in_srgb,var(--info)_8%,var(--surface-elevated))]",
  success:
    "border-success/45 bg-[color-mix(in_srgb,var(--success)_8%,var(--surface-elevated))]",
  warning:
    "border-warning/45 bg-[color-mix(in_srgb,var(--warning)_8%,var(--surface-elevated))]",
};

const accentClasses: Record<AlertVariant, string> = {
  error: "text-error",
  info: "text-info",
  success: "text-success",
  warning: "text-warning",
};

const variantIcons: Record<AlertVariant, LucideIcon> = {
  error: AlertCircle,
  info: Info,
  success: CheckCircle2,
  warning: AlertTriangle,
};

export function Alert({
  children,
  className,
  title,
  variant = "info",
}: AlertProps) {
  const Icon = variantIcons[variant];

  return (
    <div
      className={cn(
        "flex items-start gap-3 rounded-control border px-4 py-3 text-sm leading-6 text-text-primary",
        variantClasses[variant],
        className,
      )}
      role={variant === "error" ? "alert" : "status"}
    >
      <Icon
        aria-hidden="true"
        className={cn("mt-0.5 size-[1.125rem] shrink-0", accentClasses[variant])}
        strokeWidth={2}
      />
      <div className="min-w-0 flex-1">
        {title ? (
          <p className={cn("font-semibold", accentClasses[variant])}>{title}</p>
        ) : null}
        <div className={title ? "mt-1 text-text-secondary" : "text-text-primary"}>
          {children}
        </div>
      </div>
    </div>
  );
}
