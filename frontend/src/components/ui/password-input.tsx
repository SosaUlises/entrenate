"use client";

import type { ComponentPropsWithoutRef } from "react";
import { useId, useState } from "react";
import { Eye, EyeOff } from "lucide-react";
import { cn } from "@/lib/class-names";
import { Input } from "./input";

type PasswordInputProps = Omit<ComponentPropsWithoutRef<typeof Input>, "type">;

export function PasswordInput({
  className,
  disabled,
  id,
  ...props
}: PasswordInputProps) {
  const generatedId = useId();
  const inputId = id ?? generatedId;
  const [isVisible, setIsVisible] = useState(false);
  const Icon = isVisible ? EyeOff : Eye;

  return (
    <div className="relative">
      <Input
        className={cn("pr-14", className)}
        disabled={disabled}
        id={inputId}
        type={isVisible ? "text" : "password"}
        {...props}
      />
      <button
        aria-controls={inputId}
        aria-label={isVisible ? "Ocultar contraseña" : "Mostrar contraseña"}
        className="absolute right-1.5 top-1/2 grid size-11 -translate-y-1/2 place-items-center rounded-control-sm text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-active hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus disabled:cursor-not-allowed disabled:opacity-50 motion-reduce:transition-none"
        disabled={disabled}
        onClick={() => setIsVisible((value) => !value)}
        type="button"
      >
        <Icon aria-hidden="true" size={20} strokeWidth={2} />
      </button>
    </div>
  );
}
