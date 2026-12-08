"use client";

import { useEffect, useRef, useState } from "react";
import { cn } from "@/lib/class-names";
import {
  COACH_EYES_NEUTRAL_WIDTH,
  COACH_EYES_VIEWBOX,
  COACH_EYES_VIEWBOX_HEIGHT,
  COACH_EYES_VIEWBOX_WIDTH,
  COACH_EYE_CENTER_Y,
  COACH_EYE_LEFT_CENTER_X,
  COACH_EYE_RIGHT_CENTER_X,
  EXPRESSION_CONTOURS,
  cloneContour,
  contourToSvgPath,
  easeExpressive,
  easeOrganic,
  interpolateContour,
  type CoachExpression,
  type CoachGesture,
  type CoachOperationalState,
  type CubicNode,
} from "./coach-eyes-geometry";

export {
  COACH_EXPRESSIONS,
  COACH_GESTURES,
  COACH_OPERATIONAL_STATES,
  type CoachExpression,
  type CoachGesture,
  type CoachOperationalState,
} from "./coach-eyes-geometry";

export type CoachEyesGestureTrigger = {
  gesture: CoachGesture;
  /** Change value (e.g. incrementing counter) to replay the same gesture. */
  id: number | string;
};

export type CoachEyesProps = {
  /** Enables natural variable-interval blinks (4–9 s) while visible. */
  ambientMotion?: boolean;
  /** Optional external normalized audio level (0..1). Never faked when omitted. */
  audioLevel?: number;
  className?: string;
  /** Emotional expression geometry (independent of operationalState). */
  expression?: CoachExpression;
  /** One-shot transient gesture; returns cleanly to contextual expression. */
  gesture?: CoachEyesGestureTrigger | null;
  /** Accessible name when standalone (e.g. "Coach" in navigation). Omit when paired with visible status text. */
  label?: string;
  /** Operational state (independent of emotional expression). */
  operationalState?: CoachOperationalState;
  /** Explicit reduced-motion override; OS prefers-reduced-motion always applies. */
  reducedMotion?: boolean;
  /** Visible neutral eye-pair width in CSS pixels (reference samples: 28, 40, 64, 96, 128, 164). The outer SVG canvas expands proportionally for gesture headroom. */
  size?: number;
};

const MORPH_DURATION_MS = 320; // --motion-expressive

const GESTURE_DURATIONS_MS: Record<CoachGesture, number> = {
  blink: 150,        // 100–180 ms
  doubleBlink: 360,  // two 140 ms blinks + 80 ms gap
  lookLeft: 420,     // 300–500 ms
  lookRight: 420,    // 300–500 ms
  lookUp: 420,       // 300–500 ms
  tilt: 560,         // 400–650 ms
  nod: 540,          // 400–650 ms
  enthusiasm: 640,   // 500–800 ms
  celebrate: 980,    // 800–1200 ms
};

type ActiveMorph = {
  durationMs: number;
  fromLeft: CubicNode[];
  fromRight: CubicNode[];
  startMs: number;
  toLeft: CubicNode[];
  toRight: CubicNode[];
};

type ActiveGesture = {
  durationMs: number;
  gesture: CoachGesture;
  startMs: number;
};

type SpatialTransform = {
  blinkScaleY: number;
  rotateDeg: number;
  scale: number;
  tx: number;
  ty: number;
};

function clamp01(value: number): number {
  if (!Number.isFinite(value)) return 0;
  return Math.max(0, Math.min(1, value));
}

function pulseBell(p: number): number {
  return Math.sin(clamp01(p) * Math.PI);
}

/**
 * Evaluates spatial transform for a one-shot gesture at normalized progress p in [0, 1].
 */
