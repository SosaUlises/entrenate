"use client";

import { useMemo } from "react";
import { cn } from "@/lib/class-names";

export type AudioWaveformVariant = "listening" | "responding" | "idle";
export type AudioWaveformDensity = "compact" | "default" | "immersive";

export type AudioWaveformProps = {
  /** Accessible name if rendered standalone; omit when paired with visible status text. */
  ariaLabel?: string;
  className?: string;
  density?: AudioWaveformDensity;
  /** When true and variant is idle, renders nothing instead of resting bars. */
  hideWhenIdle?: boolean;
  /** Optional single normalized scalar audio level (0..1). Ignored when `levels` is provided. */
  level?: number;
  /** Optional per-band normalized audio levels (0..1) from an external real audio source. */
  levels?: ReadonlyArray<number>;
  /** Explicit reduced-motion flag; CSS media query also applies automatically. */
  reducedMotion?: boolean;
  variant: AudioWaveformVariant;
};

const densityConfig: Record<
  AudioWaveformDensity,
  { barWidth: string; count: number; gap: string; heightPx: number; minHeightPx: number }
> = {
  compact: { barWidth: "w-[3px]", count: 12, gap: "gap-[3px]", heightPx: 24, minHeightPx: 4 },
  default: { barWidth: "w-[3.5px]", count: 20, gap: "gap-1", heightPx: 36, minHeightPx: 4 },
  immersive: { barWidth: "w-1", count: 28, gap: "gap-1.5", heightPx: 48, minHeightPx: 5 },
};

function clamp01(value: number): number {
  if (!Number.isFinite(value)) return 0;
  return Math.max(0, Math.min(1, value));
}

/**
 * Resamples an arbitrary external levels array into `count` symmetric-feeling bars
 * without fabricating energy when the input is silent.
 */
function resampleLevels(
  source: ReadonlyArray<number>,
  count: number,
): number[] {
  if (source.length === 0) {
    return new Array<number>(count).fill(0);
  }
  const output: number[] = new Array(count);
  for (let i = 0; i < count; i += 1) {
    const pos = (i / Math.max(1, count - 1)) * (source.length - 1);
    const low = Math.floor(pos);
    const high = Math.min(source.length - 1, Math.ceil(pos));
    const frac = pos - low;
    const raw = source[low] * (1 - frac) + source[high] * frac;
    output[i] = clamp01(raw);
  }
  return output;
}

/**
 * Maps a real scalar audio level (0..1) across a calm, center-weighted symmetric
 * silhouette. Returns all zeros if `level <= 0` (never fakes signal).
 */
function distributeScalarLevel(level: number, count: number): number[] {
  const clamped = clamp01(level);
  if (clamped <= 0.001) {
    return new Array<number>(count).fill(0);
  }

  const center = (count - 1) / 2;
  const output: number[] = new Array(count);
  for (let i = 0; i < count; i += 1) {
    const normDist = Math.abs(i - center) / Math.max(1, center);
    // Smooth cosine bell weighted toward center, preserving clean symmetry
    const envelope = 0.28 + 0.72 * Math.cos(normDist * Math.PI * 0.48);
    // Slight deterministic harmonic modulation so bars read like voice spectrum
    const harmonic = 0.86 + 0.14 * Math.cos(i * 1.65);
    output[i] = clamp01(clamped * envelope * harmonic);
  }
  return output;
}

export function AudioWaveform({
  ariaLabel,
  className,
  density = "default",
  hideWhenIdle = false,
  level,
  levels,
  reducedMotion = false,
  variant,
}: AudioWaveformProps) {
  const config = densityConfig[density];

  const normalizedBars = useMemo(() => {
    if (variant === "idle") {
      return new Array<number>(config.count).fill(0);
    }

    const base =
      levels && levels.length > 0
        ? resampleLevels(levels, config.count)
        : distributeScalarLevel(level ?? 0, config.count);

    // Clamp extreme jumps between neighboring bars for visual steadiness
    if (reducedMotion) {
      return base.map((value) => (value > 0.02 ? Math.min(0.65, Math.max(0.25, value * 0.75)) : 0));
    }
    return base;
  }, [config.count, level, levels, reducedMotion, variant]);

  if (variant === "idle" && hideWhenIdle) {
    return null;
  }

  const hasSignal = normalizedBars.some((value) => value > 0.01);
  const barColorClass =
    variant === "listening"
      ? hasSignal
        ? "bg-thermal-accent"
        : "bg-thermal-accent/45"
      : variant === "responding"
        ? hasSignal
          ? "bg-primary"
          : "bg-primary/45"
        : "bg-border-strong";

  return (
    <div
      aria-hidden={ariaLabel ? undefined : "true"}
      aria-label={ariaLabel}
      className={cn(
        "inline-flex items-center justify-center",
        config.gap,
        className,
      )}
      data-waveform-active={hasSignal ? "true" : "false"}
      data-waveform-variant={variant}
      role={ariaLabel ? "img" : undefined}
      style={{ height: `${config.heightPx}px` }}
    >
      {normalizedBars.map((barLevel, index) => {
        const barHeightPx = Math.round(
          config.minHeightPx + barLevel * (config.heightPx - config.minHeightPx),
        );
        return (
          <span
            className={cn(
              "rounded-full",
              config.barWidth,
              barColorClass,
              !reducedMotion &&
                "transition-[height,background-color] duration-[var(--motion-fast)] ease-[var(--ease-precise)] motion-reduce:transition-none",
            )}
            key={index}
            style={{ height: `${barHeightPx}px` }}
          />
        );
      })}
    </div>
  );
}
