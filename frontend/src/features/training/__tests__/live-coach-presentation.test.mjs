import assert from "node:assert/strict";
import test from "node:test";
import {
  formatCaptureClock,
  mapLiveCoachVisualState,
  parsePendingSetSummary,
} from "../live-coach-presentation.ts";

test("mapLiveCoachVisualState maps all operational states coherently", () => {
  assert.deepEqual(mapLiveCoachVisualState("idle", false), {
    eyesExpression: "neutral",
    eyesOperationalState: "available",
    micState: "available",
    caption: "Hablar con el Coach",
    dockStatusLabel: "Disponible",
  });

  assert.equal(mapLiveCoachVisualState("listening", false).micState, "listening");
  assert.equal(mapLiveCoachVisualState("transcribing", false).micState, "processing");
  assert.equal(mapLiveCoachVisualState("answering", false).eyesOperationalState, "processing");
  assert.equal(mapLiveCoachVisualState("speaking", false).micState, "responding");
  assert.equal(mapLiveCoachVisualState("success", true).micState, "waitingConfirmation");
  assert.equal(mapLiveCoachVisualState("error", false).eyesExpression, "concern");
});

test("formatCaptureClock formats elapsed seconds as MM:SS", () => {
  assert.equal(formatCaptureClock(0), "00:00");
  assert.equal(formatCaptureClock(4), "00:04");
  assert.equal(formatCaptureClock(65), "01:05");
});

test("parsePendingSetSummary parses RegisterCurrentSet metrics accurately without inventing fields", () => {
  const withRir = parsePendingSetSummary({
    actionId: "a1",
    type: "RegisterCurrentSet",
    summary: "Press banca con barra · Serie 3 · 72.5 kg · 8 reps · RIR 1",
    expiresAtUtc: "2026-12-09T12:00:00Z",
  });
  assert.deepEqual(withRir, {
    title: "¿Registro esta serie?",
    subtitle: "Press banca con barra · Serie 3",
    weight: "72.5",
    reps: "8",
    rir: "1",
  });

  const withoutRir = parsePendingSetSummary({
    actionId: "a2",
    type: "RegisterCurrentSet",
    summary: "Curl con barra EZ · Serie 2 · 20 kg · 10 reps · Sin RIR",
    expiresAtUtc: "2026-12-09T12:00:00Z",
  });
  assert.equal(withoutRir?.rir, "—");

  const nonSet = parsePendingSetSummary({
    actionId: "a3",
    type: "SkipCurrentExercise",
    summary: "Saltar Remo con barra",
    expiresAtUtc: "2026-12-09T12:00:00Z",
  });
  assert.equal(nonSet, null);
});
