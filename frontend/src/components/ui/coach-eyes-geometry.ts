/**
 * Pure geometric engine for Entrenate CoachEyes — Inteligencia en movimiento.
 *
 * Reference neutral geometry (DESIGN.md):
 * - Eye diameter: 72 units (radius 36)
 * - Gap between eyes: 20 units (~28% of diameter)
 * - Centers: left x = 36, right x = 128, y = 36 (total neutral width = 164)
 * - Safe gesture viewBox: "-20 -26 204 124" (no clipping under any gesture)
 *
 * Every expression contour is represented as a closed, clockwise loop of
 * exactly 12 cubic Bezier segments (anchors P0..P11 aligned with clock hours
 * 12, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11). Keeping identical segment count,
 * winding order and clock-angle correspondence guarantees smooth, organic,
 * interruptible morphs across all 81 directed expression transitions without
 * self-intersections, inversions or icon swaps.
 */

export const COACH_EXPRESSIONS = [
  "neutral",
  "attention",
  "concentration",
  "curiosity",
  "intensity",
  "joy",
  "surprise",
  "relaxed",
  "concern",
] as const;

export type CoachExpression = (typeof COACH_EXPRESSIONS)[number];

export const COACH_GESTURES = [
  "blink",
  "doubleBlink",
  "lookLeft",
  "lookRight",
  "lookUp",
  "tilt",
  "nod",
  "enthusiasm",
  "celebrate",
] as const;

export type CoachGesture = (typeof COACH_GESTURES)[number];

export const COACH_OPERATIONAL_STATES = [
  "available",
  "listening",
  "processing",
  "responding",
  "waitingClarification",
  "waitingConfirmation",
  "executing",
  "completed",
  "error",
] as const;

export type CoachOperationalState = (typeof COACH_OPERATIONAL_STATES)[number];

export const COACH_EYES_VIEWBOX = "-22 -30 208 132";
export const COACH_EYES_VIEWBOX_WIDTH = 208;
export const COACH_EYES_VIEWBOX_HEIGHT = 132;
export const COACH_EYES_NEUTRAL_WIDTH = 164;
export const COACH_EYES_NEUTRAL_HEIGHT = 72;
export const COACH_EYE_LEFT_CENTER_X = 36;
export const COACH_EYE_RIGHT_CENTER_X = 128;
export const COACH_EYE_CENTER_Y = 36;
export const COACH_EYE_NEUTRAL_RADIUS = 36;

export const SEGMENT_COUNT = 12;

export type CubicNode = {
  /** Anchor point in local eye coordinates centered at (0, 0). */
  x: number;
  y: number;
  /** Incoming control handle (arriving at this anchor from previous anchor). */
  inX: number;
  inY: number;
  /** Outgoing control handle (leaving this anchor toward next anchor). */
  outX: number;
  outY: number;
};

export type EyeContour = ReadonlyArray<CubicNode>;

export type EyePairContours = {
  left: EyeContour;
  right: EyeContour;
};

/** Exact cubic Bezier handle factor for a 30-degree (2*PI/12) circular arc. */
const CIRCLE_KAPPA_12 = (4 / 3) * Math.tan(Math.PI / 24);

/**
 * Generates a 12-segment clockwise ellipse/super-oval in local coordinates.
 * P0 is at 12 o'clock (0, -ry), advancing clockwise by 30 deg per anchor.
 */
