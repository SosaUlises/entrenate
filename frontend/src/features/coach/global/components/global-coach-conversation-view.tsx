"use client";

import { AlertCircle, ArrowRight } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, type ReactNode } from "react";
import {
  CoachMessage,
  ConversationComposer,
  ConversationEmptyState,
  ConversationError,
  ConversationHeader,
  ConversationProcessing,
  ConversationShell,
  ConversationThread,
  UserMessage,
} from "@/components/conversation";
import { buttonClassName } from "@/components/ui/button";
import { Chip } from "@/components/ui/chip";
import type {
  CoachExpression,
  CoachOperationalState,
} from "@/components/ui/coach-eyes";
import { Skeleton } from "@/components/ui/skeleton";
import { useAuthenticatedUser } from "@/features/auth/context/authenticated-user-context";
import { CoachResponseMarkdown } from "@/features/coach/components/coach-response-markdown";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import { env } from "@/lib/env";
import { useGlobalCoachConversation } from "../hooks/use-global-coach-conversation";
import {
  GLOBAL_COACH_MAX_MESSAGE_CHARS,
  GLOBAL_COACH_TURN_STATUS,
  type GlobalCoachNormalizedTurn,
} from "../types/global-coach.types";
import { isValidUuid } from "../utils/global-coach-validation";

export type GlobalCoachConversationViewProps = {
  conversationId: string;
};

