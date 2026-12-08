"use client";

import { useCallback, useEffect, useReducer, useRef } from "react";
import { env } from "@/lib/env";
import {
  useGlobalCoachConversation,
  useGlobalCoachStarter,
  type UseGlobalCoachConversationResult,
} from "../../hooks/use-global-coach-conversation";
import {
  GLOBAL_COACH_TURN_STATUS,
  type GlobalCoachNormalizedTurn,
} from "../../types/global-coach.types";
import { peekInitialTurnHandoff } from "../../utils/global-coach-handoff-draft";
import { createClientTurnId } from "../../utils/global-coach-validation";
import {
  synthesizeGlobalCoachSpeech,
  transcribeGlobalCoachAudio,
} from "../services/global-coach-voice.service";
import {
  GLOBAL_VOICE_MAX_CONVERSATION_MESSAGE_CHARS,
  type GlobalVoiceMachineContext,
  type GlobalVoiceTextOnlyReason,
} from "../types/global-coach-voice.types";
import { createClientVoiceError } from "../utils/global-coach-voice-errors";
import {
  createInitialVoiceMachineContext,
  globalVoiceReducer,
} from "../utils/global-coach-voice-state-machine";
import {
  useGlobalVoiceCapture,
  type CapturedAudioPayload,
} from "./use-global-voice-capture";
import { useGlobalVoicePlayback } from "./use-global-voice-playback";

export type UseGlobalCoachVoiceOptions = {
  conversationId: string | null;
  userScope?: string | null;
  /** Whether to automatically synthesize Coach replies in voice mode (default true). */
  autoSpeakResponses?: boolean;
  /** Invoked after deferred conversation creation resolves a real conversationId. */
  onConversationCreated?: (conversationId: string) => void;
  onUnauthenticated?: () => void;
  /** Test/environment override for env.globalCoachVoiceEnabled. */
  voiceEnabledOverride?: boolean;
};

export type UseGlobalCoachVoiceResult = {
  isVoiceEnabled: boolean;
  isBrowserSupported: boolean;
  machine: GlobalVoiceMachineContext;
  conversation: UseGlobalCoachConversationResult;
  captureElapsedMs: number;
  audioLevel: number;
  startRecording: () => Promise<void>;
  stopRecordingAndSend: () => void;
  stopRecordingForReview: () => void;
  cancelRecording: () => void;
  updateTranscriptDraft: (text: string) => void;
  submitReviewedTranscript: () => Promise<boolean>;
  discardTranscript: () => void;
  sendVoiceMessage: (text: string) => Promise<boolean>;
  retryPendingTurn: () => Promise<boolean>;
  interruptSpeech: () => void;
  replayResponseAudio: () => Promise<void>;
  clearError: () => void;
  cleanupAll: () => void;
};

function mapTtsErrorToTextOnlyReason(code: string): GlobalVoiceTextOnlyReason {
  switch (code) {
    case "SpeechTextTooLong":
      return "speech_text_too_long";
    case "TtsTimeout":
      return "tts_timeout";
    case "TtsAudioTooLarge":
      return "tts_audio_too_large";
    case "GlobalCoachVoiceDisabled":
      return "tts_disabled";
    case "EmptyCoachResponse":
      return "empty_response";
    default:
      return "tts_unavailable";
  }
}