function makeOvalContour(
  rx: number,
  ry: number,
  options: {
    dx?: number;
    dy?: number;
    /** 0 = pure ellipse, > 0 gently flattens top/bottom like a rounded capsule. */
    capsuleFlatness?: number;
    /** Softly tilts top half (positive lowers left, raises right for left eye concern). */
    topOuterDrop?: number;
  } = {},
): EyeContour {
  const dx = options.dx ?? 0;
  const dy = options.dy ?? 0;
  const flat = options.capsuleFlatness ?? 0;
  const drop = options.topOuterDrop ?? 0;
  const nodes: CubicNode[] = [];

  for (let i = 0; i < SEGMENT_COUNT; i += 1) {
    const theta = (i * Math.PI) / 6; // 0 at 12 o'clock, clockwise
    const sinT = Math.sin(theta);
    const cosT = Math.cos(theta);

    // Base ellipse position (clockwise: x = rx*sin, y = -ry*cos)
    let x = rx * sinT;
    let y = -ry * cosT;

    // Subtle capsule squircle shaping for concentration / relaxed
    if (flat > 0) {
      const signX = Math.sign(sinT);
      const signY = Math.sign(-cosT);
      const powX = 1 - flat * 0.22;
      const powY = 1 - flat * 0.34;
      x = signX * rx * Math.pow(Math.abs(sinT), powX);
      y = signY * ry * Math.pow(Math.abs(cosT), powY);
    }

    // Gentle empathetic brow drop on upper-outer quadrant (left eye: x < 0, y < 0)
    if (drop !== 0 && y < 0) {
      const upperFactor = Math.min(1, Math.abs(y) / ry);
      const outerWeight = Math.max(0, (1 - sinT) * 0.55); // stronger on left (-x)
      y += drop * upperFactor * outerWeight;
    }

    // Smooth analytic tangent scaled by CIRCLE_KAPPA_12
    const tx = rx * cosT * CIRCLE_KAPPA_12;
    const ty = ry * sinT * CIRCLE_KAPPA_12;

    nodes.push({
      x: x + dx,
      y: y + dy,
      inX: x + dx - tx,
      inY: y + dy - ty,
      outX: x + dx + tx,
      outY: y + dy + ty,
    });
  }

  return nodes;
}

/**
 * Builds a smooth 12-segment closed Catmull-Rom-derived cubic contour from
 * 12 explicit clockwise anchor points, with optional per-anchor tension.
 * This guarantees C1-continuous, rounded, non-self-intersecting custom shapes
 * like chevrons (`><`) and smiling arches (`◠`).
 */
function makeSmoothContourFromAnchors(
  points: ReadonlyArray<{ x: number; y: number; tension?: number }>,
): EyeContour {
  const n = points.length;
  const nodes: CubicNode[] = [];

  for (let i = 0; i < n; i += 1) {
    const prev = points[(i - 1 + n) % n];
    const curr = points[i];
    const next = points[(i + 1) % n];
    const t = curr.tension ?? 0.22;

    const vx = next.x - prev.x;
    const vy = next.y - prev.y;

    nodes.push({
      x: curr.x,
      y: curr.y,
      inX: curr.x - vx * t,
      inY: curr.y - vy * t,
      outX: curr.x + vx * t,
      outY: curr.y + vy * t,
    });
  }

  return nodes;
}

/**
 * Horizontally mirrors a left-eye contour into a right-eye contour while
 * preserving exact clockwise winding and 12-o'clock anchor alignment.
 * Index mapping: P0->P0, P1->P11, P2->P10, ..., P6->P6, ..., P11->P1.
 * Incoming and outgoing handles swap when reversing traversal direction.
 */
function mirrorContourClockwise(contour: EyeContour): EyeContour {
  const mirrored: CubicNode[] = [];
  for (let i = 0; i < SEGMENT_COUNT; i += 1) {
    const srcIndex = (SEGMENT_COUNT - i) % SEGMENT_COUNT;
    const src = contour[srcIndex];
    mirrored.push({
      x: -src.x,
      y: src.y,
      inX: -src.outX,
      inY: src.outY,
      outX: -src.inX,
      outY: src.inY,
    });
  }
  return mirrored;
}

/**
 * Left-eye chevron `>` pointing toward center (right), bold and softly rounded.
 * All 12 anchors stay in strict clockwise angular order matching a circle:
 * P10-P11 = rounded upper-left cap, P2-P3-P4 = bold right apex,
 * P7-P8 = rounded lower-left cap, P9 = smooth inner notch.
 */
