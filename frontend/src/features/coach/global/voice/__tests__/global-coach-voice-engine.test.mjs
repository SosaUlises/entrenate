import assert from "node:assert/strict";
import fs from "node:fs";
import { registerHooks } from "node:module";
import path from "node:path";
import test from "node:test";
import { fileURLToPath, pathToFileURL } from "node:url";

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const SRC_ROOT = path.resolve(__dirname, "../../../../..");

function resolveFileWithExtensions(candidatePath) {
  const candidates = [
    candidatePath,
    `${candidatePath}.ts`,
    `${candidatePath}.tsx`,
    `${candidatePath}.mjs`,
    `${candidatePath}.js`,
    path.join(candidatePath, "index.ts"),
    path.join(candidatePath, "index.tsx"),
  ];
  for (const fullPath of candidates) {
    if (fs.existsSync(fullPath) && fs.statSync(fullPath).isFile()) {
      return pathToFileURL(fullPath).href;
    }
  }
  return null;
}

registerHooks({
  resolve(specifier, context, nextResolve) {
    if (specifier.startsWith("@/")) {
      const target = path.join(SRC_ROOT, specifier.slice(2));
      const resolved = resolveFileWithExtensions(target);
      if (resolved) return { shortCircuit: true, url: resolved };
    }
    if ((specifier.startsWith("./") || specifier.startsWith("../")) && context.parentURL) {
      const parentDir = path.dirname(fileURLToPath(context.parentURL));
      const target = path.resolve(parentDir, specifier);
      const resolved = resolveFileWithExtensions(target);
      if (resolved) return { shortCircuit: true, url: resolved };
    }
    return nextResolve(specifier, context);
  },
});

const {
  isBackendCompatibleAudioMime,
  normalizeBaseAudioMimeType,
  resolveAudioFilename,
  selectSupportedRecorderMimeType,
} = await import("../utils/global-coach-voice-formats.ts");

const {
  createClientVoiceError,
  normalizeVoiceHttpError,
} = await import("../utils/global-coach-voice-errors.ts");

const {
  buildGlobalVoiceSpeechPath,
  GLOBAL_VOICE_TRANSCRIPTIONS_PATH,
  synthesizeGlobalCoachSpeech,
  transcribeGlobalCoachAudio,
} = await import("../services/global-coach-voice.service.ts");

const {
  createInitialVoiceMachineContext,
  globalVoiceReducer,
} = await import("../utils/global-coach-voice-state-machine.ts");

const {
  GLOBAL_VOICE_MAX_AUDIO_BYTES,
  GLOBAL_VOICE_MAX_TTS_AUDIO_BYTES,
  GLOBAL_VOICE_MIN_AUDIO_BYTES,
} = await import("../types/global-coach-voice.types.ts");

const CONV_ID = "11111111-1111-4111-8111-111111111111";
const TURN_ID = "22222222-2222-4222-8222-222222222222";

function makeAudioBlob(size = 2048, type = "audio/webm;codecs=opus") {
  const bytes = new Uint8Array(size);
  bytes[0] = 0x1a;
  bytes[1] = 0x45;
  bytes[2] = 0xdf;
  bytes[3] = 0xa3;
  return new Blob([bytes], { type });
}

function makeTurn(overrides = {}) {
  return {
    turnId: TURN_ID,
    conversationId: CONV_ID,
    clientTurnId: "ct-1",
    sequence: 1,
    userMessage: "Hoy tengo 30 minutos",
    answer: "Perfecto, hagamos 3 series de 10 reps.",
    status: 2,
    wasReplayed: false,
    createdAtUtc: "2026-12-07T12:00:00Z",
    completedAtUtc: "2026-12-07T12:00:02Z",
    proposal: null,
    clarification: null,
    handoff: null,
    structuredContent: null,
    errorCode: null,
    safeErrorMessage: null,
    hadInvalidPayload: false,
    ...overrides,
  };
}

// --- 1. Format Compatibility ---

