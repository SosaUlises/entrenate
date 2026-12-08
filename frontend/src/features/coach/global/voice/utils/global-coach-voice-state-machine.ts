import type { GlobalCoachNormalizedTurn } from "../../types/global-coach.types";
import {
  GLOBAL_VOICE_MAX_CONVERSATION_MESSAGE_CHARS,
  type GlobalVoiceCaptureIntent,
  type GlobalVoiceError,
  type GlobalVoiceMachineContext,
  type GlobalVoiceTextOnlyReason,
  type GlobalVoiceTimingMetrics,
  type GlobalVoiceTranscriptReviewReason,
} from "../types/global-coach-voice.types";

export function createEmptyVoiceTimings(): GlobalVoiceTimingMetrics {
  return {
    recordingStoppedAtMs: null,
    sttCompletedAtMs: null,
    sttDurationMs: null,
    turnSentAtMs: null,
    turnCompletedAtMs: null,
    turnDurationMs: null,
    ttsRequestedAtMs: null,
    ttsReadyAtMs: null,
    ttsDurationMs: null,
    playbackStartedAtMs: null,
    totalStopToAudioMs: null,
  };
}

export function createInitialVoiceMachineContext(
  conversationId: string | null = null,
): GlobalVoiceMachineContext {
  return {
    state: "idle",
    epoch: 0,
    conversationId,
    captureIntent: "send",
    transcriptText: "",
    reviewReason: null,
    activeClientTurnId: null,
    pendingMessage: null,
    lastTurn: null,
    activeProposal: null,
    textOnlyReason: null,
    canReplayAudio: false,
    error: null,
    timings: createEmptyVoiceTimings(),
  };
}

export type GlobalVoiceEvent =
  | { type: "SYNC_CONVERSATION"; conversationId: string | null }
  | { type: "MARK_UNSUPPORTED"; error: GlobalVoiceError }
  | { type: "REQUEST_PERMISSION" }
  | { type: "PERMISSION_DENIED"; epoch: number; error: GlobalVoiceError }
  | { type: "RECORDING_STARTED"; epoch: number }
  | { type: "STOP_RECORDING"; epoch: number; intent: GlobalVoiceCaptureIntent; nowMs: number }
  | { type: "CANCEL_CAPTURE" }
  | {
      type: "TRANSCRIPT_RECEIVED";
      epoch: number;
      text: string;
      intent: GlobalVoiceCaptureIntent;
      durationLimitReached: boolean;
      nowMs: number;
    }
  | { type: "UPDATE_TRANSCRIPT_DRAFT"; text: string }
  | { type: "DISCARD_TRANSCRIPT" }
  | {
      type: "SEND_TURN_STARTED";
      epoch: number;
      conversationId: string | null;
      clientTurnId: string;
      message: string;
      nowMs: number;
    }
  | { type: "TURN_RECOVERING"; epoch: number; error?: GlobalVoiceError | null }
  | {
      type: "TURN_COMPLETED";
      epoch: number;
      turn: GlobalCoachNormalizedTurn;
      willSynthesizeSpeech: boolean;
      textOnlyReason?: GlobalVoiceTextOnlyReason | null;
      nowMs: number;
    }
  | { type: "TTS_STARTED"; epoch: number; nowMs: number }
  | { type: "TTS_READY"; epoch: number; nowMs: number }
  | { type: "TTS_FALLBACK_TEXT_ONLY"; epoch: number; reason: GlobalVoiceTextOnlyReason }
  | { type: "PLAYBACK_STARTED"; epoch: number; nowMs: number }
  | { type: "PLAYBACK_ENDED"; epoch: number }
  | { type: "PLAYBACK_BLOCKED"; epoch: number; error: GlobalVoiceError }
  | { type: "PLAYBACK_FAILED"; epoch: number; error: GlobalVoiceError }
  | { type: "INTERRUPT" }
  | { type: "FAIL_RECOVERABLE"; epoch: number; error: GlobalVoiceError }
  | { type: "CLEAR_ERROR" }
  | { type: "RESET" };