const intensityLeftContour = makeSmoothContourFromAnchors([
  { x: 0, y: -17, tension: 0.18 },    // P0  (12:00) upper outer slope
  { x: 16, y: -9, tension: 0.16 },    // P1  (1:00)  upper approaching apex
  { x: 29, y: -3.5, tension: 0.15 },  // P2  (2:00)  upper apex shoulder
  { x: 34, y: 0, tension: 0.18 },     // P3  (3:00)  right chevron nose
  { x: 29, y: 3.5, tension: 0.15 },   // P4  (4:00)  lower apex shoulder
  { x: 16, y: 9, tension: 0.16 },     // P5  (5:00)  lower approaching bottom
  { x: 0, y: 17, tension: 0.18 },     // P6  (6:00)  lower outer slope
  { x: -19, y: 27, tension: 0.2 },    // P7  (7:00)  bottom-left outer cap
  { x: -29, y: 15, tension: 0.2 },    // P8  (8:00)  bottom-left inner cap
  { x: 4, y: 0, tension: 0.18 },      // P9  (9:00)  inner valley
  { x: -29, y: -15, tension: 0.2 },   // P10 (10:00) top-left inner cap
  { x: -19, y: -27, tension: 0.2 },   // P11 (11:00) top-left outer cap
]);

/**
 * Smiling arch `◠` for Joy — bold uniform stroke thickness (~17 units),
 * plush rounded bottom feet and warm upward curve.
 */
const joyContour = makeSmoothContourFromAnchors([
  { x: 0, y: -27, tension: 0.24 },    // P0  (12:00) top crown
  { x: 16, y: -23, tension: 0.22 },   // P1  (1:00)  upper-right outer
  { x: 28, y: -9, tension: 0.2 },     // P2  (2:00)  right outer shoulder
  { x: 33, y: 13, tension: 0.2 },     // P3  (3:00)  right outer foot
  { x: 20, y: 18, tension: 0.2 },     // P4  (4:00)  right inner foot cap
  { x: 13, y: 0, tension: 0.2 },      // P5  (5:00)  right inner arch
  { x: 0, y: -8, tension: 0.24 },     // P6  (6:00)  inner smile ceiling
  { x: -13, y: 0, tension: 0.2 },     // P7  (7:00)  left inner arch
  { x: -20, y: 18, tension: 0.2 },    // P8  (8:00)  left inner foot cap
  { x: -33, y: 13, tension: 0.2 },    // P9  (9:00)  left outer foot
  { x: -28, y: -9, tension: 0.2 },    // P10 (10:00) left outer shoulder
  { x: -16, y: -23, tension: 0.22 },  // P11 (11:00) upper-left outer
]);

/**
 * Empathetic, contained Concern (left eye, mirrored clockwise for right eye):
 * gentle upper-inner lift (P1) curving softly down toward outer upper shoulder
 * (P10-P11), while preserving full, warm volume across the lower half (P3..P9).
 */
const concernLeftContour = makeSmoothContourFromAnchors([
  { x: 3, y: -24, tension: 0.22 },     // P0  (12:00) gentle top slope rising inward
  { x: 18, y: -31, tension: 0.22 },    // P1  (1:00)  soft inner-upper lift
  { x: 31, y: -17, tension: 0.22 },    // P2  (2:00)  inner upper shoulder
  { x: 34.5, y: 1, tension: 0.22 },    // P3  (3:00)  full inner side
  { x: 30, y: 18, tension: 0.22 },     // P4  (4:00)  full lower-right cheek
  { x: 17, y: 29, tension: 0.22 },     // P5  (5:00)  full lower-right base
  { x: 0, y: 33, tension: 0.22 },      // P6  (6:00)  full rounded bottom
  { x: -17, y: 29, tension: 0.22 },    // P7  (7:00)  full lower-left base
  { x: -30, y: 18, tension: 0.22 },    // P8  (8:00)  full lower-left cheek
  { x: -34.5, y: 2, tension: 0.22 },   // P9  (9:00)  outer left side
  { x: -29, y: -8, tension: 0.22 },    // P10 (10:00) softly lowered outer shoulder
  { x: -14, y: -16, tension: 0.22 },   // P11 (11:00) empathetic outer upper curve
]);

const neutralContour = makeOvalContour(36, 36);
const attentionContour = makeOvalContour(35, 40, { dy: -1.5 });
const concentrationContour = makeOvalContour(39, 15, { dy: -1, capsuleFlatness: 0.85 });
const surpriseContour = makeOvalContour(39.5, 49.5, { dy: -2.5 });
const relaxedContour = makeOvalContour(35.5, 27.5, { dy: 7, capsuleFlatness: 0 });

