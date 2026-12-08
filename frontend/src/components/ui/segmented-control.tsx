"use client";

import { useRef, type KeyboardEvent } from "react";
import { cn } from "@/lib/class-names";

export type SegmentedOption<T extends string> = {
  disabled?: boolean;
  label: string;
  value: T;
};

type SegmentedControlProps<T extends string> = {
  ariaLabel: string;
  className?: string;
  fullWidth?: boolean;
  onChange: (value: T) => void;
  options: ReadonlyArray<SegmentedOption<T>>;
  value: T;
};

export function SegmentedControl<T extends string>({
  ariaLabel,
  className,
  fullWidth = false,
  onChange,
  options,
  value,
}: SegmentedControlProps<T>) {
  const buttonRefs = useRef<Array<HTMLButtonElement | null>>([]);

  function moveSelection(currentIndex: number, direction: 1 | -1 | "first" | "last") {
    const enabledIndices = options
      .map((option, index) => (option.disabled ? -1 : index))
      .filter((index) => index >= 0);

    if (enabledIndices.length === 0) return;

    let targetIndex: number;
    if (direction === "first") {
      targetIndex = enabledIndices[0];
    } else if (direction === "last") {
      targetIndex = enabledIndices[enabledIndices.length - 1];
    } else {
      const currentPos = enabledIndices.indexOf(currentIndex);
      const nextPos =
        currentPos === -1
          ? 0
          : (currentPos + direction + enabledIndices.length) % enabledIndices.length;
      targetIndex = enabledIndices[nextPos];
    }

    const nextOption = options[targetIndex];
    if (!nextOption) return;
    onChange(nextOption.value);
    buttonRefs.current[targetIndex]?.focus();
  }

  function handleKeyDown(event: KeyboardEvent<HTMLButtonElement>, index: number) {
    if (event.key === "ArrowRight" || event.key === "ArrowDown") {
      event.preventDefault();
      moveSelection(index, 1);
    } else if (event.key === "ArrowLeft" || event.key === "ArrowUp") {
      event.preventDefault();
      moveSelection(index, -1);
    } else if (event.key === "Home") {
      event.preventDefault();
      moveSelection(index, "first");
    } else if (event.key === "End") {
      event.preventDefault();
      moveSelection(index, "last");
    }
  }

  return (
    <div
      aria-label={ariaLabel}
      className={cn(
        "inline-grid auto-cols-fr grid-flow-col gap-1 rounded-control border border-border bg-surface-elevated p-1",
        fullWidth && "grid w-full",
        className,
      )}
      role="radiogroup"
    >
      {options.map((option, index) => {
        const selected = option.value === value;
        const isTabbable =
          selected ||
          (!options.some((item) => item.value === value && !item.disabled) &&
            index === options.findIndex((item) => !item.disabled));

        return (
          <button
            aria-checked={selected}
            className={cn(
              "relative flex min-h-11 min-w-0 items-center justify-center rounded-control-sm px-3 text-sm transition-[background-color,color,transform] duration-[var(--motion-standard)] ease-[var(--ease-precise)] active:scale-[0.98] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus disabled:cursor-not-allowed disabled:text-text-muted disabled:opacity-50 disabled:active:scale-100 motion-reduce:transition-none motion-reduce:active:scale-100",
              selected
                ? "bg-surface-active font-semibold text-text-primary after:absolute after:bottom-1 after:left-1/2 after:h-0.5 after:w-5 after:-translate-x-1/2 after:rounded-full after:bg-thermal-accent"
                : "font-medium text-text-secondary hover:bg-surface-interactive hover:text-text-primary",
            )}
            disabled={option.disabled}
            key={option.value}
            onClick={() => {
              if (!option.disabled && option.value !== value) {
                onChange(option.value);
              }
            }}
            onKeyDown={(event) => handleKeyDown(event, index)}
            ref={(element) => {
              buttonRefs.current[index] = element;
            }}
            role="radio"
            tabIndex={isTabbable ? 0 : -1}
            type="button"
          >
            <span className="truncate">{option.label}</span>
          </button>
        );
      })}
    </div>
  );
}
