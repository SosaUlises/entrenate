import assert from "node:assert/strict";
import test from "node:test";
import {
  adjustRestTimer,
  clearAllTrainingRestTimers,
  clearPersistedRestTimer,
  createRunningRestTimer,
  formatRestClock,
  getRemainingRestSeconds,
  getRestTimerStorageKey,
  pauseRestTimer,
  readPersistedRestTimer,
  reconcileRestTimerWithTarget,
  resetRestTimer,
  resolveRestTimerTick,
  resumeRestTimer,
  writePersistedRestTimer,
} from "../rest-timer-state.ts";

function createMemoryStorage() {
  const store = new Map();
  return {
    get length() {
      return store.size;
    },
    key(index) {
      return [...store.keys()][index] ?? null;
    },
    getItem(key) {
      return store.has(key) ? store.get(key) : null;
    },
    setItem(key, value) {
      store.set(key, String(value));
    },
    removeItem(key) {
      store.delete(key);
    },
  };
}

test("createRunningRestTimer derives remaining seconds from timestamps without drift", () => {
  const t0 = 1_700_000_000_000;
  const timer = createRunningRestTimer({
    userId: "user-1",
    sessionId: "sess-1",
    sourceExerciseSessionId: "ex-sess-1",
    targetExerciseSessionId: "ex-sess-1",
    targetSetNumber: 2,
    totalSeconds: 120,
    nowMs: t0,
  });

  assert.equal(getRemainingRestSeconds(timer, t0), 120);
  assert.equal(getRemainingRestSeconds(timer, t0 + 42_000), 78);
  assert.equal(formatRestClock(78), "01:18");
  assert.equal(getRemainingRestSeconds(timer, t0 + 130_000), 0);
});

test("pauseRestTimer and resumeRestTimer freeze remaining seconds and recompute endsAtMs", () => {
  const t0 = 1_700_000_000_000;
  const running = createRunningRestTimer({
    userId: "user-1",
    sessionId: "sess-1",
    sourceExerciseSessionId: "ex-sess-1",
    targetExerciseSessionId: "ex-sess-1",
    targetSetNumber: 2,
    totalSeconds: 90,
    nowMs: t0,
  });

  const paused = pauseRestTimer(running, t0 + 30_000);
  assert.equal(paused.status, "paused");
  assert.equal(paused.endsAtMs, null);
  assert.equal(paused.pausedRemainingSeconds, 60);
  // Even 5 minutes later while paused, remaining stays 60s
  assert.equal(getRemainingRestSeconds(paused, t0 + 330_000), 60);

  const resumed = resumeRestTimer(paused, t0 + 330_000);
  assert.equal(resumed.status, "running");
  assert.equal(resumed.pausedRemainingSeconds, null);
  assert.equal(getRemainingRestSeconds(resumed, t0 + 330_000), 60);
  assert.equal(getRemainingRestSeconds(resumed, t0 + 345_000), 45);
});

test("adjustRestTimer supports +/-15s while preserving original totalSeconds prescription", () => {
  const t0 = 1_700_000_000_000;
  const running = createRunningRestTimer({
    userId: "user-1",
    sessionId: "sess-1",
    sourceExerciseSessionId: "ex-sess-1",
    targetExerciseSessionId: "ex-sess-1",
    targetSetNumber: 2,
    totalSeconds: 60,
    nowMs: t0,
  });

  const plus15 = adjustRestTimer(running, 15, t0 + 10_000);
  assert.equal(plus15.totalSeconds, 60, "Original exercise prescription must remain unchanged");
  assert.equal(getRemainingRestSeconds(plus15, t0 + 10_000), 65);

  const zeroed = adjustRestTimer(running, -120, t0 + 10_000);
  assert.equal(zeroed.status, "completed");
  assert.equal(getRemainingRestSeconds(zeroed, t0 + 10_000), 0);

  const revived = adjustRestTimer(zeroed, 15, t0 + 12_000);
  assert.equal(revived.status, "running");
  assert.equal(getRemainingRestSeconds(revived, t0 + 12_000), 15);
});

