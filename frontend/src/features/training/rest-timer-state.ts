export const TRAINING_REST_STORAGE_PREFIX = "entrenate.training_rest.v1:";
const MAX_REST_SECONDS = 3600;

export type RestTimerStatus = "running" | "paused" | "completed";

export type RegisteredSetSummary = {
  exerciseName: string;
  setNumber: number;
  peso: number;
  repeticiones: number;
  rir: number | null;
};

export type PersistedRestTimerState = {
  version: 1;
  userId: string;
  sessionId: string;
  sourceExerciseSessionId: string;
  targetExerciseSessionId: string;
  targetSetNumber: number;
  totalSeconds: number;
  startedAtMs: number;
  endsAtMs: number | null;
  pausedRemainingSeconds: number | null;
  status: RestTimerStatus;
  lastRegisteredSet?: RegisteredSetSummary | null;
};

export type StorageLike = Pick<Storage, "getItem" | "setItem" | "removeItem" | "key" | "length">;

export function getRestTimerStorageKey(userId: string, sessionId: string): string {
  return `${TRAINING_REST_STORAGE_PREFIX}${userId}:${sessionId}`;
}

export function formatRestClock(totalSeconds: number): string {
  const safe = Math.max(0, Math.floor(totalSeconds));
  const minutes = Math.floor(safe / 60);
  const seconds = safe % 60;
  return `${String(minutes).padStart(2, "0")}:${String(seconds).padStart(2, "0")}`;
}

export function createRunningRestTimer(params: {
  userId: string;
  sessionId: string;
  sourceExerciseSessionId: string;
  targetExerciseSessionId: string;
  targetSetNumber: number;
  totalSeconds: number;
  lastRegisteredSet?: RegisteredSetSummary | null;
  nowMs?: number;
}): PersistedRestTimerState {
  const nowMs = params.nowMs ?? Date.now();
  const safeTotal = Math.min(MAX_REST_SECONDS, Math.max(1, Math.round(params.totalSeconds)));
  return {
    version: 1,
    userId: params.userId,
    sessionId: params.sessionId,
    sourceExerciseSessionId: params.sourceExerciseSessionId,
    targetExerciseSessionId: params.targetExerciseSessionId,
    targetSetNumber: params.targetSetNumber,
    totalSeconds: safeTotal,
    startedAtMs: nowMs,
    endsAtMs: nowMs + safeTotal * 1000,
    pausedRemainingSeconds: null,
    status: "running",
    lastRegisteredSet: params.lastRegisteredSet ?? null,
  };
}

export function getRemainingRestSeconds(
  state: PersistedRestTimerState,
  nowMs: number = Date.now(),
): number {
  if (state.status === "completed") return 0;
  if (state.status === "paused") {
    return Math.max(0, Math.round(state.pausedRemainingSeconds ?? 0));
  }
  if (state.endsAtMs === null) return 0;
  return Math.max(0, Math.ceil((state.endsAtMs - nowMs) / 1000));
}

export function resolveRestTimerTick(
  state: PersistedRestTimerState,
  nowMs: number = Date.now(),
): PersistedRestTimerState {
  if (state.status !== "running") return state;
  const remaining = getRemainingRestSeconds(state, nowMs);
  if (remaining > 0) return state;
  return {
    ...state,
    endsAtMs: state.endsAtMs ?? nowMs,
    pausedRemainingSeconds: 0,
    status: "completed",
  };
}

export function pauseRestTimer(
  state: PersistedRestTimerState,
  nowMs: number = Date.now(),
): PersistedRestTimerState {
  if (state.status !== "running") return state;
  const remaining = getRemainingRestSeconds(state, nowMs);
  if (remaining <= 0) {
    return {
      ...state,
      endsAtMs: state.endsAtMs ?? nowMs,
      pausedRemainingSeconds: 0,
      status: "completed",
    };
  }
  return {
    ...state,
    endsAtMs: null,
    pausedRemainingSeconds: remaining,
    status: "paused",
  };
}

export function resumeRestTimer(
  state: PersistedRestTimerState,
  nowMs: number = Date.now(),
): PersistedRestTimerState {
  if (state.status !== "paused") return state;
  const remaining = Math.max(0, Math.round(state.pausedRemainingSeconds ?? 0));
  if (remaining <= 0) {
    return {
      ...state,
      endsAtMs: nowMs,
      pausedRemainingSeconds: 0,
      status: "completed",
    };
  }
  return {
    ...state,
    endsAtMs: nowMs + remaining * 1000,
    pausedRemainingSeconds: null,
    status: "running",
  };
}

export function adjustRestTimer(
  state: PersistedRestTimerState,
  deltaSeconds: number,
  nowMs: number = Date.now(),
): PersistedRestTimerState {
  const currentRemaining = getRemainingRestSeconds(state, nowMs);
  const nextRemaining = Math.min(MAX_REST_SECONDS, Math.max(0, currentRemaining + deltaSeconds));

  if (nextRemaining <= 0) {
    return {
      ...state,
      endsAtMs: nowMs,
      pausedRemainingSeconds: 0,
      status: "completed",
    };
  }

  if (state.status === "paused") {
    return {
      ...state,
      endsAtMs: null,
      pausedRemainingSeconds: nextRemaining,
      status: "paused",
    };
  }

  return {
    ...state,
    endsAtMs: nowMs + nextRemaining * 1000,
    pausedRemainingSeconds: null,
    status: "running",
  };
}