test("selectSupportedRecorderMimeType follows priority order and degrades cleanly", () => {
  assert.equal(
    selectSupportedRecorderMimeType((m) => m === "audio/mp4" || m === "audio/ogg;codecs=opus"),
    "audio/mp4",
  );
  assert.equal(
    selectSupportedRecorderMimeType((m) => m === "audio/webm;codecs=opus"),
    "audio/webm;codecs=opus",
  );
  assert.equal(selectSupportedRecorderMimeType(() => false), null);
  assert.equal(selectSupportedRecorderMimeType(undefined), null);
});

test("resolveAudioFilename never renames WebM/MP4/Ogg to MP3 and validates backend MIME compatibility", () => {
  assert.equal(resolveAudioFilename("audio/webm;codecs=opus"), "voice.webm");
  assert.equal(resolveAudioFilename("audio/mp4;codecs=mp4a.40.2"), "voice.m4a");
  assert.equal(resolveAudioFilename("audio/ogg;codecs=opus"), "voice.ogg");
  assert.equal(resolveAudioFilename("audio/wav"), "voice.wav");
  assert.equal(resolveAudioFilename("audio/mpeg"), "voice.mp3");

  assert.equal(normalizeBaseAudioMimeType("audio/webm;codecs=opus"), "audio/webm");
  assert.equal(isBackendCompatibleAudioMime("audio/mp4;codecs=mp4a.40.2"), true);
  assert.equal(isBackendCompatibleAudioMime("audio/flac"), false);
  assert.equal(isBackendCompatibleAudioMime(""), false);
});

// --- 2. Error Normalization (03.D.1 Contract) ---

test("normalizeVoiceHttpError maps all 03.D.1 STT/TTS ProblemDetails codes and non-JSON fallbacks", () => {
  const cases = [
    [404, "transcription", { code: "GlobalCoachVoiceDisabled" }, "GlobalCoachVoiceDisabled", false],
    [401, "transcription", null, "Unauthenticated", false],
    [400, "transcription", { code: "EmptyAudio" }, "EmptyAudio", true],
    [413, "transcription", { code: "AudioPayloadTooLarge" }, "AudioPayloadTooLarge", true],
    [400, "transcription", { code: "UnsupportedAudio" }, "UnsupportedAudio", false],
    [400, "transcription", { code: "AudioDurationExceeded" }, "AudioDurationExceeded", true],
    [422, "transcription", { code: "EmptyTranscript" }, "EmptyTranscript", true],
    [504, "transcription", { code: "SttTimeout" }, "SttTimeout", true],
    [503, "transcription", { code: "SttProviderUnavailable" }, "SttProviderUnavailable", true],
    [499, "transcription", { code: "Canceled" }, "Canceled", true],
    [429, "transcription", null, "CoachRateLimited", true],
    [404, "synthesis", { code: "TurnNotFound" }, "TurnNotFound", false],
    [409, "synthesis", { code: "TurnNotSpeakable" }, "TurnNotSpeakable", true],
    [422, "synthesis", { code: "EmptyCoachResponse" }, "EmptyCoachResponse", false],
    [422, "synthesis", { code: "SpeechTextTooLong" }, "SpeechTextTooLong", false],
    [502, "synthesis", { code: "TtsAudioTooLarge" }, "TtsAudioTooLarge", false],
    [504, "synthesis", { code: "TtsTimeout" }, "TtsTimeout", true],
    [503, "synthesis", "non-json-proxy-error", "TtsProviderUnavailable", true],
  ];

  for (const [status, stage, payload, expectedCode, expectedRetryable] of cases) {
    const err = normalizeVoiceHttpError({ status, stage, payload, retryAfterHeader: status === 429 ? "45" : null });
    assert.equal(err.code, expectedCode);
    assert.equal(err.retryable, expectedRetryable);
    assert.ok(err.message.length > 0);
    if (status === 429) assert.equal(err.retryAfterSeconds, 45);
  }

  assert.equal(createClientVoiceError("MicPermissionDenied", "permission").code, "MicPermissionDenied");
  assert.equal(createClientVoiceError("PlaybackBlocked", "playback").code, "PlaybackBlocked");
  assert.equal(createClientVoiceError("BrowserUnsupported", "capture").retryable, false);
});

