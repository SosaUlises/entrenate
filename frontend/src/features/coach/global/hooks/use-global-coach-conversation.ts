"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import {
  createGlobalCoachConversationAction,
  deleteGlobalCoachConversationAction,
  getGlobalCoachTurnsAction,
  sendGlobalCoachTurnAction,
  type GlobalCoachActionResult,
} from "../actions/global-coach.actions";
import {
  GLOBAL_COACH_MAX_MESSAGE_CHARS,
  type GlobalCoachErrorKind,
  type GlobalCoachNormalizedTurn,
} from "../types/global-coach.types";
import {
  clearAllInitialTurnHandoffs,
  clearInitialTurnHandoff,
  peekInitialTurnHandoff,
  stageInitialTurnHandoff,
} from "../utils/global-coach-handoff-draft";
import {
  clearAllComposerDrafts,
  clearComposerDraft,
  readComposerDraft,
  writeComposerDraft,
} from "../utils/global-coach-composer-draft";
import {
  createClientTurnId,
  mergeGlobalCoachTurns,
} from "../utils/global-coach-validation";

export type PendingGlobalCoachTurn = {
  clientTurnId: string;
  userMessage: string;
  createdAtUtc: string;
};

export type FailedGlobalCoachTurn = {
  clientTurnId: string;
  userMessage: string;
  message: string;
  kind: GlobalCoachErrorKind | "conflict";
  retryable: boolean;
};

export type GlobalCoachConversationError = {
  kind: GlobalCoachErrorKind | "conflict";
  message: string;
  retryable: boolean;
};

export type UseGlobalCoachConversationOptions = {
  conversationId: string | null;
  userScope?: string | null;
  pageSize?: number;
  autoLoad?: boolean;
  onUnauthenticated?: () => void;
};

export type UseGlobalCoachConversationResult = {
  conversationId: string | null;
  turns: GlobalCoachNormalizedTurn[];
  pendingTurn: PendingGlobalCoachTurn | null;
  failedTurn: FailedGlobalCoachTurn | null;
  draft: string;
  setDraft: (value: string) => void;
  hasMore: boolean;
  isLoading: boolean;
  isLoadingOlder: boolean;
  isSending: boolean;
  isDeleting: boolean;
  isNotFound: boolean;
  error: GlobalCoachConversationError | null;
  sendMessage: (overrideMessage?: string, overrideClientTurnId?: string) => Promise<boolean>;
  retryLastFailedTurn: () => Promise<boolean>;
  loadOlderTurns: () => Promise<boolean>;
  refresh: () => Promise<boolean>;
  deleteConversation: () => Promise<boolean>;
  clearError: () => void;
};

const DEFAULT_PAGE_SIZE = 20;