export function globalVoiceReducer(
  ctx: GlobalVoiceMachineContext,
  event: GlobalVoiceEvent,
): GlobalVoiceMachineContext {
  switch (event.type) {
    case "SYNC_CONVERSATION": {
      if (ctx.conversationId === event.conversationId) return ctx;
      return {
        ...createInitialVoiceMachineContext(event.conversationId),
        epoch: ctx.epoch + 1,
      };
    }

    case "RESET": {
      return {
        ...createInitialVoiceMachineContext(ctx.conversationId),
        epoch: ctx.epoch + 1,
      };
    }

    case "MARK_UNSUPPORTED": {
      return {
        ...ctx,
        state: "unsupported",
        epoch: ctx.epoch + 1,
        error: event.error,
      };
    }

    case "REQUEST_PERMISSION": {
      if (
        ctx.state === "requesting_permission" ||
        ctx.state === "recording" ||
        ctx.state === "transcribing" ||
        ctx.state === "sending_turn" ||
        ctx.state === "speaking" ||
        ctx.state === "synthesizing"
      ) {
        return ctx;
      }
      return {
        ...ctx,
        state: "requesting_permission",
        epoch: ctx.epoch + 1,
        captureIntent: "send",
        transcriptText: "",
        reviewReason: null,
        textOnlyReason: null,
        error: null,
        timings: createEmptyVoiceTimings(),
      };
    }

    case "PERMISSION_DENIED": {
      if (event.epoch !== ctx.epoch || ctx.state !== "requesting_permission") return ctx;
      return {
        ...ctx,
        state: "permission_denied",
        error: event.error,
      };
    }

    case "RECORDING_STARTED": {
      if (event.epoch !== ctx.epoch || ctx.state !== "requesting_permission") return ctx;
      return {
        ...ctx,
        state: "recording",
        error: null,
      };
    }

    case "STOP_RECORDING": {
      if (event.epoch !== ctx.epoch || ctx.state !== "recording") return ctx;
      return {
        ...ctx,
        state: "transcribing",
        captureIntent: event.intent,
        error: null,
        timings: {
          ...ctx.timings,
          recordingStoppedAtMs: event.nowMs,
        },
      };
    }

    case "CANCEL_CAPTURE": {
      if (
        ctx.state !== "requesting_permission" &&
        ctx.state !== "recording" &&
        ctx.state !== "transcribing"
      ) {
        return ctx;
      }
      return {
        ...ctx,
        state: ctx.lastTurn ? "response_ready" : "idle",
        epoch: ctx.epoch + 1,
        transcriptText: "",
        reviewReason: null,
        error: null,
      };
    }

    case "TRANSCRIPT_RECEIVED": {
      if (event.epoch !== ctx.epoch || ctx.state !== "transcribing") return ctx;
      const trimmed = event.text.trim();
      const exceedsLimit = trimmed.length > GLOBAL_VOICE_MAX_CONVERSATION_MESSAGE_CHARS;
      let reviewReason: GlobalVoiceTranscriptReviewReason | null = null;
      if (exceedsLimit) {
        reviewReason = "exceeds_message_limit";
      } else if (event.durationLimitReached) {
        reviewReason = "duration_limit_reached";
      } else if (event.intent === "review") {
        reviewReason = "user_requested";
      }

      const sttDurationMs =
        ctx.timings.recordingStoppedAtMs !== null
          ? Math.max(0, event.nowMs - ctx.timings.recordingStoppedAtMs)
          : null;

      return {
        ...ctx,
        state: reviewReason ? "transcript_review" : "transcribing",
        transcriptText: trimmed,
        reviewReason,
        error: null,
        timings: {
          ...ctx.timings,
          sttCompletedAtMs: event.nowMs,
          sttDurationMs,
        },
      };
    }

    case "UPDATE_TRANSCRIPT_DRAFT": {
      if (ctx.state !== "transcript_review") return ctx;
      return {
        ...ctx,
        transcriptText: event.text,
        reviewReason:
          event.text.trim().length > GLOBAL_VOICE_MAX_CONVERSATION_MESSAGE_CHARS
            ? "exceeds_message_limit"
            : ctx.reviewReason === "exceeds_message_limit"
              ? "user_requested"
              : ctx.reviewReason,
        error: null,
      };
    }

    case "DISCARD_TRANSCRIPT": {
      if (ctx.state !== "transcript_review") return ctx;
      return {
        ...ctx,
        state: ctx.lastTurn ? "response_ready" : "idle",
        epoch: ctx.epoch + 1,
        transcriptText: "",
        reviewReason: null,
        error: null,
      };
    }

    case "SEND_TURN_STARTED": {
      if (event.epoch !== ctx.epoch) return ctx;
      if (
        ctx.state !== "transcribing" &&
        ctx.state !== "transcript_review" &&
        ctx.state !== "recovering_turn" &&
        ctx.state !== "idle" &&
        ctx.state !== "response_ready" &&
        ctx.state !== "interrupted" &&
        ctx.state !== "paused_for_proposal" &&
        ctx.state !== "error_recoverable"
      ) {
        return ctx;
      }
      return {
        ...ctx,
        state: "sending_turn",
        conversationId: event.conversationId ?? ctx.conversationId,
        activeClientTurnId: event.clientTurnId,
        pendingMessage: event.message,
        transcriptText: event.message,
        reviewReason: null,
        textOnlyReason: null,
        canReplayAudio: false,
        error: null,
        timings: {
          ...ctx.timings,
          turnSentAtMs: event.nowMs,
        },
      };
    }

    case "TURN_RECOVERING": {
      if (event.epoch !== ctx.epoch) return ctx;
      if (ctx.state !== "sending_turn" && ctx.state !== "recovering_turn") return ctx;
      return {
        ...ctx,
        state: "recovering_turn",
        error: event.error ?? ctx.error,
      };
    }

    case "TURN_COMPLETED": {
      if (event.epoch !== ctx.epoch) return ctx;
      if (ctx.state !== "sending_turn" && ctx.state !== "recovering_turn") return ctx;

      const proposal = event.turn.proposal ?? null;
      const hasPendingProposal =
        proposal !== null && proposal.status === "PendienteConfirmacion";
      const turnDurationMs =
        ctx.timings.turnSentAtMs !== null
          ? Math.max(0, event.nowMs - ctx.timings.turnSentAtMs)
          : null;

      const nextState = event.willSynthesizeSpeech
        ? "synthesizing"
        : hasPendingProposal
          ? "paused_for_proposal"
          : "response_ready";

      return {
        ...ctx,
        state: nextState,
        conversationId: event.turn.conversationId,
        lastTurn: event.turn,
        activeProposal: proposal,
        pendingMessage: null,
        textOnlyReason: event.willSynthesizeSpeech ? null : (event.textOnlyReason ?? null),
        error: null,
        timings: {
          ...ctx.timings,
          turnCompletedAtMs: event.nowMs,
          turnDurationMs,
        },
      };
    }

    case "TTS_STARTED": {
      if (event.epoch !== ctx.epoch) return ctx;
      if (
        ctx.state !== "synthesizing" &&
        ctx.state !== "response_ready" &&
        ctx.state !== "paused_for_proposal" &&
        ctx.state !== "interrupted"
      ) {
        return ctx;
      }
      return {
        ...ctx,
        state: "synthesizing",
        textOnlyReason: null,
        error: null,
        timings: {
          ...ctx.timings,
          ttsRequestedAtMs: event.nowMs,
        },
      };
    }

    case "TTS_READY": {
      if (event.epoch !== ctx.epoch || ctx.state !== "synthesizing") return ctx;
      const ttsDurationMs =
        ctx.timings.ttsRequestedAtMs !== null
          ? Math.max(0, event.nowMs - ctx.timings.ttsRequestedAtMs)
          : null;
      return {
        ...ctx,
        canReplayAudio: true,
        timings: {
          ...ctx.timings,
          ttsReadyAtMs: event.nowMs,
          ttsDurationMs,
        },
      };
    }

    case "TTS_FALLBACK_TEXT_ONLY": {
      if (event.epoch !== ctx.epoch || ctx.state !== "synthesizing") return ctx;
      const hasPendingProposal =
        ctx.activeProposal !== null &&
        ctx.activeProposal.status === "PendienteConfirmacion";
      return {
        ...ctx,
        state: hasPendingProposal ? "paused_for_proposal" : "response_ready",
        textOnlyReason: event.reason,
        error: null,
      };
    }

    case "PLAYBACK_STARTED": {
      if (event.epoch !== ctx.epoch) return ctx;
      if (
        ctx.state !== "synthesizing" &&
        ctx.state !== "audio_blocked" &&
        ctx.state !== "response_ready" &&
        ctx.state !== "interrupted" &&
        ctx.state !== "paused_for_proposal"
      ) {
        return ctx;
      }
      const totalStopToAudioMs =
        ctx.timings.recordingStoppedAtMs !== null
          ? Math.max(0, event.nowMs - ctx.timings.recordingStoppedAtMs)
          : null;
      return {
        ...ctx,
        state: "speaking",
        canReplayAudio: true,
        error: null,
        timings: {
          ...ctx.timings,
          playbackStartedAtMs: event.nowMs,
          totalStopToAudioMs,
        },
      };
    }

    case "PLAYBACK_ENDED": {
      if (event.epoch !== ctx.epoch || ctx.state !== "speaking") return ctx;
      const hasPendingProposal =
        ctx.activeProposal !== null &&
        ctx.activeProposal.status === "PendienteConfirmacion";
      return {
        ...ctx,
        state: hasPendingProposal ? "paused_for_proposal" : "response_ready",
      };
    }

    case "PLAYBACK_BLOCKED": {
      if (event.epoch !== ctx.epoch) return ctx;
      if (ctx.state !== "synthesizing" && ctx.state !== "speaking" && ctx.state !== "audio_blocked") {
        return ctx;
      }
      return {
        ...ctx,
        state: "audio_blocked",
        canReplayAudio: true,
        error: event.error,
      };
    }

    case "PLAYBACK_FAILED": {
      if (event.epoch !== ctx.epoch) return ctx;
      const hasPendingProposal =
        ctx.activeProposal !== null &&
        ctx.activeProposal.status === "PendienteConfirmacion";
      return {
        ...ctx,
        state: hasPendingProposal ? "paused_for_proposal" : "response_ready",
        textOnlyReason: "playback_failed",
        error: event.error,
      };
    }

    case "INTERRUPT": {
      if (ctx.state !== "synthesizing" && ctx.state !== "speaking") return ctx;
      return {
        ...ctx,
        state: "interrupted",
        epoch: ctx.epoch + 1,
        error: null,
      };
    }

    case "FAIL_RECOVERABLE": {
      if (event.epoch !== ctx.epoch) return ctx;
      return {
        ...ctx,
        state: "error_recoverable",
        error: event.error,
      };
    }

    case "CLEAR_ERROR": {
      if (!ctx.error) return ctx;
      return {
        ...ctx,
        state:
          ctx.state === "error_recoverable" || ctx.state === "permission_denied"
            ? ctx.lastTurn
              ? "response_ready"
              : "idle"
            : ctx.state,
        error: null,
      };
    }

    default:
      return ctx;
  }
}
