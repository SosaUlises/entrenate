import { Check } from "lucide-react";
import type { ButtonHTMLAttributes, ReactNode } from "react";
import { cn } from "@/lib/class-names";

export type ChipVariant = "filter" | "suggestion";

type ChipClassNameOptions = {
  className?: string;
  selected?: boolean;
  variant?: ChipVariant;
};

export function chipClassName({
  className,
  selected = false,
  variant = "filter",
}: ChipClassNameOptions = {}) {
  const isFilter = variant === "filter";

  return cn(
    "inline-flex min-h-11 items-center justify-center gap-2 rounded-full border px-4 text-sm font-semibold transition-[background-color,border-color,color,transform] duration-[var(--motion-standard)] ease-[var(--ease-precise)] active:scale-[0.98] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus disabled:cursor-not-allowed disabled:border-border disabled:bg-surface disabled:text-text-muted disabled:opacity-65 disabled:active:scale-100 motion-reduce:transition-none motion-reduce:active:scale-100 [&_svg]:size-4 [&_svg]:shrink-0",
    isFilter
      ? selected
        ? "border-primary bg-primary text-primary-foreground hover:bg-[color-mix(in_srgb,var(--primary)_92%,var(--background))] active:bg-primary-pressed"
        : "border-border bg-surface-interactive text-text-secondary hover:border-border-strong hover:text-text-primary active:bg-surface-active"
      : "border-border-strong bg-surface-elevated text-text-primary hover:bg-surface-active active:bg-surface-interactive",
    className,
  );
}

type ChipProps = ButtonHTMLAttributes<HTMLButtonElement> & {
  icon?: ReactNode;
  selected?: boolean;
  showCheck?: boolean;
  variant?: ChipVariant;
};

export function Chip({
  children,
  className,
  disabled,
  icon,
  selected = false,
  showCheck = true,
  type = "button",
  variant = "filter",
  ...props
}: ChipProps) {
  const isFilter = variant === "filter";

  return (
    <button
      aria-pressed={isFilter ? selected : undefined}
      className={chipClassName({ className, selected, variant })}
      disabled={disabled}
      type={type}
      {...props}
    >
      {isFilter && selected && showCheck ? (
        <Check aria-hidden="true" strokeWidth={2.5} />
      ) : (
        icon
      )}
      <span>{children}</span>
    </button>
  );
}