export function resetRestTimer(
  state: PersistedRestTimerState,
  nowMs: number = Date.now(),
): PersistedRestTimerState {
  const safeTotal = Math.min(MAX_REST_SECONDS, Math.max(1, Math.round(state.totalSeconds)));
  return {
    ...state,
    totalSeconds: safeTotal,
    startedAtMs: nowMs,
    endsAtMs: nowMs + safeTotal * 1000,
    pausedRemainingSeconds: null,
    status: "running",
  };
}

function isValidRegisteredSetSummary(value: unknown): value is RegisteredSetSummary {
  if (!value || typeof value !== "object") return false;
  const candidate = value as Record<string, unknown>;
  return (
    typeof candidate.exerciseName === "string" &&
    typeof candidate.setNumber === "number" &&
    Number.isFinite(candidate.setNumber) &&
    typeof candidate.peso === "number" &&
    Number.isFinite(candidate.peso) &&
    typeof candidate.repeticiones === "number" &&
    Number.isFinite(candidate.repeticiones) &&
    (candidate.rir === null || (typeof candidate.rir === "number" && Number.isFinite(candidate.rir)))
  );
}

function isValidPersistedRestTimer(value: unknown): value is PersistedRestTimerState {
  if (!value || typeof value !== "object") return false;
  const candidate = value as Record<string, unknown>;
  const validStatus =
    candidate.status === "running" ||
    candidate.status === "paused" ||
    candidate.status === "completed";

  if (
    candidate.version !== 1 ||
    typeof candidate.userId !== "string" ||
    candidate.userId.length === 0 ||
    typeof candidate.sessionId !== "string" ||
    candidate.sessionId.length === 0 ||
    typeof candidate.sourceExerciseSessionId !== "string" ||
    typeof candidate.targetExerciseSessionId !== "string" ||
    typeof candidate.targetSetNumber !== "number" ||
    !Number.isInteger(candidate.targetSetNumber) ||
    candidate.targetSetNumber < 1 ||
    typeof candidate.totalSeconds !== "number" ||
    !Number.isFinite(candidate.totalSeconds) ||
    candidate.totalSeconds <= 0 ||
    typeof candidate.startedAtMs !== "number" ||
    !Number.isFinite(candidate.startedAtMs) ||
    (candidate.endsAtMs !== null &&
      (typeof candidate.endsAtMs !== "number" || !Number.isFinite(candidate.endsAtMs))) ||
    (candidate.pausedRemainingSeconds !== null &&
      (typeof candidate.pausedRemainingSeconds !== "number" ||
        !Number.isFinite(candidate.pausedRemainingSeconds))) ||
    !validStatus
  ) {
    return false;
  }

  if (
    candidate.lastRegisteredSet !== undefined &&
    candidate.lastRegisteredSet !== null &&
    !isValidRegisteredSetSummary(candidate.lastRegisteredSet)
  ) {
    return false;
  }

  return true;
}

export function readPersistedRestTimer(
  storage: StorageLike | null | undefined,
  userId: string,
  sessionId: string,
  nowMs: number = Date.now(),
): PersistedRestTimerState | null {
  if (!storage || !userId || !sessionId) return null;
  const key = getRestTimerStorageKey(userId, sessionId);
  try {
    const raw = storage.getItem(key);
    if (!raw) return null;
    const parsed: unknown = JSON.parse(raw);
    if (!isValidPersistedRestTimer(parsed)) {
      storage.removeItem(key);
      return null;
    }
    if (parsed.userId !== userId || parsed.sessionId !== sessionId) {
      return null;
    }
    return resolveRestTimerTick(parsed, nowMs);
  } catch {
    try {
      storage.removeItem(key);
    } catch {
      // Ignore storage cleanup errors
    }
    return null;
  }
}

export function writePersistedRestTimer(
  storage: StorageLike | null | undefined,
  state: PersistedRestTimerState,
): void {
  if (!storage) return;
  try {
    storage.setItem(getRestTimerStorageKey(state.userId, state.sessionId), JSON.stringify(state));
  } catch {
    // Ignore quota or privacy-mode storage errors
  }
}

export function clearPersistedRestTimer(
  storage: StorageLike | null | undefined,
  userId: string,
  sessionId: string,
): void {
  if (!storage || !userId || !sessionId) return;
  try {
    storage.removeItem(getRestTimerStorageKey(userId, sessionId));
  } catch {
    // Ignore storage cleanup errors
  }
}

export function clearAllTrainingRestTimers(storage?: StorageLike | null): void {
  const target =
    storage ?? (typeof window !== "undefined" ? window.sessionStorage : null);
  if (!target) return;
  try {
    const keysToRemove: string[] = [];
    for (let index = 0; index < target.length; index += 1) {
      const key = target.key(index);
      if (key?.startsWith(TRAINING_REST_STORAGE_PREFIX)) {
        keysToRemove.push(key);
      }
    }
    for (const key of keysToRemove) {
      target.removeItem(key);
    }
  } catch {
    // Ignore storage cleanup errors
  }
}

export function reconcileRestTimerWithTarget(
  timer: PersistedRestTimerState | null,
  sessionId: string | null,
  authoritativeTarget: { exerciseId: string; setNumber: number } | null,
): PersistedRestTimerState | null {
  if (!timer || !sessionId || !authoritativeTarget) return null;
  if (timer.sessionId !== sessionId) return null;

  if (
    timer.targetExerciseSessionId !== authoritativeTarget.exerciseId ||
    timer.targetSetNumber !== authoritativeTarget.setNumber
  ) {
    return null;
  }

  return timer;
}