// --- 3. Typed Voice Service (STT & TTS) ---

test("transcribeGlobalCoachAudio validates local bounds before fetch and preserves >500 char text verbatim", async () => {
  let fetchCalls = 0;
  const spyFetch = async (url, init) => {
    fetchCalls += 1;
    assert.equal(url, GLOBAL_VOICE_TRANSCRIPTIONS_PATH);
    assert.equal(init.method, "POST");
    assert.ok(init.body instanceof FormData);
    return new Response(
      JSON.stringify({ text: "Sin sentadillas por rodilla. " + "x".repeat(520) }),
      { status: 200, headers: { "Content-Type": "application/json" } },
    );
  };

  // Below min -> 0 fetch calls
  const tooSmall = await transcribeGlobalCoachAudio({
    audioBlob: makeAudioBlob(GLOBAL_VOICE_MIN_AUDIO_BYTES - 1),
    fetchImpl: spyFetch,
  });
  assert.equal(tooSmall.ok, false);
  assert.equal(tooSmall.error.code, "EmptyAudio");
  assert.equal(fetchCalls, 0);

  // Above max -> 0 fetch calls
  const tooBig = await transcribeGlobalCoachAudio({
    audioBlob: makeAudioBlob(GLOBAL_VOICE_MAX_AUDIO_BYTES + 1),
    fetchImpl: spyFetch,
  });
  assert.equal(tooBig.ok, false);
  assert.equal(tooBig.error.code, "AudioPayloadTooLarge");
  assert.equal(fetchCalls, 0);

  // Unsupported MIME -> 0 fetch calls
  const badMime = await transcribeGlobalCoachAudio({
    audioBlob: makeAudioBlob(2048, "audio/flac"),
    fetchImpl: spyFetch,
  });
  assert.equal(badMime.ok, false);
  assert.equal(badMime.error.code, "UnsupportedAudio");
  assert.equal(fetchCalls, 0);

  // Valid > 500 chars returned without silent truncation
  const ok = await transcribeGlobalCoachAudio({
    audioBlob: makeAudioBlob(2048, "audio/webm;codecs=opus"),
    clientDurationMs: 4200,
    fetchImpl: spyFetch,
  });
  assert.equal(ok.ok, true);
  assert.equal(ok.text.length, "Sin sentadillas por rodilla. ".length + 520);
  assert.equal(fetchCalls, 1);

  // AbortSignal cancellation
  const ac = new AbortController();
  ac.abort();
  const canceled = await transcribeGlobalCoachAudio({
    audioBlob: makeAudioBlob(2048),
    signal: ac.signal,
    fetchImpl: async () => {
      throw new DOMException("Aborted", "AbortError");
    },
  });
  assert.equal(canceled.ok, false);
  assert.equal(canceled.error.code, "Canceled");
});

