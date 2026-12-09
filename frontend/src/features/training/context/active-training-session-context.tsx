"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from "react";
import { getActiveTrainingSessionAction } from "../actions/training.actions";
import {
  adjustRestTimer,
  clearPersistedRestTimer,
  createRunningRestTimer,
  getRemainingRestSeconds,
  pauseRestTimer,
  readPersistedRestTimer,
  reconcileRestTimerWithTarget,
  resetRestTimer,
  resolveRestTimerTick,
  resumeRestTimer,
  writePersistedRestTimer,
  type PersistedRestTimerState,
  type RegisteredSetSummary,
} from "../rest-timer-state";
import { getFirstMissingTarget } from "../training-position";
import type { TrainingSession } from "../types/training.types";

export type StartRestTimerInput = {
  session: TrainingSession;
  sourceExerciseSessionId: string;
  targetExerciseSessionId: string;
  targetSetNumber: number;
  totalSeconds: number;
  lastRegisteredSet?: RegisteredSetSummary | null;
};

type ActiveTrainingSessionContextValue = {
  activeSession: TrainingSession | null;
  isLoaded: boolean;
  restTimer: PersistedRestTimerState | null;
  remainingSeconds: number;
  syncSession: (session: TrainingSession | null) => void;
  clearAccreditedSession: (sessionId?: string | null) => void;
  refreshActiveSession: () => Promise<void>;
  startRest: (input: StartRestTimerInput) => void;
  pauseRest: () => void;
  resumeRest: () => void;
  adjustRest: (deltaSeconds: number) => void;
  resetRest: () => void;
  dismissRest: () => void;
};

const ActiveTrainingSessionContext =
  createContext<ActiveTrainingSessionContextValue | null>(null);

function getBrowserSessionStorage(): Storage | null {
  if (typeof window === "undefined") return null;
  try {
    return window.sessionStorage;
  } catch {
    return null;
  }
}