function evaluateGesture(
  gesture: CoachGesture,
  p: number,
  amplitudeScale: number,
): SpatialTransform {
  const result: SpatialTransform = {
    blinkScaleY: 1,
    rotateDeg: 0,
    scale: 1,
    tx: 0,
    ty: 0,
  };

  switch (gesture) {
    case "blink": {
      const close = Math.pow(pulseBell(p), 1.35);
      result.blinkScaleY = 1 - close * 0.92;
      break;
    }
    case "doubleBlink": {
      let close = 0;
      if (p < 0.39) {
        close = Math.pow(pulseBell(p / 0.39), 1.35);
      } else if (p > 0.61) {
        close = Math.pow(pulseBell((p - 0.61) / 0.39), 1.35);
      }
      result.blinkScaleY = 1 - close * 0.92;
      break;
    }
    case "lookLeft":
    case "lookRight": {
      const dir = gesture === "lookLeft" ? -1 : 1;
      const hold =
        p < 0.25
          ? easeOrganic(p / 0.25)
          : p < 0.72
            ? 1
            : 1 - easeOrganic((p - 0.72) / 0.28);
      result.tx = dir * 10 * hold * amplitudeScale;
      result.ty = -1.2 * hold * amplitudeScale;
      break;
    }
    case "lookUp": {
      const hold =
        p < 0.25
          ? easeOrganic(p / 0.25)
          : p < 0.72
            ? 1
            : 1 - easeOrganic((p - 0.72) / 0.28);
      result.ty = -8.5 * hold * amplitudeScale;
      break;
    }
    case "tilt": {
      const curve =
        p < 0.3
          ? easeOrganic(p / 0.3)
          : p < 0.68
            ? 1
            : 1 - easeOrganic((p - 0.68) / 0.32);
      result.rotateDeg = 7.5 * curve * amplitudeScale;
      result.ty = -1.5 * curve * amplitudeScale;
      break;
    }
    case "nod": {
      // Two gentle vertical nods
      const wave =
        p < 0.5
          ? Math.sin((p / 0.5) * Math.PI)
          : Math.sin(((p - 0.5) / 0.5) * Math.PI) * 0.7;
      result.ty = 7.5 * wave * amplitudeScale;
      break;
    }
    case "enthusiasm": {
      const lift =
        p < 0.38
          ? easeExpressive(p / 0.38)
          : 1 - easeOrganic((p - 0.38) / 0.62);
      result.scale = 1 + 0.085 * lift * amplitudeScale;
      result.ty = -7 * lift * amplitudeScale;
      break;
    }
    case "celebrate": {
      // Expressive upward pop with subtle joyful sway, returning smoothly to neutral
      const rise =
        p < 0.32
          ? easeExpressive(p / 0.32)
          : p < 0.68
            ? 1
            : 1 - easeOrganic((p - 0.68) / 0.32);
      const sway = Math.sin(p * Math.PI * 2) * (1 - p * 0.45);
      result.scale = 1 + 0.095 * rise * amplitudeScale;
      result.ty = -9.5 * rise * amplitudeScale;
      result.rotateDeg = 5.5 * sway * amplitudeScale;
      break;
    }
  }

  return result;
}

/**
 * Evaluates subtle, non-intrusive operational posture that stays independent
 * of the chosen emotional expression.
 */
function evaluateOperationalPosture(
  state: CoachOperationalState,
  nowMs: number,
  amplitudeScale: number,
  reducedMotion: boolean,
): { rotateDeg: number; scale: number; tx: number; ty: number } {
  switch (state) {
    case "listening":
      return { rotateDeg: 0, scale: 1 + 0.015 * amplitudeScale, tx: 0, ty: -1.5 * amplitudeScale };
    case "processing":
    case "executing": {
      if (reducedMotion) {
        return { rotateDeg: 0, scale: 1, tx: 2.5 * amplitudeScale, ty: -2 * amplitudeScale };
      }
      const phase = (nowMs % 2800) / 2800;
      const driftX = Math.sin(phase * Math.PI * 2) * 3.8 * amplitudeScale;
      return { rotateDeg: 0, scale: 1, tx: driftX, ty: -2 * amplitudeScale };
    }
    case "waitingClarification":
      return { rotateDeg: 3 * amplitudeScale, scale: 1, tx: 0, ty: -1 * amplitudeScale };
    case "waitingConfirmation":
      return { rotateDeg: 0, scale: 1, tx: 0, ty: -0.5 * amplitudeScale };
    case "completed":
      return { rotateDeg: 0, scale: 1.01, tx: 0, ty: -1 * amplitudeScale };
    case "error":
      return { rotateDeg: -2 * amplitudeScale, scale: 0.985, tx: 0, ty: 1.5 * amplitudeScale };
    case "responding":
    case "available":
    default:
      return { rotateDeg: 0, scale: 1, tx: 0, ty: 0 };
  }
}

