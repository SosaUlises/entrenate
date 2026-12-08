import type {
  GlobalCoachNormalizedTurn,
  GlobalCoachProposalSummary,
} from "../../types/global-coach.types";

/**
 * Effective Global Voice limits aligned with 03.D.1 backend GlobalCoachVoiceOptions.
 * Frontend limits are preventive; backend remains authoritative.
 */
export const GLOBAL_VOICE_MIN_AUDIO_BYTES = 1024;
export const GLOBAL_VOICE_MAX_AUDIO_BYTES = 3 * 1024 * 1024; // 3,145,728 bytes
export const GLOBAL_VOICE_ABSOLUTE_MAX_HTTP_BYTES = 3 * 1024 * 1024 + 64 * 1024; // 3,211,264 bytes
export const GLOBAL_VOICE_CLIENT_MAX_DURATION_MS = 30_000;
export const GLOBAL_VOICE_SERVER_MAX_DURATION_MS = 35_000;
export const GLOBAL_VOICE_MAX_TTS_AUDIO_BYTES = 2 * 1024 * 1024; // 2,097,152 bytes
export const GLOBAL_VOICE_MAX_SPOKEN_CHARS = 600;
export const GLOBAL_VOICE_MAX_CONVERSATION_MESSAGE_CHARS = 500;

export type GlobalVoiceCaptureIntent = "send" | "review";

export type GlobalVoiceState =
  | "idle"
  | "requesting_permission"
  | "recording"
  | "transcribing"
  | "transcript_review"
  | "sending_turn"
  | "recovering_turn"
  | "synthesizing"
  | "speaking"
  | "response_ready"
  | "interrupted"
  | "paused_for_proposal"
  | "permission_denied"
  | "unsupported"
  | "audio_blocked"
  | "error_recoverable";

export type GlobalVoiceErrorStage =
  | "feature"
  | "permission"
  | "capture"
  | "transcription"
  | "conversation"
  | "synthesis"
  | "playback";

export type GlobalVoiceErrorCode =
  // Backend 03.D.1 exact codes
  | "GlobalCoachVoiceDisabled"
  | "Unauthenticated"
  | "EmptyAudio"
  | "AudioPayloadTooLarge"
  | "UnsupportedAudio"
  | "AudioDurationExceeded"
  | "EmptyTranscript"
  | "SttTimeout"
  | "SttProviderUnavailable"
  | "Canceled"
  | "CoachRateLimited"
  | "TurnNotFound"
  | "TurnNotSpeakable"
  | "EmptyCoachResponse"
  | "SpeechTextTooLong"
  | "TtsAudioTooLarge"
  | "TtsTimeout"
  | "TtsProviderUnavailable"
  // Client / device codes
  | "MicUnavailable"
  | "MicPermissionDenied"
  | "BrowserUnsupported"
  | "CaptureFailed"
  | "PlaybackFailed"
  | "PlaybackBlocked"
  | "NetworkError"
  | "UnknownError";

export type GlobalVoiceError = {
  code: GlobalVoiceErrorCode;
  stage: GlobalVoiceErrorStage;
  message: string;
  retryable: boolean;
  httpStatus?: number;
  retryAfterSeconds?: number;
};

export type GlobalVoiceTranscriptReviewReason =
  | "user_requested"
  | "duration_limit_reached"
  | "exceeds_message_limit";

export type GlobalVoiceTimingMetrics = {
  recordingStoppedAtMs: number | null;
  sttCompletedAtMs: number | null;
  sttDurationMs: number | null;
  turnSentAtMs: number | null;
  turnCompletedAtMs: number | null;
  turnDurationMs: number | null;
  ttsRequestedAtMs: number | null;
  ttsReadyAtMs: number | null;
  ttsDurationMs: number | null;
  playbackStartedAtMs: number | null;
  totalStopToAudioMs: number | null;
};

export type GlobalVoiceTextOnlyReason =
  | "speech_text_too_long"
  | "tts_unavailable"
  | "tts_timeout"
  | "tts_audio_too_large"
  | "tts_disabled"
  | "empty_response"
  | "playback_failed";

export type GlobalVoiceMachineContext = {
  state: GlobalVoiceState;
  epoch: number;
  conversationId: string | null;
  captureIntent: GlobalVoiceCaptureIntent;
  transcriptText: string;
  reviewReason: GlobalVoiceTranscriptReviewReason | null;
  activeClientTurnId: string | null;
  pendingMessage: string | null;
  lastTurn: GlobalCoachNormalizedTurn | null;
  activeProposal: GlobalCoachProposalSummary | null;
  textOnlyReason: GlobalVoiceTextOnlyReason | null;
  canReplayAudio: boolean;
  error: GlobalVoiceError | null;
  timings: GlobalVoiceTimingMetrics;
};
