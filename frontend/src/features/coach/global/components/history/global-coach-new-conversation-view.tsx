"use client";

import { History } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useState } from "react";
import {
  ConversationComposer,
  ConversationError,
  ConversationHeader,
  ConversationShell,
} from "@/components/conversation";
import { buttonClassName } from "@/components/ui/button";
import { CoachEyes } from "@/components/ui/coach-eyes";
import { useAuthenticatedUser } from "@/features/auth/context/authenticated-user-context";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import { env } from "@/lib/env";
import { useGlobalCoachStarter } from "../../hooks/use-global-coach-conversation";
import { GLOBAL_COACH_MAX_MESSAGE_CHARS } from "../../types/global-coach.types";
import { GlobalVoiceComposerLink } from "../../voice/components/global-voice-composer-link";
import {
  clearComposerDraft,
  readComposerDraft,
  writeComposerDraft,
} from "../../utils/global-coach-composer-draft";

const NEW_CONVERSATION_DRAFT_KEY = "new";

/**
 * Deferred-creation new Global Coach conversation view (/coach/new).
 * Does NOT persist a backend conversation until the user sends their first valid message,
 * preventing empty conversations when opening and leaving the screen.
 */
export function GlobalCoachNewConversationView() {
  const router = useRouter();
  const user = useAuthenticatedUser();
  const { invalidateSession } = useTrainingProfileGate();

  const isEnabled = env.globalCoachEnabled;
  const [draft, setDraft] = useState(() =>
    readComposerDraft(NEW_CONVERSATION_DRAFT_KEY, user.userId),
  );
  const { isStarting, startError, startWithMessage, clearStartError } =
    useGlobalCoachStarter({ userScope: user.userId });

  const handleBack = useCallback(() => {
    router.push("/coach/history");
  }, [router]);

  const handleSubmit = useCallback(async () => {
    if (isStarting) return;
    const result = await startWithMessage(draft);
    if (result.status === "unauthenticated") {
      invalidateSession();
      router.replace("/login");
      return;
    }
    if (result.status === "ready") {
      setDraft("");
      clearComposerDraft(NEW_CONVERSATION_DRAFT_KEY);
      router.replace(`/coach/c/${result.conversationId}`);
    }
  }, [draft, invalidateSession, isStarting, router, startWithMessage]);

  if (!isEnabled) {
    return (
      <ConversationShell
        ariaLabel="Nueva conversación con Coach"
        header={
          <ConversationHeader
            backLabel="Volver al inicio"
            contextLabel="Coach"
            expression="neutral"
            onBack={() => router.push("/home")}
            operationalState="available"
          />
        }
        mode="page"
      >
        <div className="flex flex-1 flex-col items-center justify-center px-5 py-10 text-center">
          <div className="w-full max-w-md space-y-5 rounded-container border border-border bg-surface-elevated p-5">
            <h1 className="font-brand text-xl font-semibold text-text-primary">
              Conversación global no habilitada
            </h1>
            <p className="text-sm leading-6 text-text-secondary">
              Esta experiencia todavía no está activa en este entorno.
            </p>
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
        </div>
      </ConversationShell>
    );
  }

  return (
    <ConversationShell
      ariaLabel="Nueva conversación con Coach"
      composer={
        <ConversationComposer
          disabled={isStarting}
          inputLabel="Escribí tu mensaje para Coach"
          isSending={isStarting}
          maxLength={GLOBAL_COACH_MAX_MESSAGE_CHARS}
          onChange={(val) => {
            if (startError) clearStartError();
            setDraft(val);
            writeComposerDraft(NEW_CONVERSATION_DRAFT_KEY, val, user.userId);
          }}
          onSubmit={() => void handleSubmit()}
          placeholder="Decime qué necesitás..."
          sendLabel="Enviar mensaje"
          trailingSlot={
            env.globalCoachVoiceEnabled ? (
              <GlobalVoiceComposerLink disabled={isStarting} href="/coach/voice" />
            ) : undefined
          }
          value={draft}
        />
      }
      header={
        <ConversationHeader
          action={
            <Link
              aria-label="Conversaciones anteriores"
              className="flex size-11 items-center justify-center rounded-control-sm text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
              href="/coach/history"
            >
              <History aria-hidden="true" size={20} strokeWidth={2} />
            </Link>
          }
          backLabel="Volver a conversaciones"
          contextLabel="Coach"
          expression={isStarting ? "concentration" : "neutral"}
          onBack={handleBack}
          operationalState={isStarting ? "processing" : "available"}
        />
      }
      mode="page"
    >
      <div className="flex flex-1 flex-col items-center justify-center px-5 py-8 text-center">
        <div className="flex max-w-sm flex-col items-center gap-4">
          <CoachEyes
            ambientMotion
            expression={isStarting ? "concentration" : "attention"}
            operationalState={isStarting ? "processing" : "available"}
            size={96}
          />
          <div className="space-y-1.5">
            <h1 className="font-brand text-[1.5rem] font-semibold leading-tight text-text-primary">
              ¿En qué te ayudo?
            </h1>
            <p className="text-[0.9375rem] leading-6 text-text-secondary">
              Contame qué necesitás para tu entrenamiento
            </p>
          </div>

          {startError ? (
            <div className="w-full pt-2 text-left">
              <ConversationError
                message={startError}
                onRetry={() => void handleSubmit()}
              />
            </div>
          ) : null}
        </div>
      </div>
    </ConversationShell>
  );
}