test("resetRestTimer restores prescribed totalSeconds from paused or completed state", () => {
  const t0 = 1_700_000_000_000;
  const timer = createRunningRestTimer({
    userId: "user-1",
    sessionId: "sess-1",
    sourceExerciseSessionId: "ex-sess-1",
    targetExerciseSessionId: "ex-sess-1",
    targetSetNumber: 2,
    totalSeconds: 120,
    nowMs: t0,
  });

  const expired = resolveRestTimerTick(timer, t0 + 125_000);
  assert.equal(expired.status, "completed");
  assert.equal(getRemainingRestSeconds(expired, t0 + 125_000), 0);

  const restarted = resetRestTimer(expired, t0 + 130_000);
  assert.equal(restarted.status, "running");
  assert.equal(restarted.totalSeconds, 120);
  assert.equal(getRemainingRestSeconds(restarted, t0 + 130_000), 120);
});

test("sessionStorage persistence isolates by userId/sessionId, recovers across reload, and clears on finish/logout", () => {
  const storage = createMemoryStorage();
  const t0 = 1_700_000_000_000;
  const timer = createRunningRestTimer({
    userId: "user-1",
    sessionId: "sess-1",
    sourceExerciseSessionId: "ex-sess-1",
    targetExerciseSessionId: "ex-sess-1",
    targetSetNumber: 2,
    totalSeconds: 90,
    lastRegisteredSet: {
      exerciseName: "Press banca con barra",
      setNumber: 1,
      peso: 70,
      repeticiones: 9,
      rir: null,
    },
    nowMs: t0,
  });

  writePersistedRestTimer(storage, timer);
  assert.ok(storage.getItem(getRestTimerStorageKey("user-1", "sess-1")));

  // Different user or different session cannot read it
  assert.equal(readPersistedRestTimer(storage, "user-2", "sess-1", t0 + 10_000), null);
  assert.equal(readPersistedRestTimer(storage, "user-1", "sess-2", t0 + 10_000), null);

  // Same user/session recovers accurately after navigation/reload
  const recovered = readPersistedRestTimer(storage, "user-1", "sess-1", t0 + 25_000);
  assert.ok(recovered);
  assert.equal(recovered.status, "running");
  assert.equal(getRemainingRestSeconds(recovered, t0 + 25_000), 65);
  assert.equal(recovered.lastRegisteredSet?.rir, null);

  // If expired while away/reloading, recovers directly in completed (00:00) state
  const recoveredExpired = readPersistedRestTimer(storage, "user-1", "sess-1", t0 + 120_000);
  assert.ok(recoveredExpired);
  assert.equal(recoveredExpired.status, "completed");
  assert.equal(getRemainingRestSeconds(recoveredExpired, t0 + 120_000), 0);

  // Accredited finish cleanup
  clearPersistedRestTimer(storage, "user-1", "sess-1");
  assert.equal(readPersistedRestTimer(storage, "user-1", "sess-1", t0 + 10_000), null);

  // Logout cleanup removes all rest keys without touching unrelated keys
  storage.setItem("unrelated.key", "keep");
  writePersistedRestTimer(storage, timer);
  clearAllTrainingRestTimers(storage);
  assert.equal(storage.getItem("unrelated.key"), "keep");
  assert.equal(storage.getItem(getRestTimerStorageKey("user-1", "sess-1")), null);
});

test("reconcileRestTimerWithTarget discards stale rest timers and completed sessions", () => {
  const t0 = 1_700_000_000_000;
  const matchingTimer = createRunningRestTimer({
    userId: "user-1",
    sessionId: "sess-1",
    sourceExerciseSessionId: "ex-sess-1",
    targetExerciseSessionId: "ex-sess-1",
    targetSetNumber: 2,
    totalSeconds: 120,
    nowMs: t0,
  });

  assert.equal(
    reconcileRestTimerWithTarget(matchingTimer, "sess-1", { exerciseId: "ex-sess-1", setNumber: 2 }),
    matchingTimer,
  );
  // Session ready to finish (no missing target)
  assert.equal(reconcileRestTimerWithTarget(matchingTimer, "sess-1", null), null);
  // Stale target set
  assert.equal(
    reconcileRestTimerWithTarget(matchingTimer, "sess-1", { exerciseId: "ex-sess-1", setNumber: 3 }),
    null,
  );
  // Different session
  assert.equal(
    reconcileRestTimerWithTarget(matchingTimer, "sess-2", { exerciseId: "ex-sess-1", setNumber: 2 }),
    null,
  );
});