export function CoachEyes({
  ambientMotion = true,
  audioLevel,
  className,
  expression = "neutral",
  gesture = null,
  label,
  operationalState = "available",
  reducedMotion,
  size = 128,
}: CoachEyesProps) {
  const containerRef = useRef<HTMLSpanElement>(null);
  const stageGroupRef = useRef<SVGGElement>(null);
  const leftEyeGroupRef = useRef<SVGGElement>(null);
  const rightEyeGroupRef = useRef<SVGGElement>(null);
  const leftPathRef = useRef<SVGPathElement>(null);
  const rightPathRef = useRef<SVGPathElement>(null);

  const [systemReducedMotion, setSystemReducedMotion] = useState(false);
  const effectiveReducedMotion = reducedMotion ?? systemReducedMotion;
  const isNavScale = size <= 36;
  const amplitudeScale = size <= 36 ? 0.35 : size <= 48 ? 0.65 : 1;

  // Mutable animation engine refs (zero per-frame React re-renders)
  const currentLeftRef = useRef<CubicNode[]>(
    cloneContour(EXPRESSION_CONTOURS[expression].left),
  );
  const currentRightRef = useRef<CubicNode[]>(
    cloneContour(EXPRESSION_CONTOURS[expression].right),
  );
  const morphRef = useRef<ActiveMorph | null>(null);
  const gestureRef = useRef<ActiveGesture | null>(null);
  const lastGestureIdRef = useRef<number | string | null>(null);
  const targetAudioRef = useRef(clamp01(audioLevel ?? 0));
  const smoothedAudioRef = useRef(clamp01(audioLevel ?? 0));
  const operationalRef = useRef<CoachOperationalState>(operationalState);
  const reducedRef = useRef(effectiveReducedMotion);
  const amplitudeRef = useRef(amplitudeScale);
  const isVisibleRef = useRef(true);
  const rafIdRef = useRef<number | null>(null);
  const scheduleTickRef = useRef<() => void>(() => {});

  // Keep OS prefers-reduced-motion synced
  useEffect(() => {
    if (typeof window === "undefined" || !window.matchMedia) return;
    const media = window.matchMedia("(prefers-reduced-motion: reduce)");
    const update = () => setSystemReducedMotion(media.matches);
    update();
    media.addEventListener("change", update);
    return () => media.removeEventListener("change", update);
  }, []);

  // Core DOM writer & requestAnimationFrame loop (mounted once, zero per-frame React state)
  useEffect(() => {
    const applyToDom = (nowMs: number) => {
      const reduced = reducedRef.current;
      const amp = amplitudeRef.current;

      // 1. Update morph geometry
      const morph = morphRef.current;
      if (morph) {
        if (reduced) {
          currentLeftRef.current = cloneContour(morph.toLeft);
          currentRightRef.current = cloneContour(morph.toRight);
          morphRef.current = null;
        } else {
          const rawT = Math.min(1, (nowMs - morph.startMs) / morph.durationMs);
          const eased = easeOrganic(rawT);
          currentLeftRef.current = interpolateContour(morph.fromLeft, morph.toLeft, eased);
          currentRightRef.current = interpolateContour(morph.fromRight, morph.toRight, eased);
          if (rawT >= 1) {
            currentLeftRef.current = cloneContour(morph.toLeft);
            currentRightRef.current = cloneContour(morph.toRight);
            morphRef.current = null;
          }
        }
      }

      if (leftPathRef.current) {
        leftPathRef.current.setAttribute(
          "d",
          contourToSvgPath(currentLeftRef.current, COACH_EYE_LEFT_CENTER_X, COACH_EYE_CENTER_Y),
        );
      }
      if (rightPathRef.current) {
        rightPathRef.current.setAttribute(
          "d",
          contourToSvgPath(currentRightRef.current, COACH_EYE_RIGHT_CENTER_X, COACH_EYE_CENTER_Y),
        );
      }

      // 2. Evaluate gesture layer
      let g: SpatialTransform = {
        blinkScaleY: 1,
        rotateDeg: 0,
        scale: 1,
        tx: 0,
        ty: 0,
      };
      const activeGesture = gestureRef.current;
      if (activeGesture) {
        if (reduced) {
          gestureRef.current = null;
        } else {
          const p = (nowMs - activeGesture.startMs) / activeGesture.durationMs;
          if (p >= 1) {
            gestureRef.current = null;
          } else {
            g = evaluateGesture(activeGesture.gesture, p, amp);
          }
        }
      }

      // 3. Evaluate independent operational posture
      const op = evaluateOperationalPosture(operationalRef.current, nowMs, amp, reduced);

      // 4. Smooth external audio reactivity (never faked when level === 0)
      const targetAudio = reduced ? 0 : targetAudioRef.current;
      const prevAudio = smoothedAudioRef.current;
      const nextAudio = prevAudio + (targetAudio - prevAudio) * 0.25;
      smoothedAudioRef.current = Math.abs(nextAudio - targetAudio) < 0.002 ? targetAudio : nextAudio;
      const audioBoost = smoothedAudioRef.current;

      const stageTx = g.tx + op.tx;
      const stageTy = g.ty + op.ty - audioBoost * 2.2 * amp;
      const stageRot = g.rotateDeg + op.rotateDeg;
      const stageScale = g.scale * op.scale;

      if (stageGroupRef.current) {
        stageGroupRef.current.setAttribute(
          "transform",
          `translate(${stageTx.toFixed(2)} ${stageTy.toFixed(2)}) translate(82 36) rotate(${stageRot.toFixed(2)}) scale(${stageScale.toFixed(4)}) translate(-82 -36)`,
        );
      }

      const eyeScaleY = g.blinkScaleY * (1 + audioBoost * 0.075 * amp);
      const eyeScaleX = 1 + audioBoost * 0.03 * amp;

      if (leftEyeGroupRef.current) {
        leftEyeGroupRef.current.setAttribute(
          "transform",
          `translate(${COACH_EYE_LEFT_CENTER_X} ${COACH_EYE_CENTER_Y}) scale(${eyeScaleX.toFixed(4)} ${eyeScaleY.toFixed(4)}) translate(${-COACH_EYE_LEFT_CENTER_X} ${-COACH_EYE_CENTER_Y})`,
        );
      }
      if (rightEyeGroupRef.current) {
        rightEyeGroupRef.current.setAttribute(
          "transform",
          `translate(${COACH_EYE_RIGHT_CENTER_X} ${COACH_EYE_CENTER_Y}) scale(${eyeScaleX.toFixed(4)} ${eyeScaleY.toFixed(4)}) translate(${-COACH_EYE_RIGHT_CENTER_X} ${-COACH_EYE_CENTER_Y})`,
        );
      }

      const needsContinuousOperationalLoop =
        !reduced &&
        (operationalRef.current === "processing" || operationalRef.current === "executing");
      const needsAudioSettle =
        !reduced &&
        (Math.abs(smoothedAudioRef.current - targetAudio) > 0.002 || smoothedAudioRef.current > 0.002);

      return Boolean(
        morphRef.current ||
          gestureRef.current ||
          needsContinuousOperationalLoop ||
          needsAudioSettle,
      );
    };

    const tick = (nowMs: number) => {
      rafIdRef.current = null;
      const keepRunning = applyToDom(nowMs);
      if (keepRunning && isVisibleRef.current) {
        rafIdRef.current = window.requestAnimationFrame(tick);
      }
    };

    const scheduleTick = () => {
      if (rafIdRef.current !== null) return;
      rafIdRef.current = window.requestAnimationFrame(tick);
    };

    scheduleTickRef.current = scheduleTick;
    applyToDom(performance.now());

    return () => {
      if (rafIdRef.current !== null) {
        window.cancelAnimationFrame(rafIdRef.current);
        rafIdRef.current = null;
      }
    };
  }, []);

  // Sync expression -> interruptible morph starting from live current geometry
  useEffect(() => {
    const target = EXPRESSION_CONTOURS[expression];
    morphRef.current = {
      durationMs: MORPH_DURATION_MS,
      fromLeft: cloneContour(currentLeftRef.current),
      fromRight: cloneContour(currentRightRef.current),
      startMs: performance.now(),
      toLeft: cloneContour(target.left),
      toRight: cloneContour(target.right),
    };
    scheduleTickRef.current();
  }, [expression]);

  // Sync operational state, reduced motion, amplitude scale, and audio level
  useEffect(() => {
    operationalRef.current = operationalState;
    reducedRef.current = effectiveReducedMotion;
    amplitudeRef.current = amplitudeScale;
    targetAudioRef.current = clamp01(audioLevel ?? 0);
    scheduleTickRef.current();
  }, [amplitudeScale, audioLevel, effectiveReducedMotion, operationalState]);

  // Sync one-shot gesture trigger
  useEffect(() => {
    if (!gesture || effectiveReducedMotion) return;
    if (lastGestureIdRef.current === gesture.id) return;
    lastGestureIdRef.current = gesture.id;

    gestureRef.current = {
      durationMs: GESTURE_DURATIONS_MS[gesture.gesture],
      gesture: gesture.gesture,
      startMs: performance.now(),
    };
    scheduleTickRef.current();
  }, [effectiveReducedMotion, gesture]);

  // Pause ambient motion and rAF when offscreen or document hidden
  useEffect(() => {
    const node = containerRef.current;
    let inViewport = true;
    let docVisible =
      typeof document === "undefined" ? true : document.visibilityState === "visible";
    let blinkTimeout: number | null = null;

    const clearBlink = () => {
      if (blinkTimeout !== null) {
        window.clearTimeout(blinkTimeout);
        blinkTimeout = null;
      }
    };

    const scheduleNextBlink = () => {
      clearBlink();
      if (
        !ambientMotion ||
        effectiveReducedMotion ||
        isNavScale ||
        !inViewport ||
        !docVisible
      ) {
        return;
      }

      // Natural variable interval between 4 and 9 seconds
      const delayMs = 4000 + Math.random() * 5000;
      blinkTimeout = window.setTimeout(() => {
        if (inViewport && docVisible && !gestureRef.current && !reducedRef.current) {
          const isDouble = Math.random() < 0.2;
          const nextGesture: CoachGesture = isDouble ? "doubleBlink" : "blink";
          gestureRef.current = {
            durationMs: GESTURE_DURATIONS_MS[nextGesture],
            gesture: nextGesture,
            startMs: performance.now(),
          };
          scheduleTickRef.current();
        }
        scheduleNextBlink();
      }, delayMs);
    };

    const syncVisibility = () => {
      const visible = inViewport && docVisible;
      isVisibleRef.current = visible;
      if (!visible) {
        clearBlink();
        if (rafIdRef.current !== null) {
          window.cancelAnimationFrame(rafIdRef.current);
          rafIdRef.current = null;
        }
      } else {
        scheduleTickRef.current();
        scheduleNextBlink();
      }
    };

    const handleVisibilityChange = () => {
      docVisible = document.visibilityState === "visible";
      syncVisibility();
    };

    document.addEventListener("visibilitychange", handleVisibilityChange);

    let observer: IntersectionObserver | null = null;
    if (node && typeof IntersectionObserver !== "undefined") {
      observer = new IntersectionObserver(
        (entries) => {
          inViewport = entries.some((entry) => entry.isIntersecting);
          syncVisibility();
        },
        { threshold: 0.05 },
      );
      observer.observe(node);
    }

    syncVisibility();

    return () => {
      clearBlink();
      document.removeEventListener("visibilitychange", handleVisibilityChange);
      observer?.disconnect();
    };
  }, [ambientMotion, effectiveReducedMotion, isNavScale]);

  // Snapshot initial SSR paths once so subsequent expression changes never cause a 1-frame target flash
  // before the rAF morph interpolates from the live contour.
  const [initialPaths] = useState(() => {
    const pair = EXPRESSION_CONTOURS[expression];
    return {
      left: contourToSvgPath(pair.left, COACH_EYE_LEFT_CENTER_X, COACH_EYE_CENTER_Y),
      right: contourToSvgPath(pair.right, COACH_EYE_RIGHT_CENTER_X, COACH_EYE_CENTER_Y),
    };
  });
  const scale = size / COACH_EYES_NEUTRAL_WIDTH;
  const svgWidthPx = Math.round(COACH_EYES_VIEWBOX_WIDTH * scale);
  const svgHeightPx = Math.round(COACH_EYES_VIEWBOX_HEIGHT * scale);

  return (
    <span
      aria-hidden={label ? undefined : "true"}
      aria-label={label}
      className={cn(
        "inline-flex shrink-0 items-center justify-center select-none",
        className,
      )}
      data-expression={expression}
      data-eye-width={size}
      data-operational-state={operationalState}
      data-svg-height={svgHeightPx}
      data-svg-width={svgWidthPx}
      ref={containerRef}
      role={label ? "img" : undefined}
      style={{ height: `${svgHeightPx}px`, width: `${svgWidthPx}px` }}
    >
      <svg
        aria-hidden="true"
        className="size-full overflow-visible"
        focusable="false"
        viewBox={COACH_EYES_VIEWBOX}
      >
        <g ref={stageGroupRef}>
          <g ref={leftEyeGroupRef}>
            <path d={initialPaths.left} fill="var(--primary)" ref={leftPathRef} />
          </g>
          <g ref={rightEyeGroupRef}>
            <path d={initialPaths.right} fill="var(--primary)" ref={rightPathRef} />
          </g>
        </g>
      </svg>
    </span>
  );
}
