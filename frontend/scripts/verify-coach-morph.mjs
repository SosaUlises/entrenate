import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const scriptDirectory = path.dirname(fileURLToPath(import.meta.url));
const geometryModuleUrl = pathToFileURL(
  path.resolve(scriptDirectory, "../src/components/ui/coach-eyes-geometry.ts"),
).href;

const {
  COACH_EXPRESSIONS,
  COACH_EYES_VIEWBOX,
  COACH_EYE_CENTER_Y,
  COACH_EYE_LEFT_CENTER_X,
  COACH_EYE_RIGHT_CENTER_X,
  EXPRESSION_CONTOURS,
  SEGMENT_COUNT,
  interpolateContour,
} = await import(geometryModuleUrl);

const [vbMinX, vbMinY, vbWidth, vbHeight] = COACH_EYES_VIEWBOX.split(" ").map(Number);
const vbMaxX = vbMinX + vbWidth;
const vbMaxY = vbMinY + vbHeight;

function sampleContour(contour, cx, cy, substeps = 10) {
  const pts = [];
  for (let i = 0; i < SEGMENT_COUNT; i += 1) {
    const a = contour[i];
    const b = contour[(i + 1) % SEGMENT_COUNT];
    for (let s = 0; s < substeps; s += 1) {
      const t = s / substeps;
      const inv = 1 - t;
      const x =
        inv * inv * inv * a.x +
        3 * inv * inv * t * a.outX +
        3 * inv * t * t * b.inX +
        t * t * t * b.x;
      const y =
        inv * inv * inv * a.y +
        3 * inv * inv * t * a.outY +
        3 * inv * t * t * b.inY +
        t * t * t * b.y;
      pts.push({ x: x + cx, y: y + cy });
    }
  }
  return pts;
}

function signedArea(pts) {
  let area = 0;
  for (let i = 0; i < pts.length; i += 1) {
    const a = pts[i];
    const b = pts[(i + 1) % pts.length];
    area += a.x * b.y - b.x * a.y;
  }
  return area / 2;
}

function ccw(A, B, C) {
  return (C.y - A.y) * (B.x - A.x) > (B.y - A.y) * (C.x - A.x);
}

function segmentsIntersect(A, B, C, D) {
  return ccw(A, C, D) !== ccw(B, C, D) && ccw(A, B, C) !== ccw(A, B, D);
}

function countSelfIntersections(pts) {
  const n = pts.length;
  let hits = 0;
  for (let i = 0; i < n; i += 1) {
    const a = pts[i];
    const b = pts[(i + 1) % n];
    for (let j = i + 2; j < n; j += 1) {
      if (i === 0 && j === n - 1) continue;
      const c = pts[j];
      const d = pts[(j + 1) % n];
      if (segmentsIntersect(a, b, c, d)) hits += 1;
    }
  }
  return hits;
}

let failures = 0;
let minGap = Infinity;
let minArea = Infinity;
const bounds = { minX: Infinity, maxX: -Infinity, minY: Infinity, maxY: -Infinity };

for (const from of COACH_EXPRESSIONS) {
  for (const to of COACH_EXPRESSIONS) {
    for (let step = 0; step <= 10; step += 1) {
      const t = step / 10;
      const left = interpolateContour(
        EXPRESSION_CONTOURS[from].left,
        EXPRESSION_CONTOURS[to].left,
        t,
      );
      const right = interpolateContour(
        EXPRESSION_CONTOURS[from].right,
        EXPRESSION_CONTOURS[to].right,
        t,
      );

      const leftPts = sampleContour(left, COACH_EYE_LEFT_CENTER_X, COACH_EYE_CENTER_Y);
      const rightPts = sampleContour(right, COACH_EYE_RIGHT_CENTER_X, COACH_EYE_CENTER_Y);

      const leftArea = signedArea(leftPts);
      const rightArea = signedArea(rightPts);
      const leftHits = countSelfIntersections(leftPts);
      const rightHits = countSelfIntersections(rightPts);

      const leftMaxX = Math.max(...leftPts.map((p) => p.x));
      const rightMinX = Math.min(...rightPts.map((p) => p.x));
      const gap = rightMinX - leftMaxX;

      minGap = Math.min(minGap, gap);
      minArea = Math.min(minArea, leftArea, rightArea);

      let outOfBounds = false;
      for (const p of [...leftPts, ...rightPts]) {
        bounds.minX = Math.min(bounds.minX, p.x);
        bounds.maxX = Math.max(bounds.maxX, p.x);
        bounds.minY = Math.min(bounds.minY, p.y);
        bounds.maxY = Math.max(bounds.maxY, p.y);
        if (p.x < vbMinX || p.x > vbMaxX || p.y < vbMinY || p.y > vbMaxY) {
          outOfBounds = true;
        }
      }

      if (
        leftHits > 0 ||
        rightHits > 0 ||
        leftArea <= 500 ||
        rightArea <= 500 ||
        gap < 10 ||
        outOfBounds
      ) {
        failures += 1;
        if (failures <= 15) {
          console.error(
            `FAIL ${from} -> ${to} @ t=${t}: leftHits=${leftHits}, rightHits=${rightHits}, leftArea=${leftArea.toFixed(0)}, rightArea=${rightArea.toFixed(0)}, gap=${gap.toFixed(1)}, outOfBounds=${outOfBounds}`,
          );
        }
      }
    }
  }
}

const totalTransitions = COACH_EXPRESSIONS.length * COACH_EXPRESSIONS.length;
const totalFrames = totalTransitions * 11;
console.log(
  `Verified ${totalTransitions} directed transitions (${totalFrames} interpolated frames). Failures: ${failures}`,
);
console.log(
  `Min eye gap: ${minGap.toFixed(2)}u | Min signed area: ${minArea.toFixed(0)}u^2`,
);
console.log(
  `Bounds: x=[${bounds.minX.toFixed(1)}, ${bounds.maxX.toFixed(1)}], y=[${bounds.minY.toFixed(1)}, ${bounds.maxY.toFixed(1)}] inside viewBox x=[${vbMinX}, ${vbMaxX}], y=[${vbMinY}, ${vbMaxY}]`,
);

if (failures > 0) {
  process.exit(1);
}