export function GlobalCoachConversationView({
  conversationId,
}: GlobalCoachConversationViewProps) {
  const router = useRouter();
  const user = useAuthenticatedUser();
  const { invalidateSession } = useTrainingProfileGate();

  const isEnabled = env.globalCoachEnabled;
  const hasValidId = isValidUuid(conversationId);

  const handleBack = useCallback(() => {
    router.push("/home");
  }, [router]);

  const handleUnauthenticated = useCallback(() => {
    invalidateSession();
    router.replace("/login");
  }, [invalidateSession, router]);

  const {
    turns,
    pendingTurn,
    failedTurn,
    draft,
    setDraft,
    hasMore,
    isLoading,
    isLoadingOlder,
    isSending,
    isNotFound,
    error,
    sendMessage,
    retryLastFailedTurn,
    loadOlderTurns,
    refresh,
  } = useGlobalCoachConversation({
    conversationId: isEnabled && hasValidId ? conversationId : null,
    userScope: user.userId,
    autoLoad: isEnabled && hasValidId,
    onUnauthenticated: handleUnauthenticated,
  });

  if (!isEnabled) {
    return (
      <ConversationShell
        ariaLabel="Conversación con Coach"
        header={
          <ConversationHeader
            backLabel="Volver al inicio"
            contextLabel="Coach"
            expression="neutral"
            onBack={handleBack}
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
              Esta experiencia todavía no está activa en este entorno. Podés seguir usando
              todas las herramientas de Entrenate desde el inicio.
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

  const showNotFound = !hasValidId || isNotFound;
  const latestTurn = turns.length > 0 ? turns[turns.length - 1] : null;

  let headerExpression: CoachExpression = "neutral";
  let headerOperationalState: CoachOperationalState = "available";

  if (isSending) {
    headerExpression = "concentration";
    headerOperationalState = "processing";
  } else if (showNotFound || error || failedTurn) {
    headerExpression = "concern";
    headerOperationalState = "available";
  } else if (latestTurn?.clarification) {
    headerExpression = "curiosity";
    headerOperationalState = "available";
  }

  const autoScrollKey = `${turns.length}-${pendingTurn?.clientTurnId ?? ""}-${failedTurn?.clientTurnId ?? ""}-${isSending ? 1 : 0}`;

  return (
    <ConversationShell
      ariaLabel="Conversación con Coach"
      composer={
        showNotFound ? undefined : (
          <ConversationComposer
            disabled={isLoading && turns.length === 0 && !pendingTurn}
            inputLabel="Escribí tu mensaje para Coach"
            isSending={isSending}
            maxLength={GLOBAL_COACH_MAX_MESSAGE_CHARS}
            onChange={setDraft}
            onSubmit={() => void sendMessage()}
            placeholder="Decime qué necesitás..."
            sendLabel="Enviar mensaje"
            value={draft}
          />
        )
      }
      header={
        <ConversationHeader
          backLabel="Volver al inicio"
          contextLabel="Coach"
          expression={headerExpression}
          onBack={handleBack}
          operationalState={headerOperationalState}
        />
      }
      mode="page"
    >
      {showNotFound ? (
        <div className="flex flex-1 flex-col items-center justify-center px-5 py-10 text-center">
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
        </div>
      ) : (
        <ConversationThread
          autoScrollKey={autoScrollKey}
          hasOlderMessages={hasMore}
          isLoadingOlder={isLoadingOlder}
          onLoadOlder={() => void loadOlderTurns()}
        >
          {isLoading && turns.length === 0 && !pendingTurn ? (
            <div
              aria-label="Cargando conversación"
              className="space-y-4 pt-2"
              role="status"
            >
              <div className="flex justify-end">
                <Skeleton className="h-12 w-3/5" rounded="md" />
              </div>
              <Skeleton className="h-24 w-5/6" rounded="md" />
            </div>
          ) : null}

          {!isLoading &&
          turns.length === 0 &&
          !pendingTurn &&
          !failedTurn &&
          !error ? (
            <ConversationEmptyState
              description="Contame qué necesitás entrenar hoy, qué dudas tenés o cómo venís con tus ejercicios."
              title="Estoy listo para ayudarte"
            />
          ) : null}

          {turns.map((turn, index) => {
            const isLatestTurn = index === turns.length - 1;
            const sensitiveValues = [
              turn.conversationId,
              turn.turnId,
              turn.proposal?.proposalId ?? "",
            ].filter(Boolean);

            const structuredSlot = buildTurnStructuredAddon({
              isLatestTurn,
              isSending,
              onSelectClarificationOption: (optionText) => {
                void sendMessage(optionText);
              },
              turn,
            });

            const displayAnswer =
              isLatestTurn &&
              turn.clarification &&
              turn.clarification.options.length > 0 &&
              turn.clarification.code === "select_routine_day"
                ? "¿Qué entrenamiento querés adaptar?"
                : turn.answer;

            return (
              <div className="flex flex-col gap-4" key={turn.turnId}>
                <UserMessage content={turn.userMessage} status="sent" />

                {turn.status === GLOBAL_COACH_TURN_STATUS.Completado &&
                displayAnswer ? (
                  <CoachMessage structuredContent={structuredSlot}>
                    <CoachResponseMarkdown
                      content={displayAnswer}
                      sensitiveValues={sensitiveValues}
                    />
                  </CoachMessage>
                ) : turn.status === GLOBAL_COACH_TURN_STATUS.Procesando ? (
                  <ConversationProcessing label="Procesando tu mensaje..." />
                ) : (
                  <ConversationError
                    message={
                      turn.safeErrorMessage ??
                      "No pudimos completar esta respuesta."
                    }
                  />
                )}
              </div>
            );
          })}

          {pendingTurn ? (
            <div className="flex flex-col gap-5">
              <UserMessage content={pendingTurn.userMessage} status="sending" />
              <ConversationProcessing label="Analizando tu consulta..." />
            </div>
          ) : null}

          {failedTurn ? (
            <div className="flex flex-col gap-4">
              <UserMessage content={failedTurn.userMessage} status="error" />
              <ConversationError
                isRetrying={isSending}
                message={failedTurn.message}
                onRetry={
                  failedTurn.retryable
                    ? () => void retryLastFailedTurn()
                    : undefined
                }
              />
            </div>
          ) : error ? (
            <ConversationError
              isRetrying={isLoading}
              message={error.message}
              onRetry={error.retryable ? () => void refresh() : undefined}
            />
          ) : null}
        </ConversationThread>
      )}
    </ConversationShell>
  );
}

function buildTurnStructuredAddon({
  isLatestTurn,
  isSending,
  onSelectClarificationOption,
  turn,
}: {
  isLatestTurn: boolean;
  isSending: boolean;
  onSelectClarificationOption: (option: string) => void;
  turn: GlobalCoachNormalizedTurn;
}): ReactNode {
  const blocks: ReactNode[] = [];

  if (turn.clarification) {
    const showInteractiveOptions =
      isLatestTurn && turn.clarification.options.length > 0;
    const normalizedAnswer = (turn.answer ?? "").trim();
    const normalizedQuestion = turn.clarification.question.trim();
    const isConciseRoutineDayPrompt =
      showInteractiveOptions && turn.clarification.code === "select_routine_day";
    const showQuestion =
      !isConciseRoutineDayPrompt &&
      normalizedQuestion.length > 0 &&
      normalizedQuestion !== normalizedAnswer;

    if (showInteractiveOptions) {
      blocks.push(
        <div className="flex flex-col gap-3" key="clarification">
          {showQuestion ? (
            <p className="text-sm font-medium leading-6 text-text-secondary">
              {turn.clarification.question}
            </p>
          ) : null}
          <div className="flex flex-wrap gap-2">
            {turn.clarification.options.map((option) => (
              <Chip
                disabled={isSending}
                key={option}
                onClick={() => onSelectClarificationOption(option)}
                variant="suggestion"
              >
                {option}
              </Chip>
            ))}
          </div>
        </div>,
      );
    } else if (showQuestion) {
      blocks.push(
        <div
          className="rounded-card border border-border bg-surface-elevated p-4"
          key="clarification"
        >
          <p className="text-sm font-medium leading-6 text-text-primary">
            {turn.clarification.question}
          </p>
        </div>,
      );
    }
  }

  if (turn.proposal) {
    const fallbackHref =
      turn.proposal.type === "PlanificacionRutina"
        ? "/coach/routines"
        : "/routines";
    const fallbackLabel =
      turn.proposal.type === "PlanificacionRutina"
        ? "Ir al planificador de rutinas"
        : "Ir a mis rutinas";

    blocks.push(
      <div
        className="rounded-card border border-border bg-surface-elevated p-4"
        key="proposal-stage-notice"
      >
        <p className="text-[0.8125rem] font-semibold leading-5 text-thermal-accent">
          Propuesta preparada (pendiente)
        </p>
        <p className="mt-1 font-brand text-base font-semibold text-text-primary">
          {turn.proposal.title}
        </p>
        <p className="mt-1.5 text-sm leading-5 text-text-secondary">
          La revisión y confirmación de propuestas desde la conversación global
          todavía no está disponible en esta etapa. Esta propuesta no fue
          aplicada a tu entrenamiento.
        </p>
        <div className="mt-3">
          <Link
            className="inline-flex min-h-11 items-center gap-1.5 rounded-control-sm text-sm font-semibold text-text-primary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:text-thermal-accent focus-visible:outline-2 focus-visible:outline-focus motion-reduce:transition-none"
            href={fallbackHref}
          >
            <span>{fallbackLabel}</span>
            <ArrowRight aria-hidden="true" size={16} strokeWidth={2} />
          </Link>
        </div>
      </div>,
    );
  }

  if (turn.handoff) {
    blocks.push(
      <div key="handoff">
        <Link
          className="inline-flex min-h-11 items-center gap-1.5 rounded-control-sm border border-border bg-surface-elevated px-4 text-sm font-semibold text-text-primary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:border-border-strong hover:bg-surface-active focus-visible:outline-2 focus-visible:outline-focus motion-reduce:transition-none"
          href={turn.handoff.route}
        >
          <span>{turn.handoff.label}</span>
          <ArrowRight aria-hidden="true" size={16} strokeWidth={2} />
        </Link>
      </div>,
    );
  }

  if (blocks.length === 0) return null;
  return <div className="flex flex-col gap-3">{blocks}</div>;
}