export function useGlobalCoachConversation(
  options: UseGlobalCoachConversationOptions,
): UseGlobalCoachConversationResult {
  const {
    conversationId,
    userScope = null,
    pageSize = DEFAULT_PAGE_SIZE,
    autoLoad = true,
    onUnauthenticated,
  } = options;

  const [turns, setTurns] = useState<GlobalCoachNormalizedTurn[]>([]);
  const [stateConversationId, setStateConversationId] = useState<string | null>(
    conversationId,
  );
  const [pendingTurn, setPendingTurn] = useState<PendingGlobalCoachTurn | null>(null);
  const [failedTurn, setFailedTurn] = useState<FailedGlobalCoachTurn | null>(null);
  const [draft, setDraftState] = useState(() =>
    conversationId ? readComposerDraft(conversationId, userScope) : "",
  );
  const [hasMore, setHasMore] = useState(false);
  const [nextBeforeSequence, setNextBeforeSequence] = useState<number | null>(null);
  const [isLoading, setIsLoading] = useState(false);
  const [isLoadingOlder, setIsLoadingOlder] = useState(false);
  const [isSending, setIsSending] = useState(false);
  const [isDeleting, setIsDeleting] = useState(false);
  const [isNotFound, setIsNotFound] = useState(false);
  const [error, setError] = useState<GlobalCoachConversationError | null>(null);

  // Reset conversation-scoped state immediately when conversationId changes
  // (React 19 recommended pattern: adjust state during render instead of setState in effect).
  if (stateConversationId !== conversationId) {
    setStateConversationId(conversationId);
    setTurns([]);
    setPendingTurn(null);
    setFailedTurn(null);
    setDraftState(
      conversationId ? readComposerDraft(conversationId, userScope) : "",
    );
    setHasMore(false);
    setNextBeforeSequence(null);
    setIsLoading(Boolean(conversationId && autoLoad));
    setIsLoadingOlder(false);
    setIsSending(false);
    setIsDeleting(false);
    setIsNotFound(false);
    setError(null);
  }

  // Guard refs: prevent stale responses from mutating a newer conversation/session
  // and prevent duplicate submissions. Note: discarding a stale client response does
  // NOT cancel an already-sent turn in the backend (idempotent via clientTurnId).
  const activeConversationIdRef = useRef<string | null>(conversationId);
  const draftRef = useRef(draft);
  const requestEpochRef = useRef(0);
  const sendingRef = useRef(false);
  const loadingOlderRef = useRef(false);
  const deletingRef = useRef(false);
  const dispatchedHandoffKeysRef = useRef<Set<string>>(new Set());
  const onUnauthenticatedRef = useRef(onUnauthenticated);

  useEffect(() => {
    draftRef.current = draft;
  }, [draft]);

  useEffect(() => {
    onUnauthenticatedRef.current = onUnauthenticated;
  }, [onUnauthenticated]);

  const isCurrentEpoch = useCallback(
    (epoch: number, targetConversationId: string | null) =>
      requestEpochRef.current === epoch &&
      activeConversationIdRef.current === targetConversationId,
    [],
  );

  const setDraft = useCallback(
    (value: string) => {
      draftRef.current = value;
      setDraftState(value);
      if (conversationId) {
        writeComposerDraft(conversationId, value, userScope);
      }
      setError(null);
    },
    [conversationId, userScope],
  );

  const clearError = useCallback(() => {
    setError(null);
  }, []);

  const dispatchTurn = useCallback(
    async (
      targetConversationId: string,
      message: string,
      clientTurnId: string,
      clearDraftOnSuccess: boolean,
    ): Promise<boolean> => {
      if (sendingRef.current) return false;

      const trimmed = message.trim();
      if (trimmed.length === 0 || trimmed.length > GLOBAL_COACH_MAX_MESSAGE_CHARS) {
        setError({
          kind: "validation",
          message:
            trimmed.length === 0
              ? "Escribí un mensaje para consultar con Coach."
              : `El mensaje no puede superar los ${GLOBAL_COACH_MAX_MESSAGE_CHARS} caracteres.`,
          retryable: false,
        });
        return false;
      }

      const epoch = requestEpochRef.current;
      sendingRef.current = true;
      setIsSending(true);
      setError(null);
      setFailedTurn(null);
      setPendingTurn({
        clientTurnId,
        userMessage: trimmed,
        createdAtUtc: new Date().toISOString(),
      });

      try {
        const result = await sendGlobalCoachTurnAction(targetConversationId, {
          clientTurnId,
          message: trimmed,
        });

        if (!isCurrentEpoch(epoch, targetConversationId)) {
          return false;
        }

        if (result.status === "ready") {
          clearInitialTurnHandoff(targetConversationId);
          setTurns((prev) => mergeGlobalCoachTurns(prev, [result.data]));
          setPendingTurn(null);
          if (clearDraftOnSuccess && draftRef.current === message) {
            draftRef.current = "";
            setDraftState("");
            clearComposerDraft(targetConversationId);
          }
          return true;
        }

        setPendingTurn(null);

        if (result.status === "unauthenticated") {
          clearAllInitialTurnHandoffs();
          clearAllComposerDrafts();
          onUnauthenticatedRef.current?.();
          return false;
        }

        if (result.status === "not-found") {
          clearInitialTurnHandoff(targetConversationId);
          clearComposerDraft(targetConversationId);
          setIsNotFound(true);
          setError({
            kind: "not_found",
            message: result.message,
            retryable: false,
          });
          return false;
        }

        if (!result.retryable) {
          clearInitialTurnHandoff(targetConversationId);
        }

        const errKind = result.status === "conflict" ? "conflict" : result.kind;
        const nextError: GlobalCoachConversationError = {
          kind: errKind,
          message: result.message,
          retryable: result.retryable,
        };
        setError(nextError);

        if (result.retryable) {
          setFailedTurn({
            clientTurnId,
            userMessage: trimmed,
            message: result.message,
            kind: errKind,
            retryable: true,
          });
        }
        return false;
      } finally {
        sendingRef.current = false;
        if (isCurrentEpoch(epoch, targetConversationId)) {
          setIsSending(false);
        }
      }
    },
    [isCurrentEpoch],
  );

  const loadLatestPage = useCallback(
    async (targetConversationId: string, consumeStagedHandoff: boolean): Promise<boolean> => {
      const epoch = requestEpochRef.current;
      setIsLoading(true);
      setError(null);
      setIsNotFound(false);

      try {
        const result = await getGlobalCoachTurnsAction(targetConversationId, {
          pageSize,
        });

        if (!isCurrentEpoch(epoch, targetConversationId)) {
          return false;
        }

        if (result.status === "ready") {
          setTurns((prev) =>
            consumeStagedHandoff
              ? result.data.turns
              : mergeGlobalCoachTurns(prev, result.data.turns),
          );
          setHasMore(result.data.hasMore);
          setNextBeforeSequence(result.data.nextBeforeSequence);

          if (consumeStagedHandoff) {
            const staged = peekInitialTurnHandoff(targetConversationId, userScope);
            if (staged && staged.message.trim().length > 0) {
              const alreadyPersisted = result.data.turns.some(
                (t) => t.clientTurnId === staged.clientTurnId,
              );
              if (alreadyPersisted) {
                clearInitialTurnHandoff(targetConversationId);
              } else {
                const dispatchKey = `${targetConversationId}:${staged.clientTurnId}`;
                if (!dispatchedHandoffKeysRef.current.has(dispatchKey)) {
                  dispatchedHandoffKeysRef.current.add(dispatchKey);
                  void dispatchTurn(
                    targetConversationId,
                    staged.message,
                    staged.clientTurnId,
                    false,
                  );
                }
              }
            }
          }
          return true;
        }

        if (result.status === "unauthenticated") {
          clearAllInitialTurnHandoffs();
          onUnauthenticatedRef.current?.();
          return false;
        }

        if (result.status === "not-found") {
          setIsNotFound(true);
          setError({
            kind: "not_found",
            message: result.message,
            retryable: false,
          });
          return false;
        }

        setError({
          kind: result.status === "conflict" ? "conflict" : result.kind,
          message: result.message,
          retryable: result.retryable,
        });
        return false;
      } finally {
        if (isCurrentEpoch(epoch, targetConversationId)) {
          setIsLoading(false);
        }
      }
    },
    [dispatchTurn, isCurrentEpoch, pageSize, userScope],
  );

  useEffect(() => {
    activeConversationIdRef.current = conversationId;
    requestEpochRef.current += 1;
    sendingRef.current = false;
    loadingOlderRef.current = false;
    deletingRef.current = false;

    if (conversationId && autoLoad) {
      const targetId = conversationId;
      void Promise.resolve().then(() => {
        if (activeConversationIdRef.current === targetId) {
          void loadLatestPage(targetId, true);
        }
      });
    }

    return () => {
      // Invalidate in-flight UI updates on conversation switch or unmount.
      requestEpochRef.current += 1;
    };
  }, [autoLoad, conversationId, loadLatestPage]);

  const sendMessage = useCallback(
    async (overrideMessage?: string, overrideClientTurnId?: string): Promise<boolean> => {
      if (!conversationId) return false;
      const text = overrideMessage !== undefined ? overrideMessage : draft;
      // If caller supplies an explicit stable clientTurnId (e.g. Global Voice), preserve it.
      // Otherwise reuse failedTurn.clientTurnId when retrying the exact same text.
      const reuseClientTurnId =
        overrideClientTurnId && overrideClientTurnId.trim().length > 0
          ? overrideClientTurnId
          : failedTurn && failedTurn.userMessage === text.trim()
            ? failedTurn.clientTurnId
            : createClientTurnId();

      return dispatchTurn(
        conversationId,
        text,
        reuseClientTurnId,
        overrideMessage === undefined,
      );
    },
    [conversationId, dispatchTurn, draft, failedTurn],
  );

  const retryLastFailedTurn = useCallback(async (): Promise<boolean> => {
    if (!conversationId || !failedTurn) return false;
    return dispatchTurn(
      conversationId,
      failedTurn.userMessage,
      failedTurn.clientTurnId,
      false,
    );
  }, [conversationId, dispatchTurn, failedTurn]);

  const loadOlderTurns = useCallback(async (): Promise<boolean> => {
    if (
      !conversationId ||
      !hasMore ||
      nextBeforeSequence === null ||
      loadingOlderRef.current
    ) {
      return false;
    }

    const epoch = requestEpochRef.current;
    loadingOlderRef.current = true;
    setIsLoadingOlder(true);
    setError(null);

    try {
      const result = await getGlobalCoachTurnsAction(conversationId, {
        pageSize,
        beforeSequence: nextBeforeSequence,
      });

      if (!isCurrentEpoch(epoch, conversationId)) {
        return false;
      }

      if (result.status === "ready") {
        setTurns((prev) => mergeGlobalCoachTurns(prev, result.data.turns));
        setHasMore(result.data.hasMore);
        setNextBeforeSequence(result.data.nextBeforeSequence);
        return true;
      }

      if (result.status === "unauthenticated") {
        onUnauthenticatedRef.current?.();
        return false;
      }

      setError({
        kind:
          result.status === "not-found"
            ? "not_found"
            : result.status === "conflict"
              ? "conflict"
              : result.kind,
        message: result.message,
        retryable: result.status === "not-found" ? false : result.retryable,
      });
      return false;
    } finally {
      loadingOlderRef.current = false;
      if (isCurrentEpoch(epoch, conversationId)) {
        setIsLoadingOlder(false);
      }
    }
  }, [conversationId, hasMore, isCurrentEpoch, nextBeforeSequence, pageSize]);

  const refresh = useCallback(async (): Promise<boolean> => {
    if (!conversationId) return false;
    return loadLatestPage(conversationId, false);
  }, [conversationId, loadLatestPage]);

  const deleteConversation = useCallback(async (): Promise<boolean> => {
    if (!conversationId || deletingRef.current) return false;

    const epoch = requestEpochRef.current;
    deletingRef.current = true;
    setIsDeleting(true);
    setError(null);

    try {
      const result: GlobalCoachActionResult<null> =
        await deleteGlobalCoachConversationAction(conversationId);

      if (!isCurrentEpoch(epoch, conversationId)) {
        return false;
      }

      if (result.status === "ready") {
        setTurns([]);
        setPendingTurn(null);
        setFailedTurn(null);
        setHasMore(false);
        setNextBeforeSequence(null);
        return true;
      }

      if (result.status === "unauthenticated") {
        onUnauthenticatedRef.current?.();
        return false;
      }

      setError({
        kind:
          result.status === "not-found"
            ? "not_found"
            : result.status === "conflict"
              ? "conflict"
              : result.kind,
        message: result.message,
        retryable: result.status === "not-found" ? false : result.retryable,
      });
      return false;
    } finally {
      deletingRef.current = false;
      if (isCurrentEpoch(epoch, conversationId)) {
        setIsDeleting(false);
      }
    }
  }, [conversationId, isCurrentEpoch]);

  return {
    conversationId,
    turns,
    pendingTurn,
    failedTurn,
    draft,
    setDraft,
    hasMore,
    isLoading,
    isLoadingOlder,
    isSending,
    isDeleting,
    isNotFound,
    error,
    sendMessage,
    retryLastFailedTurn,
    loadOlderTurns,
    refresh,
    deleteConversation,
    clearError,
  };
}

