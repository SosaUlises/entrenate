import type { InputHTMLAttributes } from "react";
import { forwardRef } from "react";
import { cn } from "@/lib/class-names";

type InputProps = InputHTMLAttributes<HTMLInputElement> & {
  hasError?: boolean;
};

export const Input = forwardRef<HTMLInputElement, InputProps>(
  ({ className, hasError = false, ...props }, ref) => (
    <input
      className={cn(
        "min-h-[3.25rem] w-full rounded-control border bg-surface-interactive px-4 text-base leading-6 text-text-primary caret-thermal-accent outline-none transition-[background-color,border-color] duration-[var(--motion-standard)] ease-[var(--ease-precise)] placeholder:text-text-muted disabled:cursor-not-allowed disabled:border-border disabled:bg-surface disabled:text-text-muted disabled:opacity-75 read-only:border-border read-only:bg-surface read-only:text-text-secondary motion-reduce:transition-none",
        hasError
          ? "border-error hover:border-error focus:border-error focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-error"
          : "border-border-control hover:border-text-muted disabled:hover:border-border read-only:hover:border-border focus:border-focus focus:bg-surface-interactive focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus",
        className,
      )}
      ref={ref}
      {...props}
    />
  ),
);

Input.displayName = "Input";