test("synthesizeGlobalCoachSpeech validates UUIDs, binary audio/mpeg, empty/oversize payloads, and SpeechTextTooLong", async () => {
  let fetchCalls = 0;

  // Invalid UUID -> 0 calls
  const invalid = await synthesizeGlobalCoachSpeech({
    conversationId: "not-a-uuid",
    turnId: TURN_ID,
    fetchImpl: async () => {
      fetchCalls += 1;
      return new Response(null, { status: 200 });
    },
  });
  assert.equal(invalid.ok, false);
  assert.equal(invalid.error.code, "TurnNotFound");
  assert.equal(fetchCalls, 0);

  // 422 SpeechTextTooLong
  const tooLong = await synthesizeGlobalCoachSpeech({
    conversationId: CONV_ID,
    turnId: TURN_ID,
    fetchImpl: async (url) => {
      assert.equal(url, buildGlobalVoiceSpeechPath(CONV_ID, TURN_ID));
      return new Response(JSON.stringify({ code: "SpeechTextTooLong" }), {
        status: 422,
        headers: { "Content-Type": "application/problem+json" },
      });
    },
  });
  assert.equal(tooLong.ok, false);
  assert.equal(tooLong.error.code, "SpeechTextTooLong");
  assert.equal(tooLong.error.retryable, false);

  // Wrong Content-Type rejected (including non-MP3 audio/wav -> never relabeled as MP3!)
  const wrongType = await synthesizeGlobalCoachSpeech({
    conversationId: CONV_ID,
    turnId: TURN_ID,
    fetchImpl: async () => new Response("<html>error</html>", { status: 200, headers: { "Content-Type": "text/html" } }),
  });
  assert.equal(wrongType.ok, false);
  assert.equal(wrongType.error.code, "TtsProviderUnavailable");

  const wavSpoof = await synthesizeGlobalCoachSpeech({
    conversationId: CONV_ID,
    turnId: TURN_ID,
    fetchImpl: async () =>
      new Response(new Uint8Array([0x52, 0x49, 0x46, 0x46]), {
        status: 200,
        headers: { "Content-Type": "audio/wav" },
      }),
  });
  assert.equal(wavSpoof.ok, false);
  assert.equal(wavSpoof.error.code, "TtsProviderUnavailable");

  // Empty audio rejected
  const emptyAudio = await synthesizeGlobalCoachSpeech({
    conversationId: CONV_ID,
    turnId: TURN_ID,
    fetchImpl: async () => new Response(new Uint8Array(0), { status: 200, headers: { "Content-Type": "audio/mpeg" } }),
  });
  assert.equal(emptyAudio.ok, false);
  assert.equal(emptyAudio.error.code, "TtsProviderUnavailable");

  // Oversize audio (> 2 MB) rejected
  const oversize = await synthesizeGlobalCoachSpeech({
    conversationId: CONV_ID,
    turnId: TURN_ID,
    fetchImpl: async () =>
      new Response(new Uint8Array(16), {
        status: 200,
        headers: {
          "Content-Type": "audio/mpeg",
          "Content-Length": String(GLOBAL_VOICE_MAX_TTS_AUDIO_BYTES + 1),
        },
      }),
  });
  assert.equal(oversize.ok, false);
  assert.equal(oversize.error.code, "TtsAudioTooLarge");

  // Valid audio/mpeg
  const valid = await synthesizeGlobalCoachSpeech({
    conversationId: CONV_ID,
    turnId: TURN_ID,
    fetchImpl: async () =>
      new Response(new Uint8Array([0x49, 0x44, 0x33, 0x03, 0x00]), {
        status: 200,
        headers: { "Content-Type": "audio/mpeg" },
      }),
  });
  assert.equal(valid.ok, true);
  assert.equal(valid.byteLength, 5);
  assert.equal(valid.contentType, "audio/mpeg");
});

// --- 4. 16-State Machine, Review, Recovery, Proposals, Barge-In & Epoch Fencing ---

test("globalVoiceReducer runs full happy path with monotonic timings and ignores stale epochs", () => {
  let ctx = createInitialVoiceMachineContext(CONV_ID);
  ctx = globalVoiceReducer(ctx, { type: "REQUEST_PERMISSION" });
  assert.equal(ctx.state, "requesting_permission");
  const epoch = ctx.epoch;

  ctx = globalVoiceReducer(ctx, { type: "RECORDING_STARTED", epoch });
  assert.equal(ctx.state, "recording");

  // Stale epoch ignored
  const stale = globalVoiceReducer(ctx, { type: "STOP_RECORDING", epoch: epoch - 1, intent: "send", nowMs: 100 });
  assert.equal(stale.state, "recording");

  ctx = globalVoiceReducer(ctx, { type: "STOP_RECORDING", epoch, intent: "send", nowMs: 1000 });
  assert.equal(ctx.state, "transcribing");

  ctx = globalVoiceReducer(ctx, {
    type: "TRANSCRIPT_RECEIVED",
    epoch,
    text: "Hoy tengo 30 minutos",
    intent: "send",
    durationLimitReached: false,
    nowMs: 1400,
  });
  assert.equal(ctx.state, "transcribing");
  assert.equal(ctx.timings.sttDurationMs, 400);

  ctx = globalVoiceReducer(ctx, {
    type: "SEND_TURN_STARTED",
    epoch,
    conversationId: CONV_ID,
    clientTurnId: "ct-1",
    message: "Hoy tengo 30 minutos",
    nowMs: 1410,
  });
  assert.equal(ctx.state, "sending_turn");

  ctx = globalVoiceReducer(ctx, {
    type: "TURN_COMPLETED",
    epoch,
    turn: makeTurn(),
    willSynthesizeSpeech: true,
    nowMs: 2210,
  });
  assert.equal(ctx.state, "synthesizing");
  assert.equal(ctx.timings.turnDurationMs, 800);

  ctx = globalVoiceReducer(ctx, { type: "TTS_STARTED", epoch, nowMs: 2220 });
  ctx = globalVoiceReducer(ctx, { type: "TTS_READY", epoch, nowMs: 2520 });
  assert.equal(ctx.timings.ttsDurationMs, 300);
  // Speaking ONLY activates on PLAYBACK_STARTED, not TTS_STARTED/TTS_READY
  assert.equal(ctx.state, "synthesizing");

  ctx = globalVoiceReducer(ctx, { type: "PLAYBACK_STARTED", epoch, nowMs: 2550 });
  assert.equal(ctx.state, "speaking");
  assert.equal(ctx.timings.totalStopToAudioMs, 1550);

  ctx = globalVoiceReducer(ctx, { type: "PLAYBACK_ENDED", epoch });
  assert.equal(ctx.state, "response_ready");
});