export function ActiveTrainingSessionProvider({
  children,
  userId,
}: {
  children: ReactNode;
  userId: string;
}) {
  const [activeSession, setActiveSession] = useState<TrainingSession | null>(null);
  const [isLoaded, setIsLoaded] = useState(false);
  const [restTimer, setRestTimer] = useState<PersistedRestTimerState | null>(null);
  const [nowMs, setNowMs] = useState<number>(() => Date.now());

  const activeSessionRef = useRef<TrainingSession | null>(null);
  const restTimerRef = useRef<PersistedRestTimerState | null>(null);

  useEffect(() => {
    activeSessionRef.current = activeSession;
  }, [activeSession]);

  useEffect(() => {
    restTimerRef.current = restTimer;
  }, [restTimer]);

  const applyTimerState = useCallback(
    (next: PersistedRestTimerState | null, sessionIdForClear?: string | null) => {
      restTimerRef.current = next;
      setRestTimer(next);
      setNowMs(Date.now());
      const storage = getBrowserSessionStorage();
      if (next) {
        writePersistedRestTimer(storage, next);
      } else {
        const targetSessionId = sessionIdForClear ?? activeSessionRef.current?.id ?? null;
        if (targetSessionId) {
          clearPersistedRestTimer(storage, userId, targetSessionId);
        }
      }
    },
    [userId],
  );

  const syncSession = useCallback(
    (nextSession: TrainingSession | null) => {
      const previousSessionId = activeSessionRef.current?.id ?? null;
      activeSessionRef.current = nextSession;
      setActiveSession(nextSession);
      setIsLoaded(true);

      const storage = getBrowserSessionStorage();
      if (!nextSession) {
        if (previousSessionId) {
          clearPersistedRestTimer(storage, userId, previousSessionId);
        }
        restTimerRef.current = null;
        setRestTimer(null);
        return;
      }

      if (previousSessionId && previousSessionId !== nextSession.id) {
        clearPersistedRestTimer(storage, userId, previousSessionId);
      }

      const now = Date.now();
      const candidate =
        restTimerRef.current && restTimerRef.current.sessionId === nextSession.id
          ? resolveRestTimerTick(restTimerRef.current, now)
          : readPersistedRestTimer(storage, userId, nextSession.id, now);

      const authoritativeTarget = getFirstMissingTarget(nextSession);
      const reconciled = reconcileRestTimerWithTarget(
        candidate,
        nextSession.id,
        authoritativeTarget
          ? {
              exerciseId: authoritativeTarget.exercise.id,
              setNumber: authoritativeTarget.setNumber,
            }
          : null,
      );
      if (reconciled) {
        restTimerRef.current = reconciled;
        setRestTimer(reconciled);
        writePersistedRestTimer(storage, reconciled);
      } else {
        if (candidate) {
          clearPersistedRestTimer(storage, userId, nextSession.id);
        }
        restTimerRef.current = null;
        setRestTimer(null);
      }
      setNowMs(now);
    },
    [userId],
  );

  const clearAccreditedSession = useCallback(
    (sessionId?: string | null) => {
      const targetId = sessionId ?? activeSessionRef.current?.id ?? null;
      const storage = getBrowserSessionStorage();
      if (targetId) {
        clearPersistedRestTimer(storage, userId, targetId);
      }
      activeSessionRef.current = null;
      restTimerRef.current = null;
      setActiveSession(null);
      setRestTimer(null);
      setIsLoaded(true);
    },
    [userId],
  );

  const refreshActiveSession = useCallback(async () => {
    try {
      const result = await getActiveTrainingSessionAction();
      if (result.status === "success") {
        syncSession(result.data);
      } else if (result.status === "not-found") {
        syncSession(null);
      } else {
        setIsLoaded(true);
      }
    } catch {
      setIsLoaded(true);
    }
  }, [syncSession]);

  useEffect(() => {
    let active = true;
    void getActiveTrainingSessionAction().then(
      (result) => {
        if (!active) return;
        if (result.status === "success") {
          syncSession(result.data);
        } else if (result.status === "not-found") {
          syncSession(null);
        } else {
          setIsLoaded(true);
        }
      },
      () => {
        if (active) setIsLoaded(true);
      },
    );
    return () => {
      active = false;
    };
  }, [syncSession]);

  // Single shared timestamp-driven tick only while a rest timer is running
  useEffect(() => {
    if (restTimer?.status !== "running") return;

    const tick = () => {
      const now = Date.now();
      setNowMs(now);
      const current = restTimerRef.current;
      if (!current || current.status !== "running") return;
      const resolved = resolveRestTimerTick(current, now);
      if (resolved !== current) {
        applyTimerState(resolved);
      }
    };

    const interval = window.setInterval(tick, 250);
    const handleVisibility = () => {
      if (document.visibilityState === "visible") {
        tick();
      }
    };

    document.addEventListener("visibilitychange", handleVisibility);
    return () => {
      window.clearInterval(interval);
      document.removeEventListener("visibilitychange", handleVisibility);
    };
  }, [applyTimerState, restTimer?.status]);

  const startRest = useCallback(
    (input: StartRestTimerInput) => {
      const next = createRunningRestTimer({
        userId,
        sessionId: input.session.id,
        sourceExerciseSessionId: input.sourceExerciseSessionId,
        targetExerciseSessionId: input.targetExerciseSessionId,
        targetSetNumber: input.targetSetNumber,
        totalSeconds: input.totalSeconds,
        lastRegisteredSet: input.lastRegisteredSet ?? null,
        nowMs: Date.now(),
      });
      activeSessionRef.current = input.session;
      setActiveSession(input.session);
      applyTimerState(next);
    },
    [applyTimerState, userId],
  );

  const pauseRest = useCallback(() => {
    const current = restTimerRef.current;
    if (!current) return;
    applyTimerState(pauseRestTimer(current, Date.now()));
  }, [applyTimerState]);

  const resumeRest = useCallback(() => {
    const current = restTimerRef.current;
    if (!current) return;
    applyTimerState(resumeRestTimer(current, Date.now()));
  }, [applyTimerState]);

  const adjustRest = useCallback(
    (deltaSeconds: number) => {
      const current = restTimerRef.current;
      if (!current) return;
      applyTimerState(adjustRestTimer(current, deltaSeconds, Date.now()));
    },
    [applyTimerState],
  );

  const resetRest = useCallback(() => {
    const current = restTimerRef.current;
    if (!current) return;
    applyTimerState(resetRestTimer(current, Date.now()));
  }, [applyTimerState]);

  const dismissRest = useCallback(() => {
    applyTimerState(null);
  }, [applyTimerState]);

  const remainingSeconds = restTimer ? getRemainingRestSeconds(restTimer, nowMs) : 0;

  const value = useMemo<ActiveTrainingSessionContextValue>(
    () => ({
      activeSession,
      isLoaded,
      restTimer,
      remainingSeconds,
      syncSession,
      clearAccreditedSession,
      refreshActiveSession,
      startRest,
      pauseRest,
      resumeRest,
      adjustRest,
      resetRest,
      dismissRest,
    }),
    [
      activeSession,
      isLoaded,
      restTimer,
      remainingSeconds,
      syncSession,
      clearAccreditedSession,
      refreshActiveSession,
      startRest,
      pauseRest,
      resumeRest,
      adjustRest,
      resetRest,
      dismissRest,
    ],
  );

  return (
    <ActiveTrainingSessionContext.Provider value={value}>
      {children}
    </ActiveTrainingSessionContext.Provider>
  );
}

export function useActiveTrainingSession(): ActiveTrainingSessionContextValue {
  const context = useContext(ActiveTrainingSessionContext);
  if (!context) {
    throw new Error("useActiveTrainingSession must be used within ActiveTrainingSessionProvider");
  }
  return context;
}