export type StartGlobalCoachConversationResult =
  | { status: "ready"; conversationId: string }
  | { status: "unauthenticated" }
  | { status: "error"; message: string; retryable: boolean };

/**
 * Reusable starter hook for Coach Home (03.C.2): creates a backend conversation,
 * stages the initial message + clientTurnId in transient single-consume storage
 * (never in URL params), and prevents duplicate conversation creation on double submit.
 */
export function useGlobalCoachStarter(options?: { userScope?: string | null }) {
  const userScope = options?.userScope ?? null;
  const [isStarting, setIsStarting] = useState(false);
  const [startError, setStartError] = useState<string | null>(null);
  const startingRef = useRef(false);

  const startWithMessage = useCallback(
    async (message: string): Promise<StartGlobalCoachConversationResult> => {
      if (startingRef.current) {
        return {
          status: "error",
          message: "Ya estamos iniciando tu conversación con Coach.",
          retryable: false,
        };
      }

      const trimmed = message.trim();
      if (trimmed.length === 0) {
        const msg = "Escribí un mensaje para consultar con Coach.";
        setStartError(msg);
        return { status: "error", message: msg, retryable: false };
      }

      if (trimmed.length > GLOBAL_COACH_MAX_MESSAGE_CHARS) {
        const msg = `El mensaje no puede superar los ${GLOBAL_COACH_MAX_MESSAGE_CHARS} caracteres.`;
        setStartError(msg);
        return { status: "error", message: msg, retryable: false };
      }

      startingRef.current = true;
      setIsStarting(true);
      setStartError(null);

      try {
        const created = await createGlobalCoachConversationAction();
        if (created.status === "ready") {
          const conversationId = created.data.conversationId;
          stageInitialTurnHandoff({
            conversationId,
            clientTurnId: createClientTurnId(),
            message: trimmed,
            userScope,
          });
          return { status: "ready", conversationId };
        }

        if (created.status === "unauthenticated") {
          clearAllInitialTurnHandoffs();
          return { status: "unauthenticated" };
        }

        const messageText = created.message;
        setStartError(messageText);
        return {
          status: "error",
          message: messageText,
          retryable: created.status === "not-found" ? false : created.retryable,
        };
      } finally {
        startingRef.current = false;
        setIsStarting(false);
      }
    },
    [userScope],
  );

  const clearStartError = useCallback(() => {
    setStartError(null);
  }, []);

  return {
    isStarting,
    startError,
    startWithMessage,
    clearStartError,
  };
}