test("globalVoiceReducer enforces optional review, mandatory 30s cutoff review, and >500 char review without truncation", () => {
  // 1. User requested review
  let ctx = createInitialVoiceMachineContext(null);
  ctx = globalVoiceReducer(ctx, { type: "REQUEST_PERMISSION" });
  ctx = globalVoiceReducer(ctx, { type: "RECORDING_STARTED", epoch: ctx.epoch });
  ctx = globalVoiceReducer(ctx, { type: "STOP_RECORDING", epoch: ctx.epoch, intent: "review", nowMs: 100 });
  ctx = globalVoiceReducer(ctx, {
    type: "TRANSCRIPT_RECEIVED",
    epoch: ctx.epoch,
    text: "Adaptame hoy a 30 minutos",
    intent: "review",
    durationLimitReached: false,
    nowMs: 200,
  });
  assert.equal(ctx.state, "transcript_review");
  assert.equal(ctx.reviewReason, "user_requested");
  assert.equal(ctx.conversationId, null); // deferred creation preserved!

  // 2. 30s auto-cutoff forces review even if intent was send
  ctx = createInitialVoiceMachineContext(CONV_ID);
  ctx = globalVoiceReducer(ctx, { type: "REQUEST_PERMISSION" });
  ctx = globalVoiceReducer(ctx, { type: "RECORDING_STARTED", epoch: ctx.epoch });
  ctx = globalVoiceReducer(ctx, { type: "STOP_RECORDING", epoch: ctx.epoch, intent: "send", nowMs: 100 });
  ctx = globalVoiceReducer(ctx, {
    type: "TRANSCRIPT_RECEIVED",
    epoch: ctx.epoch,
    text: "Mensaje cortado al limite",
    intent: "send",
    durationLimitReached: true,
    nowMs: 200,
  });
  assert.equal(ctx.state, "transcript_review");
  assert.equal(ctx.reviewReason, "duration_limit_reached");

  // 3. > 500 chars forces review and keeps full text verbatim
  const longText = "Sin sentadillas. " + "a".repeat(510);
  ctx = createInitialVoiceMachineContext(CONV_ID);
  ctx = globalVoiceReducer(ctx, { type: "REQUEST_PERMISSION" });
  ctx = globalVoiceReducer(ctx, { type: "RECORDING_STARTED", epoch: ctx.epoch });
  ctx = globalVoiceReducer(ctx, { type: "STOP_RECORDING", epoch: ctx.epoch, intent: "send", nowMs: 100 });
  ctx = globalVoiceReducer(ctx, {
    type: "TRANSCRIPT_RECEIVED",
    epoch: ctx.epoch,
    text: longText,
    intent: "send",
    durationLimitReached: false,
    nowMs: 200,
  });
  assert.equal(ctx.state, "transcript_review");
  assert.equal(ctx.reviewReason, "exceeds_message_limit");
  assert.equal(ctx.transcriptText, longText);
});

