import type { ButtonHTMLAttributes, ReactNode } from "react";
import { cn } from "@/lib/class-names";
import { Spinner } from "./spinner";

export type ButtonVariant = "primary" | "secondary" | "outline" | "ghost" | "destructive";
export type ButtonSize = "sm" | "md" | "lg" | "xl";

type ButtonProps = ButtonHTMLAttributes<HTMLButtonElement> & {
  fullWidth?: boolean;
  isLoading?: boolean;
  size?: ButtonSize;
  variant?: ButtonVariant;
};

const variantClasses: Record<ButtonVariant, string> = {
  primary:
    "border border-transparent bg-primary text-primary-foreground hover:bg-[color-mix(in_srgb,var(--primary)_92%,var(--background))] active:bg-primary-pressed focus-visible:outline-focus [&_svg]:text-primary-foreground",
  secondary:
    "border border-border-strong bg-surface-elevated text-text-primary hover:bg-surface-active active:bg-surface-interactive focus-visible:outline-focus",
  outline:
    "border border-border-strong bg-transparent text-text-primary hover:bg-surface-interactive active:bg-surface-active focus-visible:outline-focus",
  ghost:
    "border border-transparent bg-transparent text-text-secondary hover:bg-surface-interactive hover:text-text-primary active:bg-surface-active focus-visible:outline-focus",
  destructive:
    "border border-error/45 bg-[color-mix(in_srgb,var(--error)_12%,var(--background))] text-error hover:border-error/65 hover:bg-[color-mix(in_srgb,var(--error)_18%,var(--background))] active:bg-[color-mix(in_srgb,var(--error)_22%,var(--background))] focus-visible:outline-error [&_svg]:text-error",
};

const sizeClasses: Record<ButtonSize, string> = {
  sm: "min-h-11 px-3.5 text-sm [&_svg]:size-[1.125rem]",
  md: "min-h-12 px-5 text-sm [&_svg]:size-[1.125rem]",
  lg: "min-h-14 px-6 text-base [&_svg]:size-5",
  xl: "min-h-16 px-7 text-base [&_svg]:size-[1.375rem]",
};

export function buttonClassName({
  className,
  fullWidth = false,
  size = "md",
  variant = "primary",
}: {
  className?: string;
  fullWidth?: boolean;
  size?: ButtonSize;
  variant?: ButtonVariant;
} = {}): string {
  return cn(
    "inline-flex items-center justify-center gap-2 rounded-control font-semibold transition-[background-color,border-color,color,transform] duration-[var(--motion-standard)] ease-[var(--ease-precise)] active:scale-[0.98] focus-visible:outline-2 focus-visible:outline-offset-2 disabled:cursor-not-allowed disabled:border-border disabled:bg-surface-active disabled:text-text-muted disabled:opacity-100 disabled:active:scale-100 disabled:[&_svg]:text-text-muted motion-reduce:transition-none motion-reduce:active:scale-100 [&_svg]:shrink-0",
    sizeClasses[size],
    variantClasses[variant],
    fullWidth && "w-full",
    className,
  );
}

export function Button({
  children,
  className,
  disabled,
  fullWidth = false,
  isLoading = false,
  size = "md",
  type = "button",
  variant = "primary",
  ...props
}: ButtonProps) {
  const content: ReactNode = isLoading ? (
    <>
      <Spinner />
      <span>{children}</span>
    </>
  ) : (
    children
  );

  return (
    <button
      aria-busy={isLoading || undefined}
      className={buttonClassName({ className, fullWidth, size, variant })}
      disabled={disabled || isLoading}
      type={type}
      {...props}
    >
      {content}
    </button>
  );
}