export function useGlobalCoachVoice(
  options: UseGlobalCoachVoiceOptions,
): UseGlobalCoachVoiceResult {
  const {
    conversationId,
    userScope = null,
    autoSpeakResponses = true,
    onConversationCreated,
    onUnauthenticated,
    voiceEnabledOverride,
  } = options;

  const isVoiceEnabled =
    voiceEnabledOverride !== undefined ? voiceEnabledOverride : env.globalCoachVoiceEnabled;

  const [machine, dispatch] = useReducer(
    globalVoiceReducer,
    conversationId,
    createInitialVoiceMachineContext,
  );

  const conversation = useGlobalCoachConversation({
    conversationId,
    userScope,
    autoLoad: Boolean(conversationId),
    onUnauthenticated,
  });

  const starter = useGlobalCoachStarter({ userScope });

  const machineRef = useRef(machine);
  const activeConversationIdRef = useRef(conversationId);
  const userScopeRef = useRef(userScope);
  const sttAbortRef = useRef<AbortController | null>(null);
  const ttsAbortRef = useRef<AbortController | null>(null);
  const spokenTurnIdRef = useRef<string | null>(null);
  const onConversationCreatedRef = useRef(onConversationCreated);
  const onUnauthenticatedRef = useRef(onUnauthenticated);

  useEffect(() => {
    machineRef.current = machine;
  }, [machine]);

  useEffect(() => {
    onConversationCreatedRef.current = onConversationCreated;
    onUnauthenticatedRef.current = onUnauthenticated;
  }, [onConversationCreated, onUnauthenticated]);

  const abortInFlightVoiceRequests = useCallback(() => {
    if (sttAbortRef.current) {
      sttAbortRef.current.abort();
      sttAbortRef.current = null;
    }
    if (ttsAbortRef.current) {
      ttsAbortRef.current.abort();
      ttsAbortRef.current = null;
    }
  }, []);

  const playback = useGlobalVoicePlayback({
    onPlaybackStarted: () => {
      dispatch({
        type: "PLAYBACK_STARTED",
        epoch: machineRef.current.epoch,
        nowMs: performance.now(),
      });
    },
    onPlaybackEnded: () => {
      dispatch({
        type: "PLAYBACK_ENDED",
        epoch: machineRef.current.epoch,
      });
    },
    onPlaybackError: (error) => {
      dispatch({
        type: "PLAYBACK_FAILED",
        epoch: machineRef.current.epoch,
        error,
      });
    },
  });

  const requestTurnSpeech = useCallback(
    async (turn: GlobalCoachNormalizedTurn, expectedEpoch: number) => {
      if (!isVoiceEnabled || !autoSpeakResponses) return;
      if (turn.status !== GLOBAL_COACH_TURN_STATUS.Completado || !turn.answer?.trim()) {
        dispatch({
          type: "TTS_FALLBACK_TEXT_ONLY",
          epoch: expectedEpoch,
          reason: "empty_response",
        });
        return;
      }

      if (ttsAbortRef.current) {
        ttsAbortRef.current.abort();
      }
      const controller = new AbortController();
      ttsAbortRef.current = controller;

      dispatch({ type: "TTS_STARTED", epoch: expectedEpoch, nowMs: performance.now() });

      const result = await synthesizeGlobalCoachSpeech({
        conversationId: turn.conversationId,
        turnId: turn.turnId,
        signal: controller.signal,
      });

      if (ttsAbortRef.current === controller) {
        ttsAbortRef.current = null;
      }

      // Epoch & conversation fencing: discard late TTS if user interrupted, switched thread, or unmounted.
      if (
        machineRef.current.epoch !== expectedEpoch ||
        activeConversationIdRef.current !== turn.conversationId
      ) {
        return;
      }

      if (!result.ok) {
        if (result.error.code === "Unauthenticated") {
          onUnauthenticatedRef.current?.();
          return;
        }
        if (result.error.code === "Canceled") {
          return;
        }
        dispatch({
          type: "TTS_FALLBACK_TEXT_ONLY",
          epoch: expectedEpoch,
          reason: mapTtsErrorToTextOnlyReason(result.error.code),
        });
        return;
      }

      dispatch({ type: "TTS_READY", epoch: expectedEpoch, nowMs: performance.now() });

      const playOutcome = await playback.playBlob(result.audioBlob);
      if (machineRef.current.epoch !== expectedEpoch) return;

      if (playOutcome.status === "blocked") {
        dispatch({
          type: "PLAYBACK_BLOCKED",
          epoch: expectedEpoch,
          error: playOutcome.error,
        });
      }
    },
    [autoSpeakResponses, isVoiceEnabled, playback],
  );

  const sendValidatedTurn = useCallback(
    async (rawText: string, expectedEpoch: number): Promise<boolean> => {
      const trimmed = rawText.trim();
      if (trimmed.length === 0 || trimmed.length > GLOBAL_VOICE_MAX_CONVERSATION_MESSAGE_CHARS) {
        dispatch({
          type: "FAIL_RECOVERABLE",
          epoch: expectedEpoch,
          error: createClientVoiceError("UnknownError", "conversation"),
        });
        return false;
      }

      // Deferred conversation creation when conversationId === null:
      // never creates a thread before a validated user message exists.
      if (!activeConversationIdRef.current) {
        const clientTurnId = createClientTurnId();
        dispatch({
          type: "SEND_TURN_STARTED",
          epoch: expectedEpoch,
          conversationId: null,
          clientTurnId,
          message: trimmed,
          nowMs: performance.now(),
        });

        const started = await starter.startWithMessage(trimmed);
        if (machineRef.current.epoch !== expectedEpoch) return false;

        if (started.status === "unauthenticated") {
          onUnauthenticatedRef.current?.();
          return false;
        }

        if (started.status === "ready") {
          onConversationCreatedRef.current?.(started.conversationId);
          return true;
        }

        dispatch({
          type: "TURN_RECOVERING",
          epoch: expectedEpoch,
          error: {
            code: "NetworkError",
            stage: "conversation",
            message: started.message,
            retryable: started.retryable,
          },
        });
        return false;
      }

      const targetConvId = activeConversationIdRef.current;
      const clientTurnId =
        machineRef.current.activeClientTurnId &&
        machineRef.current.pendingMessage === trimmed
          ? machineRef.current.activeClientTurnId
          : createClientTurnId();

      dispatch({
        type: "SEND_TURN_STARTED",
        epoch: expectedEpoch,
        conversationId: targetConvId,
        clientTurnId,
        message: trimmed,
        nowMs: performance.now(),
      });

      const ok = await conversation.sendMessage(trimmed, clientTurnId);
      if (machineRef.current.epoch !== expectedEpoch) return false;

      if (!ok) {
        dispatch({
          type: "TURN_RECOVERING",
          epoch: expectedEpoch,
          error: conversation.error
            ? {
                code: "NetworkError",
                stage: "conversation",
                message: conversation.error.message,
                retryable: conversation.error.retryable,
              }
            : null,
        });
        return false;
      }

      return true;
    },
    [conversation, starter],
  );

  // Adopt staged deferred-creation handoff when mounting/navigating to /coach/c/[conversationId]/voice.
  // useGlobalCoachConversation owns the single POST /turns dispatch; here we attach our state machine
  // to the exact handoff clientTurnId so the first response is spoken once and recoverable on failure.
  useEffect(() => {
    if (!conversationId) return;
    if (machine.activeClientTurnId !== null || machine.state !== "idle") return;
    const staged = peekInitialTurnHandoff(conversationId, userScope);
    if (!staged) return;

    dispatch({
      type: "SEND_TURN_STARTED",
      epoch: machine.epoch,
      conversationId,
      clientTurnId: staged.clientTurnId,
      message: staged.message,
      nowMs: performance.now(),
    });
  }, [conversationId, machine.activeClientTurnId, machine.epoch, machine.state, userScope]);

  // Observe failed turn matching activeClientTurnId (including failed handoff dispatch) -> recovering_turn.
  useEffect(() => {
    const activeClientTurnId = machine.activeClientTurnId;
    if (!activeClientTurnId || machine.state !== "sending_turn") return;
    if (!conversation.failedTurn || conversation.failedTurn.clientTurnId !== activeClientTurnId) {
      return;
    }

    dispatch({
      type: "TURN_RECOVERING",
      epoch: machine.epoch,
      error: {
        code: "NetworkError",
        stage: "conversation",
        message: conversation.failedTurn.message,
        retryable: conversation.failedTurn.retryable,
      },
    });
  }, [conversation.failedTurn, machine.activeClientTurnId, machine.epoch, machine.state]);

  // Observe completed persisted turn matching activeClientTurnId (reusing 100% of useGlobalCoachConversation).
  useEffect(() => {
    const activeClientTurnId = machine.activeClientTurnId;
    if (
      !activeClientTurnId ||
      (machine.state !== "sending_turn" && machine.state !== "recovering_turn")
    ) {
      return;
    }

    const matchedTurn = conversation.turns.find(
      (t) => t.clientTurnId === activeClientTurnId && t.status === GLOBAL_COACH_TURN_STATUS.Completado,
    );
    if (!matchedTurn) return;

    const currentEpoch = machine.epoch;
    const willSynthesize =
      isVoiceEnabled &&
      autoSpeakResponses &&
      Boolean(matchedTurn.answer?.trim()) &&
      spokenTurnIdRef.current !== matchedTurn.turnId;

    dispatch({
      type: "TURN_COMPLETED",
      epoch: currentEpoch,
      turn: matchedTurn,
      willSynthesizeSpeech: willSynthesize,
      textOnlyReason: matchedTurn.answer?.trim() ? null : "empty_response",
      nowMs: performance.now(),
    });

    if (willSynthesize) {
      spokenTurnIdRef.current = matchedTurn.turnId;
      void requestTurnSpeech(matchedTurn, currentEpoch);
    }
  }, [
    autoSpeakResponses,
    conversation.turns,
    isVoiceEnabled,
    machine.activeClientTurnId,
    machine.epoch,
    machine.state,
    requestTurnSpeech,
  ]);

  const handleCapturedAudio = useCallback(
    async (payload: CapturedAudioPayload) => {
      const currentEpoch = machineRef.current.epoch;
      if (!isVoiceEnabled) {
        dispatch({
          type: "FAIL_RECOVERABLE",
          epoch: currentEpoch,
          error: createClientVoiceError("GlobalCoachVoiceDisabled", "feature"),
        });
        return;
      }

      dispatch({
        type: "STOP_RECORDING",
        epoch: currentEpoch,
        intent: payload.intent,
        nowMs: performance.now(),
      });

      if (sttAbortRef.current) {
        sttAbortRef.current.abort();
      }
      const controller = new AbortController();
      sttAbortRef.current = controller;

      const sttResult = await transcribeGlobalCoachAudio({
        audioBlob: payload.blob,
        clientDurationMs: payload.durationMs,
        signal: controller.signal,
      });

      if (sttAbortRef.current === controller) {
        sttAbortRef.current = null;
      }

      // Epoch fencing: discard stale transcription if canceled, unmounted, or conversation switched.
      if (machineRef.current.epoch !== currentEpoch) return;

      if (!sttResult.ok) {
        if (sttResult.error.code === "Unauthenticated") {
          onUnauthenticatedRef.current?.();
          return;
        }
        if (sttResult.error.code === "Canceled") return;

        dispatch({
          type: "FAIL_RECOVERABLE",
          epoch: currentEpoch,
          error: sttResult.error,
        });
        return;
      }

      const trimmed = sttResult.text.trim();
      const requiresReview =
        payload.intent === "review" ||
        payload.durationLimitReached ||
        trimmed.length > GLOBAL_VOICE_MAX_CONVERSATION_MESSAGE_CHARS;

      dispatch({
        type: "TRANSCRIPT_RECEIVED",
        epoch: currentEpoch,
        text: trimmed,
        intent: payload.intent,
        durationLimitReached: payload.durationLimitReached,
        nowMs: performance.now(),
      });

      if (!requiresReview) {
        await sendValidatedTurn(trimmed, currentEpoch);
      }
    },
    [isVoiceEnabled, sendValidatedTurn],
  );

  const capture = useGlobalVoiceCapture({
    onCaptured: (payload) => {
      void handleCapturedAudio(payload);
    },
    onError: (error) => {
      dispatch({
        type: "FAIL_RECOVERABLE",
        epoch: machineRef.current.epoch,
        error,
      });
    },
    onCanceled: () => {
      dispatch({ type: "CANCEL_CAPTURE" });
    },
  });

  // Sync conversationId / userScope changes: abort in-flight voice work and release cached audio.
  useEffect(() => {
    const convChanged = activeConversationIdRef.current !== conversationId;
    const userChanged = userScopeRef.current !== userScope;
    if (convChanged || userChanged) {
      activeConversationIdRef.current = conversationId;
      userScopeRef.current = userScope;
      abortInFlightVoiceRequests();
      capture.cleanup();
      playback.clearCachedAudio();
      spokenTurnIdRef.current = null;
      dispatch({ type: "SYNC_CONVERSATION", conversationId });
    }
  }, [abortInFlightVoiceRequests, capture, conversationId, playback, userScope]);

  const cleanupAll = useCallback(() => {
    abortInFlightVoiceRequests();
    capture.cleanup();
    playback.clearCachedAudio();
    dispatch({ type: "RESET" });
  }, [abortInFlightVoiceRequests, capture, playback]);

  useEffect(() => {
    return () => {
      abortInFlightVoiceRequests();
    };
  }, [abortInFlightVoiceRequests]);

  const startRecording = useCallback(async () => {
    if (!isVoiceEnabled) {
      dispatch({
        type: "MARK_UNSUPPORTED",
        error: createClientVoiceError("GlobalCoachVoiceDisabled", "feature"),
      });
      return;
    }

    if (!capture.isSupported) {
      dispatch({
        type: "MARK_UNSUPPORTED",
        error: createClientVoiceError("BrowserUnsupported", "capture"),
      });
      return;
    }

    // Explicit barge-in: never record while audio is playing or synthesizing.
    const wasInterrupting =
      machineRef.current.state === "speaking" || machineRef.current.state === "synthesizing";
    if (wasInterrupting) {
      abortInFlightVoiceRequests();
      playback.stopPlayback();
      dispatch({ type: "INTERRUPT" });
    }

    const nextEpoch = machineRef.current.epoch + (wasInterrupting ? 2 : 1);
    dispatch({ type: "REQUEST_PERMISSION" });

    const started = await capture.startCapture();
    if (machineRef.current.epoch !== nextEpoch) {
      capture.cleanup();
      return;
    }

    if (!started.ok) {
      if (started.error.code === "MicPermissionDenied") {
        dispatch({ type: "PERMISSION_DENIED", epoch: nextEpoch, error: started.error });
      } else if (started.error.code === "BrowserUnsupported") {
        dispatch({ type: "MARK_UNSUPPORTED", error: started.error });
      } else if (started.error.code !== "Canceled") {
        dispatch({ type: "FAIL_RECOVERABLE", epoch: nextEpoch, error: started.error });
      }
      return;
    }

    dispatch({ type: "RECORDING_STARTED", epoch: nextEpoch });
  }, [abortInFlightVoiceRequests, capture, isVoiceEnabled, playback]);

  const stopRecordingAndSend = useCallback(() => {
    capture.stopCapture("send");
  }, [capture]);

  const stopRecordingForReview = useCallback(() => {
    capture.stopCapture("review");
  }, [capture]);

  const cancelRecording = useCallback(() => {
    abortInFlightVoiceRequests();
    capture.cancelCapture();
    dispatch({ type: "CANCEL_CAPTURE" });
  }, [abortInFlightVoiceRequests, capture]);

  const updateTranscriptDraft = useCallback((text: string) => {
    dispatch({ type: "UPDATE_TRANSCRIPT_DRAFT", text });
  }, []);

  const submitReviewedTranscript = useCallback(async (): Promise<boolean> => {
    if (machineRef.current.state !== "transcript_review") return false;
    const trimmed = machineRef.current.transcriptText.trim();
    if (trimmed.length === 0 || trimmed.length > GLOBAL_VOICE_MAX_CONVERSATION_MESSAGE_CHARS) {
      return false;
    }
    return sendValidatedTurn(trimmed, machineRef.current.epoch);
  }, [sendValidatedTurn]);

  const discardTranscript = useCallback(() => {
    dispatch({ type: "DISCARD_TRANSCRIPT" });
  }, []);

  const sendVoiceMessage = useCallback(
    async (text: string): Promise<boolean> => {
      return sendValidatedTurn(text, machineRef.current.epoch);
    },
    [sendValidatedTurn],
  );

  const retryPendingTurn = useCallback(async (): Promise<boolean> => {
    if (!activeConversationIdRef.current) {
      const pending = machineRef.current.pendingMessage;
      if (!pending) return false;
      return sendValidatedTurn(pending, machineRef.current.epoch);
    }

    // First check backend persisted state via refresh; if still failed, retry same clientTurnId.
    if (conversation.failedTurn) {
      return conversation.retryLastFailedTurn();
    }
    return conversation.refresh();
  }, [conversation, sendValidatedTurn]);

  const interruptSpeech = useCallback(() => {
    if (ttsAbortRef.current) {
      ttsAbortRef.current.abort();
      ttsAbortRef.current = null;
    }
    playback.stopPlayback();
    dispatch({ type: "INTERRUPT" });
  }, [playback]);

  const replayResponseAudio = useCallback(async () => {
    if (!playback.hasCachedAudio) return;
    const outcome = await playback.replayCachedAudio();
    if (outcome.status === "blocked") {
      dispatch({
        type: "PLAYBACK_BLOCKED",
        epoch: machineRef.current.epoch,
        error: outcome.error,
      });
    }
  }, [playback]);

  const clearError = useCallback(() => {
    dispatch({ type: "CLEAR_ERROR" });
  }, []);

  return {
    isVoiceEnabled,
    isBrowserSupported: capture.isSupported,
    machine,
    conversation,
    captureElapsedMs: capture.elapsedMs,
    audioLevel: capture.audioLevel,
    startRecording,
    stopRecordingAndSend,
    stopRecordingForReview,
    cancelRecording,
    updateTranscriptDraft,
    submitReviewedTranscript,
    discardTranscript,
    sendVoiceMessage,
    retryPendingTurn,
    interruptSpeech,
    replayResponseAudio,
    clearError,
    cleanupAll,
  };
}