export const EXPRESSION_CONTOURS: Record<CoachExpression, EyePairContours> = {
  neutral: {
    left: neutralContour,
    right: neutralContour,
  },
  attention: {
    left: attentionContour,
    right: attentionContour,
  },
  concentration: {
    left: concentrationContour,
    right: concentrationContour,
  },
  curiosity: {
    left: makeOvalContour(35, 39, { dy: -3 }),
    right: makeOvalContour(36, 23, { dy: 2, capsuleFlatness: 0.35 }),
  },
  intensity: {
    left: intensityLeftContour,
    right: mirrorContourClockwise(intensityLeftContour),
  },
  joy: {
    left: joyContour,
    right: joyContour,
  },
  surprise: {
    left: surpriseContour,
    right: surpriseContour,
  },
  relaxed: {
    left: relaxedContour,
    right: relaxedContour,
  },
  concern: {
    left: concernLeftContour,
    right: mirrorContourClockwise(concernLeftContour),
  },
};

export function cloneContour(contour: EyeContour): CubicNode[] {
  return contour.map((node) => ({ ...node }));
}

export function interpolateContour(
  from: EyeContour,
  to: EyeContour,
  t: number,
): CubicNode[] {
  const result: CubicNode[] = new Array(SEGMENT_COUNT);
  const inv = 1 - t;

  for (let i = 0; i < SEGMENT_COUNT; i += 1) {
    const a = from[i];
    const b = to[i];
    result[i] = {
      x: a.x * inv + b.x * t,
      y: a.y * inv + b.y * t,
      inX: a.inX * inv + b.inX * t,
      inY: a.inY * inv + b.inY * t,
      outX: a.outX * inv + b.outX * t,
      outY: a.outY * inv + b.outY * t,
    };
  }

  return result;
}

function roundCoord(value: number): string {
  return (Math.round(value * 100) / 100).toString();
}

/**
 * Serializes a 12-segment local contour translated to (centerX, centerY)
 * into a compact SVG path `d` string.
 */
export function contourToSvgPath(
  contour: EyeContour,
  centerX: number,
  centerY: number,
): string {
  const first = contour[0];
  let d = `M${roundCoord(first.x + centerX)} ${roundCoord(first.y + centerY)}`;

  for (let i = 0; i < SEGMENT_COUNT; i += 1) {
    const curr = contour[i];
    const next = contour[(i + 1) % SEGMENT_COUNT];
    d += `C${roundCoord(curr.outX + centerX)} ${roundCoord(curr.outY + centerY)} ${roundCoord(next.inX + centerX)} ${roundCoord(next.inY + centerY)} ${roundCoord(next.x + centerX)} ${roundCoord(next.y + centerY)}`;
  }

  return `${d}Z`;
}

/**
 * Cubic Bezier easing solver matching CSS `--ease-organic` (0.4, 0, 0.2, 1)
 * and `--ease-expressive` (0.34, 1.22, 0.64, 1).
 */
export function cubicBezierEase(
  t: number,
  p1x: number,
  p1y: number,
  p2x: number,
  p2y: number,
): number {
  if (t <= 0) return 0;
  if (t >= 1) return 1;

  // Newton-Raphson solve for parameter u where BezierX(u) = t
  let u = t;
  for (let iter = 0; iter < 6; iter += 1) {
    const inv = 1 - u;
    const x =
      3 * inv * inv * u * p1x +
      3 * inv * u * u * p2x +
      u * u * u;
    const dx =
      3 * inv * inv * p1x +
      6 * inv * u * (p2x - p1x) +
      3 * u * u * (1 - p2x);
    if (Math.abs(dx) < 1e-6) break;
    u = Math.max(0, Math.min(1, u - (x - t) / dx));
  }

  const inv = 1 - u;
  return (
    3 * inv * inv * u * p1y +
    3 * inv * u * u * p2y +
    u * u * u
  );
}

export function easeOrganic(t: number): number {
  return cubicBezierEase(t, 0.4, 0, 0.2, 1);
}

export function easePrecise(t: number): number {
  return cubicBezierEase(t, 0.2, 0, 0, 1);
}

export function easeExpressive(t: number): number {
  return cubicBezierEase(t, 0.34, 1.22, 0.64, 1);
}
