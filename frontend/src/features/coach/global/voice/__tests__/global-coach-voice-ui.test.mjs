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
  getActiveAppNavSection,
  isGlobalCoachConversationPath,
  shouldShowBottomNav,
} = await import("@/components/layout/app-navigation");

const {
  classifyGlobalVoiceResponseLayout,
  formatVoiceElapsedTime,
  getGlobalVoiceVisualPresentation,
  getTextOnlyFallbackNotice,
  getTranscriptReviewReasonNotice,
  getVoiceMicDockLabel,
  shouldShowVoiceStatusHeading,
} = await import("../utils/global-coach-voice-ui.ts");

test("app-navigation treats /coach/voice and /coach/c/[id]/voice as immersive coach routes without Bottom Nav", () => {
  const convId = "11111111-1111-4111-8111-111111111111";

  assert.equal(isGlobalCoachConversationPath("/coach/voice"), true);
  assert.equal(shouldShowBottomNav("/coach/voice"), false);
  assert.equal(getActiveAppNavSection("/coach/voice"), "coach");

  assert.equal(isGlobalCoachConversationPath(`/coach/c/${convId}/voice`), true);
  assert.equal(shouldShowBottomNav(`/coach/c/${convId}/voice`), false);
  assert.equal(getActiveAppNavSection(`/coach/c/${convId}/voice`), "coach");

  // Unrelated routes unaffected
  assert.equal(shouldShowBottomNav("/home"), true);
  assert.equal(shouldShowBottomNav("/routines"), true);
});

test("getGlobalVoiceVisualPresentation maps all 16 states coherently without celebratory expressions on proposals", () => {
  const allStates = [
    "idle",
    "requesting_permission",
    "recording",
    "transcribing",
    "transcript_review",
    "sending_turn",
    "recovering_turn",
    "synthesizing",
    "speaking",
    "response_ready",
    "interrupted",
    "paused_for_proposal",
    "permission_denied",
    "unsupported",
    "audio_blocked",
    "error_recoverable",
  ];

  for (const state of allStates) {
    const view = getGlobalVoiceVisualPresentation(state);
    assert.ok(view.heading.length > 0, `Heading required for ${state}`);
    assert.ok(view.liveAnnouncement.length > 0, `Announcement required for ${state}`);
  }

  assert.equal(getGlobalVoiceVisualPresentation("idle").heading, "Hablemos.");
  assert.equal(getGlobalVoiceVisualPresentation("recording").heading, "Te escucho");
  assert.equal(getGlobalVoiceVisualPresentation("recording").eyesOperationalState, "listening");
  assert.equal(getGlobalVoiceVisualPresentation("transcribing").heading, "Transcribiendo...");
  assert.equal(getGlobalVoiceVisualPresentation("transcript_review").heading, "Esto es lo que escuché");
  assert.equal(getGlobalVoiceVisualPresentation("sending_turn").heading, "Un momento...");
  assert.equal(getGlobalVoiceVisualPresentation("audio_blocked").heading, "La respuesta está lista");

  // Pending proposal must NEVER use celebratory/positive expression
  const propView = getGlobalVoiceVisualPresentation("paused_for_proposal");
  assert.equal(propView.eyesExpression, "neutral");
  assert.equal(propView.micState, "waitingConfirmation");
});

test("formatVoiceElapsedTime and review/fallback notices produce clear Rioplatense copy", () => {
  assert.equal(formatVoiceElapsedTime(0), "0:00");
  assert.equal(formatVoiceElapsedTime(4900), "0:04");
  assert.equal(formatVoiceElapsedTime(30_000), "0:30");

  assert.ok(getTranscriptReviewReasonNotice("duration_limit_reached")?.includes("30 segundos"));
  assert.ok(getTranscriptReviewReasonNotice("exceeds_message_limit")?.includes("500 caracteres"));
  assert.equal(
    getTextOnlyFallbackNotice("speech_text_too_long"),
    "La respuesta completa está disponible para leer.",
  );
  assert.equal(getTextOnlyFallbackNotice("empty_response"), null);
});

test("response layout classification, heading suppression, and clarification dock label behave as expected", () => {
  assert.equal(
    classifyGlobalVoiceResponseLayout({
      hasStructuredAddon: false,
      answerText: "Tu objetivo actual es hipertrofia con 4 días por semana.",
    }),
    "brief",
  );

  assert.equal(
    classifyGlobalVoiceResponseLayout({
      hasStructuredAddon: true,
      answerText: "¿Sobre qué ejercicio querés revisar tu progreso?",
    }),
    "structured_or_extensive",
  );

  assert.equal(
    classifyGlobalVoiceResponseLayout({
      hasStructuredAddon: false,
      answerText: "A".repeat(260),
    }),
    "structured_or_extensive",
  );

  assert.equal(
    classifyGlobalVoiceResponseLayout({
      hasStructuredAddon: false,
      answerText: "Primer párrafo.\n\nSegundo párrafo.",
    }),
    "structured_or_extensive",
  );

  assert.equal(shouldShowVoiceStatusHeading("response_ready", true), false);
  assert.equal(shouldShowVoiceStatusHeading("response_ready", false), true);
  assert.equal(shouldShowVoiceStatusHeading("paused_for_proposal", true), true);
  assert.equal(shouldShowVoiceStatusHeading("audio_blocked", true), true);

  assert.equal(getVoiceMicDockLabel(false), "Tocá para hablar");
  assert.equal(getVoiceMicDockLabel(true), "Tocá para responder");
});
