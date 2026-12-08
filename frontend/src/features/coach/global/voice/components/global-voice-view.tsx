"use client";

import {
  AlertCircle,
  ArrowLeft,
  Keyboard,
  Mic,
  Pencil,
  RotateCcw,
  Square,
  Volume2,
  X,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useId, useState } from "react";
import { AudioWaveform } from "@/components/ui/audio-waveform";
import { Button, buttonClassName } from "@/components/ui/button";
import { CoachEyes } from "@/components/ui/coach-eyes";
import { VoiceMicButton } from "@/components/ui/voice-mic-button";
import { useAuthenticatedUser } from "@/features/auth/context/authenticated-user-context";
import { CoachResponseMarkdown } from "@/features/coach/components/coach-response-markdown";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import { cn } from "@/lib/class-names";
import { env } from "@/lib/env";
import { GlobalCoachStructuredContent } from "../../components/structured/global-coach-structured-content";
import { getClarificationDisplayAnswer } from "../../utils/global-coach-structured";
import { isValidUuid } from "../../utils/global-coach-validation";
import { useGlobalCoachVoice } from "../hooks/use-global-coach-voice";
import { GLOBAL_VOICE_MAX_CONVERSATION_MESSAGE_CHARS } from "../types/global-coach-voice.types";
import {
  classifyGlobalVoiceResponseLayout,
  formatVoiceElapsedTime,
  getGlobalVoiceVisualPresentation,
  getTextOnlyFallbackNotice,
  getTranscriptReviewReasonNotice,
  getVoiceMicDockLabel,
  shouldShowVoiceStatusHeading,
} from "../utils/global-coach-voice-ui";

export type GlobalVoiceViewProps = {
  conversationId: string | null;
};

/**
 * Immersive Global Voice screen (/coach/voice and /coach/c/[conversationId]/voice).
 * Pure consumer of useGlobalCoachVoice: zero duplicated MediaRecorder, STT, TTS,
 * playback, handoff, or proposal confirmation logic.
 */