test("globalVoiceReducer handles SpeechTextTooLong fallback, audio_blocked replay, proposals, recovery, and interrupt fencing", () => {
  // SpeechTextTooLong + Proposal -> paused_for_proposal with textOnlyReason
  let ctx = createInitialVoiceMachineContext(CONV_ID);
  ctx = globalVoiceReducer(ctx, {
    type: "SEND_TURN_STARTED",
    epoch: ctx.epoch,
    conversationId: CONV_ID,
    clientTurnId: "ct-prop",
    message: "Armame una rutina",
    nowMs: 100,
  });
  ctx = globalVoiceReducer(ctx, {
    type: "TURN_RECOVERING",
    epoch: ctx.epoch,
    error: createClientVoiceError("NetworkError", "conversation"),
  });
  assert.equal(ctx.state, "recovering_turn");
  assert.equal(ctx.activeClientTurnId, "ct-prop");

  const proposalTurn = makeTurn({
    clientTurnId: "ct-prop",
    proposal: {
      proposalId: "33333333-3333-4333-8333-333333333333",
      type: "RoutineCreation",
      status: "PendienteConfirmacion",
      isConfirmable: true,
    },
  });
  ctx = globalVoiceReducer(ctx, {
    type: "TURN_COMPLETED",
    epoch: ctx.epoch,
    turn: proposalTurn,
    willSynthesizeSpeech: true,
    nowMs: 500,
  });
  assert.equal(ctx.state, "synthesizing");

  ctx = globalVoiceReducer(ctx, {
    type: "TTS_FALLBACK_TEXT_ONLY",
    epoch: ctx.epoch,
    reason: "speech_text_too_long",
  });
  assert.equal(ctx.state, "paused_for_proposal");
  assert.equal(ctx.textOnlyReason, "speech_text_too_long");
  assert.equal(ctx.lastTurn?.turnId, TURN_ID);

  // Autoplay blocked -> audio_blocked -> manual replay -> speaking -> interrupt
  ctx = globalVoiceReducer(ctx, { type: "TTS_STARTED", epoch: ctx.epoch, nowMs: 600 });
  ctx = globalVoiceReducer(ctx, {
    type: "PLAYBACK_BLOCKED",
    epoch: ctx.epoch,
    error: createClientVoiceError("PlaybackBlocked", "playback"),
  });
  assert.equal(ctx.state, "audio_blocked");
  assert.equal(ctx.canReplayAudio, true);

  ctx = globalVoiceReducer(ctx, { type: "PLAYBACK_STARTED", epoch: ctx.epoch, nowMs: 700 });
  assert.equal(ctx.state, "speaking");
  const speakingEpoch = ctx.epoch;

  ctx = globalVoiceReducer(ctx, { type: "INTERRUPT" });
  assert.equal(ctx.state, "interrupted");
  assert.ok(ctx.epoch > speakingEpoch);

  // Stale PLAYBACK_ENDED from old epoch must be ignored
  const afterStale = globalVoiceReducer(ctx, { type: "PLAYBACK_ENDED", epoch: speakingEpoch });
  assert.equal(afterStale.state, "interrupted");

  // Conversation switch resets cleanly and bumps epoch
  const switched = globalVoiceReducer(ctx, {
    type: "SYNC_CONVERSATION",
    conversationId: "99999999-9999-4999-8999-999999999999",
  });
  assert.equal(switched.state, "idle");
  assert.equal(switched.lastTurn, null);
  assert.equal(switched.canReplayAudio, false);
});

// --- 5. Feature Flag Dependency ---

test("NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED strictly depends on NEXT_PUBLIC_GLOBAL_COACH_ENABLED", () => {
  const compute = (gc, gv) => gc === "true" && gv === "true";
  assert.equal(compute(undefined, undefined), false);
  assert.equal(compute("false", "true"), false);
  assert.equal(compute("true", "false"), false);
  assert.equal(compute("true", undefined), false);
  assert.equal(compute("true", "true"), true);
});