export function GlobalVoiceView({ conversationId }: GlobalVoiceViewProps) {
  const router = useRouter();
  const user = useAuthenticatedUser();
  const { invalidateSession } = useTrainingProfileGate();
  const reviewTextareaId = useId();
  const [compactHeight, setCompactHeight] = useState(false);

  const isGlobalCoachOn = env.globalCoachEnabled;
  const isVoiceOn = env.globalCoachVoiceEnabled;
  const hasInvalidId = conversationId !== null && !isValidUuid(conversationId);
  const effectiveConversationId =
    conversationId && !hasInvalidId ? conversationId : null;

  useEffect(() => {
    const updateHeight = () => {
      setCompactHeight(window.innerHeight < 700);
    };
    updateHeight();
    window.addEventListener("resize", updateHeight);
    return () => window.removeEventListener("resize", updateHeight);
  }, []);

  const handleUnauthenticated = useCallback(() => {
    invalidateSession();
    router.replace("/login");
  }, [invalidateSession, router]);

  const handleConversationCreated = useCallback(
    (newConversationId: string) => {
      router.replace(`/coach/c/${newConversationId}/voice`);
    },
    [router],
  );

  const voice = useGlobalCoachVoice({
    conversationId: isVoiceOn ? effectiveConversationId : null,
    userScope: user.userId,
    autoSpeakResponses: true,
    onConversationCreated: handleConversationCreated,
    onUnauthenticated: handleUnauthenticated,
  });

  const { machine, conversation } = voice;
  const activeConversationId = machine.conversationId ?? effectiveConversationId;

  const textRoute = activeConversationId
    ? `/coach/c/${activeConversationId}`
    : "/coach/new";
  const backRoute = activeConversationId
    ? `/coach/c/${activeConversationId}`
    : "/home";

  const handleLeaveToRoute = useCallback(
    (href: string) => {
      voice.cleanupAll();
      router.push(href);
    },
    [router, voice],
  );

  // Guard 1: Feature flags disabled -> safe written fallback with zero voice endpoint calls
  if (!isGlobalCoachOn || !isVoiceOn) {
    const fallbackHref =
      isGlobalCoachOn && effectiveConversationId
        ? `/coach/c/${effectiveConversationId}`
        : "/home";
    return (
      <div className="flex min-h-[100dvh] flex-col bg-background text-text-primary">
        <header className="mx-auto flex w-full max-w-[37.5rem] items-center justify-between px-4 py-3">
          <Link
            aria-label="Volver"
            className="flex size-11 items-center justify-center rounded-control-sm text-text-secondary transition-colors hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
            href={fallbackHref}
          >
            <ArrowLeft aria-hidden="true" size={20} strokeWidth={2} />
          </Link>
          <span className="text-sm font-semibold text-text-secondary">Coach</span>
          <span aria-hidden="true" className="size-11" />
        </header>
        <main className="mx-auto flex w-full max-w-[37.5rem] flex-1 flex-col items-center justify-center px-5 py-10 text-center">
          <div className="w-full max-w-md space-y-5 rounded-container border border-border bg-surface-elevated p-5">
            <h1 className="font-brand text-xl font-semibold text-text-primary">
              Voz global no habilitada
            </h1>
            <p className="text-sm leading-6 text-text-secondary">
              Esta modalidad todavía no está activa en este entorno. Podés continuar
              conversando por texto.
            </p>
            <Link
              className={buttonClassName({
                fullWidth: true,
                size: "lg",
                variant: "primary",
              })}
              href={fallbackHref}
            >
              {isGlobalCoachOn && effectiveConversationId
                ? "Volver a la conversación"
                : "Volver al inicio"}
            </Link>
          </div>
        </main>
      </div>
    );
  }

  // Guard 2: Invalid UUID or deleted/foreign conversation
  if (hasInvalidId || conversation.isNotFound) {
    return (
      <div className="flex min-h-[100dvh] flex-col bg-background text-text-primary">
        <header className="mx-auto flex w-full max-w-[37.5rem] items-center justify-between px-4 py-3">
          <Link
            aria-label="Volver al inicio"
            className="flex size-11 items-center justify-center rounded-control-sm text-text-secondary transition-colors hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
            href="/home"
          >
            <ArrowLeft aria-hidden="true" size={20} strokeWidth={2} />
          </Link>
          <span className="text-sm font-semibold text-text-secondary">Coach</span>
          <span aria-hidden="true" className="size-11" />
        </header>
        <main className="mx-auto flex w-full max-w-[37.5rem] flex-1 flex-col items-center justify-center px-5 py-10 text-center">
          <div className="w-full max-w-md space-y-4 rounded-container border border-border bg-surface-elevated p-5">
            <div className="flex flex-col items-center gap-2">
              <span
                aria-hidden="true"
                className="flex size-11 items-center justify-center rounded-full bg-error/12 text-error"
              >
                <AlertCircle size={22} strokeWidth={2} />
              </span>
              <h1 className="font-brand text-xl font-semibold text-text-primary">
                Conversación no disponible
              </h1>
              <p className="text-sm leading-6 text-text-secondary">
                No encontramos esta conversación o ya fue eliminada.
              </p>
            </div>
            <Link
              className={buttonClassName({
                fullWidth: true,
                size: "lg",
                variant: "primary",
              })}
              href="/home"
            >
              Volver al inicio
            </Link>
          </div>
        </main>
      </div>
    );
  }

  const presentation = getGlobalVoiceVisualPresentation(
    machine.state,
    machine.error?.message,
  );
  const reviewReasonNotice = getTranscriptReviewReasonNotice(machine.reviewReason);
  const textOnlyNotice = getTextOnlyFallbackNotice(machine.textOnlyReason);

  const reviewCharCount = machine.transcriptText.length;
  const reviewTrimmed = machine.transcriptText.trim();
  const isReviewTooLong = reviewCharCount > GLOBAL_VOICE_MAX_CONVERSATION_MESSAGE_CHARS;
  const canSubmitReview = reviewTrimmed.length > 0 && !isReviewTooLong;

  const activeTurn = machine.lastTurn;
  const showTurnResponse =
    Boolean(activeTurn) &&
    machine.state !== "recording" &&
    machine.state !== "transcribing" &&
    machine.state !== "transcript_review";

  const sensitiveValues = activeTurn
    ? [
        activeTurn.conversationId,
        activeTurn.turnId,
        activeTurn.proposal?.proposalId ?? "",
      ].filter(Boolean)
    : [];

  const displayAnswer = activeTurn
    ? getClarificationDisplayAnswer(activeTurn.clarification, activeTurn.answer, true)
    : null;

  const hasStructuredAddon = Boolean(
    activeTurn &&
      (activeTurn.structuredContent ||
        activeTurn.clarification ||
        activeTurn.proposal ||
        activeTurn.handoff),
  );

  const responseLayout = showTurnResponse
    ? classifyGlobalVoiceResponseLayout({
        hasStructuredAddon,
        answerText: displayAnswer,
      })
    : null;

  const isBriefResponse = responseLayout === "brief";
  const showStatusHeading = shouldShowVoiceStatusHeading(
    machine.state,
    showTurnResponse,
  );
  const canInlineReplay =
    showTurnResponse &&
    machine.canReplayAudio &&
    machine.state !== "audio_blocked";
  const micDockLabel = getVoiceMicDockLabel(Boolean(activeTurn?.clarification));

  const eyesSize = showTurnResponse
    ? isBriefResponse
      ? compactHeight
        ? 100
        : 108
      : 88
    : compactHeight
      ? 112
      : 128;

  const showBottomDock =
    machine.state !== "transcript_review" &&
    machine.state !== "permission_denied" &&
    machine.state !== "unsupported";

  return (
    <div
      className="flex h-[100dvh] flex-col overflow-hidden bg-background text-text-primary"
      data-voice-screen-state={machine.state}
    >
      {/* Polite screen-reader status announcement (state transitions only, never per-tick timer) */}
      <div aria-live="polite" className="sr-only" role="status">
        {presentation.liveAnnouncement}
      </div>

      {/* Discreet immersive header */}
      <header className="mx-auto flex w-full max-w-[37.5rem] shrink-0 items-center justify-between px-4 py-3">
        <button
          aria-label="Volver"
          className="flex size-11 items-center justify-center rounded-control-sm text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
          onClick={() => handleLeaveToRoute(backRoute)}
          type="button"
        >
          <ArrowLeft aria-hidden="true" size={20} strokeWidth={2} />
        </button>

        <span className="text-sm font-semibold tracking-tight text-text-secondary">
          Coach
        </span>

        <button
          aria-label="Escribir en teclado"
          className="inline-flex min-h-11 min-w-11 items-center justify-center gap-1.5 rounded-control-sm px-2.5 text-sm font-semibold text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
          onClick={() => handleLeaveToRoute(textRoute)}
          type="button"
        >
          <Keyboard aria-hidden="true" size={18} strokeWidth={2} />
          <span className="hidden sm:inline">Escribir</span>
        </button>
      </header>

      {/* Main scrollable stage */}
      <main className="coach-scrollbar mx-auto flex min-h-0 w-full max-w-[37.5rem] flex-1 flex-col overflow-y-auto px-5 pb-6">
        {isBriefResponse && activeTurn ? (
          /* Centered protagonist composition for brief responses */
          <section
            aria-label="Respuesta del Coach"
            className="my-auto flex flex-col items-center py-5 text-center"
            data-voice-response-layout="brief"
          >
            <CoachEyes
              ambientMotion
              expression={presentation.eyesExpression}
              operationalState={presentation.eyesOperationalState}
              size={eyesSize}
            />

            {showStatusHeading ? (
              <div className="mt-4 max-w-md space-y-1">
                <h1 className="font-brand text-xl font-semibold leading-tight tracking-tight text-text-primary sm:text-2xl">
                  {presentation.heading}
                </h1>
                {presentation.subtitle ? (
                  <p className="text-sm leading-6 text-text-secondary">
                    {presentation.subtitle}
                  </p>
                ) : null}
              </div>
            ) : null}

            {/* Recovering turn actions */}
            {machine.state === "recovering_turn" ? (
              <div className="mt-5 flex w-full max-w-sm flex-col gap-2.5">
                <Button
                  fullWidth
                  onClick={() => void voice.retryPendingTurn()}
                  size="lg"
                  variant="primary"
                >
                  <RotateCcw aria-hidden="true" size={18} strokeWidth={2} />
                  Reintentar recuperación
                </Button>
                <Button
                  fullWidth
                  onClick={() => handleLeaveToRoute(textRoute)}
                  size="md"
                  variant="secondary"
                >
                  Continuar por texto
                </Button>
              </div>
            ) : null}

            {/* Autoplay blocked: direct gesture button invoking replayResponseAudio() */}
            {machine.state === "audio_blocked" ? (
              <div className="mt-5 w-full max-w-xs">
                <Button
                  fullWidth
                  onClick={() => void voice.replayResponseAudio()}
                  size="lg"
                  variant="primary"
                >
                  <Volume2 aria-hidden="true" size={19} strokeWidth={2} />
                  Escuchar respuesta
                </Button>
              </div>
            ) : null}

            <div className="mt-6 w-full max-w-lg space-y-3">
              <p className="text-xs font-medium leading-5 text-text-muted">
                «{activeTurn.userMessage}»
              </p>

              {displayAnswer ? (
                <div className="text-[1.1875rem] leading-[1.55] font-medium text-text-primary sm:text-[1.25rem]">
                  <CoachResponseMarkdown
                    content={displayAnswer}
                    sensitiveValues={sensitiveValues}
                  />
                </div>
              ) : null}

              {canInlineReplay ? (
                <div className="pt-1">
                  <button
                    className="inline-flex min-h-11 items-center gap-1.5 rounded-control-sm border border-border/80 bg-surface-elevated/60 px-3.5 text-xs font-semibold text-text-primary transition-colors hover:border-border-strong hover:bg-surface-interactive focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
                    onClick={() => void voice.replayResponseAudio()}
                    type="button"
                  >
                    <Volume2 aria-hidden="true" size={15} strokeWidth={2} />
                    Escuchar de nuevo
                  </button>
                </div>
              ) : null}

              {textOnlyNotice ? (
                <p className="text-xs font-medium leading-5 text-text-secondary">
                  {textOnlyNotice}
                </p>
              ) : null}
            </div>
          </section>
        ) : (
          <>
            {/* CoachEyes hero / compact presence */}
            <section
              className={cn(
                "flex flex-col items-center text-center",
                showTurnResponse ? "pt-2 pb-4" : "my-auto py-6",
              )}
            >
              <CoachEyes
                ambientMotion
                audioLevel={machine.state === "recording" ? voice.audioLevel : undefined}
                expression={presentation.eyesExpression}
                operationalState={presentation.eyesOperationalState}
                size={eyesSize}
              />

              {showStatusHeading ? (
                <div className="mt-5 max-w-md space-y-1.5">
                  <h1 className="font-brand text-[1.625rem] font-semibold leading-tight tracking-tight text-text-primary sm:text-[1.875rem]">
                    {presentation.heading}
                  </h1>
                  {presentation.subtitle ? (
                    <p className="text-[0.9375rem] leading-6 text-text-secondary">
                      {presentation.subtitle}
                    </p>
                  ) : null}
                </div>
              ) : null}

              {/* Live recording real acoustic waveform + tabular elapsed timer */}
              {machine.state === "recording" ? (
                <div className="mt-6 flex w-full max-w-xs flex-col items-center gap-3">
                  <AudioWaveform
                    density="immersive"
                    level={voice.audioLevel}
                    variant="listening"
                  />
                  <p
                    className="tabular-data font-brand text-sm font-semibold text-text-secondary"
                    data-testid="voice-elapsed-timer"
                  >
                    {formatVoiceElapsedTime(voice.captureElapsedMs)}{" "}
                    <span className="text-text-muted">/ 0:30</span>
                  </p>
                </div>
              ) : null}

              {/* Sending turn: show user's sent message calmly */}
              {machine.state === "sending_turn" && machine.pendingMessage ? (
                <div className="mt-5 w-full max-w-md rounded-card border border-border bg-surface-elevated px-4 py-3 text-left">
                  <p className="text-xs font-semibold uppercase tracking-wide text-text-muted">
                    Tu consulta
                  </p>
                  <p className="mt-1 text-sm leading-6 text-text-primary">
                    {machine.pendingMessage}
                  </p>
                </div>
              ) : null}

              {/* Recovering turn actions */}
              {machine.state === "recovering_turn" ? (
                <div className="mt-6 flex w-full max-w-sm flex-col gap-2.5">
                  <Button
                    fullWidth
                    onClick={() => void voice.retryPendingTurn()}
                    size="lg"
                    variant="primary"
                  >
                    <RotateCcw aria-hidden="true" size={18} strokeWidth={2} />
                    Reintentar recuperación
                  </Button>
                  <Button
                    fullWidth
                    onClick={() => handleLeaveToRoute(textRoute)}
                    size="md"
                    variant="secondary"
                  >
                    Continuar por texto
                  </Button>
                </div>
              ) : null}

              {/* Autoplay blocked: direct gesture button invoking replayResponseAudio() */}
              {machine.state === "audio_blocked" ? (
                <div className="mt-5 w-full max-w-xs">
                  <Button
                    fullWidth
                    onClick={() => void voice.replayResponseAudio()}
                    size="lg"
                    variant="primary"
                  >
                    <Volume2 aria-hidden="true" size={19} strokeWidth={2} />
                    Escuchar respuesta
                  </Button>
                </div>
              ) : null}

              {/* Permission denied / Unsupported recovery */}
              {machine.state === "permission_denied" || machine.state === "unsupported" ? (
                <div className="mt-6 flex w-full max-w-sm flex-col gap-2.5">
                  {machine.state === "permission_denied" ? (
                    <Button
                      fullWidth
                      onClick={() => void voice.startRecording()}
                      size="lg"
                      variant="primary"
                    >
                      <Mic aria-hidden="true" size={18} strokeWidth={2} />
                      Reintentar micrófono
                    </Button>
                  ) : null}
                  <Button
                    fullWidth
                    onClick={() => handleLeaveToRoute(textRoute)}
                    size="lg"
                    variant={machine.state === "unsupported" ? "primary" : "secondary"}
                  >
                    Continuar escribiendo
                  </Button>
                </div>
              ) : null}

              {/* Transcript Review Panel (optional or mandatory on 30s cutoff / >500 chars) */}
              {machine.state === "transcript_review" ? (
                <div className="mt-6 w-full space-y-4 rounded-container border border-border bg-surface-elevated p-4 text-left sm:p-5">
                  {reviewReasonNotice ? (
                    <p
                      className={cn(
                        "text-xs font-medium leading-5",
                        isReviewTooLong ? "text-error" : "text-text-secondary",
                      )}
                    >
                      {reviewReasonNotice}
                    </p>
                  ) : null}

                  <div>
                    <label className="sr-only" htmlFor={reviewTextareaId}>
                      Transcripción editable
                    </label>
                    <textarea
                      aria-invalid={isReviewTooLong || undefined}
                      className={cn(
                        "min-h-28 w-full resize-y rounded-control border bg-background px-3.5 py-3 text-base leading-6 text-text-primary caret-thermal-accent outline-none transition-colors focus-visible:border-focus",
                        isReviewTooLong ? "border-error" : "border-border-control",
                      )}
                      id={reviewTextareaId}
                      onChange={(e) => voice.updateTranscriptDraft(e.target.value)}
                      value={machine.transcriptText}
                    />
                    <div className="mt-1.5 flex items-center justify-between text-xs">
                      <span
                        className={cn(
                          "tabular-data font-medium",
                          isReviewTooLong ? "text-error" : "text-text-muted",
                        )}
                      >
                        {reviewCharCount} / {GLOBAL_VOICE_MAX_CONVERSATION_MESSAGE_CHARS}
                      </span>
                      {isReviewTooLong ? (
                        <span className="font-medium text-error">
                          Acortá el mensaje para enviar
                        </span>
                      ) : null}
                    </div>
                  </div>

                  <div className="flex flex-col gap-2.5 sm:flex-row-reverse">
                    <Button
                      disabled={!canSubmitReview}
                      fullWidth
                      onClick={() => void voice.submitReviewedTranscript()}
                      size="lg"
                      variant="primary"
                    >
                      Enviar mensaje
                    </Button>
                    <Button
                      fullWidth
                      onClick={voice.discardTranscript}
                      size="lg"
                      variant="secondary"
                    >
                      Descartar
                    </Button>
                  </div>
                </div>
              ) : null}
            </section>

            {/* Persisted Turn Answer, Clarifications, Structured Responses & Proposals */}
            {showTurnResponse && activeTurn ? (
              <section
                aria-label="Respuesta del Coach"
                className="w-full space-y-4 border-t border-border/60 pt-4"
                data-voice-response-layout="structured_or_extensive"
                onClick={(event) => {
                  // Ensure mic/audio resources are cleaned before navigating to Proposal Experience or handoffs
                  const anchor = (event.target as HTMLElement | null)?.closest("a");
                  if (anchor) {
                    voice.cleanupAll();
                  }
                }}
              >
                <div className="rounded-card bg-surface-elevated/60 px-3.5 py-2">
                  <p className="text-[0.6875rem] font-medium text-text-muted">Vos</p>
                  <p className="mt-0.5 text-sm leading-5 text-text-secondary">
                    {activeTurn.userMessage}
                  </p>
                </div>

                {displayAnswer ? (
                  <div className="text-[1.0625rem] leading-[1.6] text-text-primary">
                    <CoachResponseMarkdown
                      content={displayAnswer}
                      sensitiveValues={sensitiveValues}
                    />
                  </div>
                ) : null}

                {canInlineReplay ? (
                  <div>
                    <button
                      className="inline-flex min-h-11 items-center gap-1.5 rounded-control-sm border border-border/80 bg-surface-elevated/60 px-3.5 text-xs font-semibold text-text-primary transition-colors hover:border-border-strong hover:bg-surface-interactive focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
                      onClick={() => void voice.replayResponseAudio()}
                      type="button"
                    >
                      <Volume2 aria-hidden="true" size={15} strokeWidth={2} />
                      Escuchar de nuevo
                    </button>
                  </div>
                ) : null}

                {textOnlyNotice ? (
                  <p className="text-xs font-medium leading-5 text-text-secondary">
                    {textOnlyNotice}
                  </p>
                ) : null}

                {hasStructuredAddon ? (
                  <GlobalCoachStructuredContent
                    isLatestTurn
                    isSending={conversation.isSending}
                    onSelectClarificationOption={(optionText) => {
                      if (
                        machine.state === "speaking" ||
                        machine.state === "synthesizing"
                      ) {
                        voice.interruptSpeech();
                      }
                      void voice.sendVoiceMessage(optionText);
                    }}
                    turn={activeTurn}
                  />
                ) : null}
              </section>
            ) : null}
          </>
        )}
      </main>

      {/* Contextual bottom action dock */}
      {showBottomDock ? (
        <footer className="mx-auto w-full max-w-[37.5rem] shrink-0 border-t border-border/50 bg-background/95 px-5 pt-4 pb-[max(1.25rem,env(safe-area-inset-bottom))]">
          {machine.state === "recording" ? (
            <div className="grid grid-cols-3 items-center justify-items-center gap-3">
              <div className="flex flex-col items-center gap-1.5">
                <button
                  aria-label="Cancelar grabación"
                  className="flex size-12 items-center justify-center rounded-full border border-border bg-surface-elevated text-text-secondary transition-colors hover:border-border-strong hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
                  onClick={voice.cancelRecording}
                  type="button"
                >
                  <X aria-hidden="true" size={20} strokeWidth={2} />
                </button>
                <span className="text-xs font-medium text-text-secondary">
                  Cancelar
                </span>
              </div>

              <div className="flex flex-col items-center gap-1.5">
                <VoiceMicButton
                  ariaLabel="Finalizar y enviar"
                  onStopListening={voice.stopRecordingAndSend}
                  size="immersive"
                  state="listening"
                />
                <span className="text-xs font-semibold text-text-primary">
                  Enviar
                </span>
              </div>

              <div className="flex flex-col items-center gap-1.5">
                <button
                  aria-label="Finalizar y revisar transcripción"
                  className="flex size-12 items-center justify-center rounded-full border border-border bg-surface-elevated text-text-secondary transition-colors hover:border-border-strong hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
                  onClick={voice.stopRecordingForReview}
                  type="button"
                >
                  <Pencil aria-hidden="true" size={18} strokeWidth={2} />
                </button>
                <span className="text-xs font-medium text-text-secondary">
                  Revisar
                </span>
              </div>
            </div>
          ) : machine.state === "requesting_permission" ||
            machine.state === "transcribing" ? (
            <div className="flex flex-col items-center gap-3">
              <VoiceMicButton
                ariaLabel={
                  machine.state === "transcribing"
                    ? "Transcribiendo audio"
                    : "Esperando permiso de micrófono"
                }
                size="immersive"
                state="processing"
              />
              <Button
                onClick={voice.cancelRecording}
                size="sm"
                variant="secondary"
              >
                Cancelar
              </Button>
            </div>
          ) : machine.state === "sending_turn" ? (
            <div className="flex flex-col items-center gap-3">
              <VoiceMicButton
                ariaLabel="Preparando respuesta del Coach"
                size="immersive"
                state="processing"
              />
              <button
                className="min-h-11 px-3 text-sm font-medium text-text-secondary underline-offset-4 hover:text-text-primary hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
                onClick={() => handleLeaveToRoute(textRoute)}
                type="button"
              >
                Seguir por texto
              </button>
            </div>
          ) : machine.state === "synthesizing" || machine.state === "speaking" ? (
            <div className="flex items-center justify-center gap-4">
              <Button
                onClick={voice.interruptSpeech}
                size="lg"
                variant="secondary"
              >
                <Square
                  aria-hidden="true"
                  className="fill-current"
                  size={14}
                  strokeWidth={2}
                />
                Interrumpir
              </Button>
              <Button
                onClick={() => void voice.startRecording()}
                size="lg"
                variant="primary"
              >
                <Mic aria-hidden="true" size={18} strokeWidth={2} />
                Hablar
              </Button>
            </div>
          ) : (
            <div className="flex flex-col items-center gap-2.5">
              <VoiceMicButton
                ariaLabel={micDockLabel}
                onRetry={() => void voice.startRecording()}
                onStartListening={() => void voice.startRecording()}
                size="immersive"
                state={presentation.micState}
              />
              <span className="text-xs font-medium text-text-secondary">
                {micDockLabel}
              </span>
            </div>
          )}
        </footer>
      ) : null}
    </div>
  );
}
