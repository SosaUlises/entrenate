"use client";

import { MessageCircle, Trash2 } from "lucide-react";
import { useRouter } from "next/navigation";
import { useEffect, useId, useMemo, useRef, useState } from "react";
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
  type ConversationSuggestion,
} from "@/components/conversation";
import { Alert } from "@/components/ui/alert";
import { BottomSheet } from "@/components/ui/bottom-sheet";
import { Button } from "@/components/ui/button";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import { askSessionAdaptationQuestionAction } from "../actions/ask-session-adaptation-question.action";
import type {
  SessionAdaptationProposalResponse,
  SessionAdaptationRequest,
} from "../types/adaptive-training.types";
import { CoachResponseMarkdown } from "./coach-response-markdown";

// Verified against AskSessionAdaptationConversationCommandValidator.cs (MaximumLength(500)).
const MAX_QUESTION_LENGTH = 500;

type ConversationExchange = {
  answer: string;
  id: number;
  question: string;
};

type AdaptiveTrainingConversationSheetProps = {
  onInvalidate: () => void;
  onRegenerate: () => Promise<void>;
  proposal: SessionAdaptationProposalResponse;
  request: SessionAdaptationRequest;
};

export function AdaptiveTrainingConversationSheet({
  onInvalidate,
  onRegenerate,
  proposal,
  request,
}: AdaptiveTrainingConversationSheetProps) {
  return (
    <AdaptiveTrainingConversationController
      key={`${proposal.proposalId}:${proposal.proposalHash}`}
      onInvalidate={onInvalidate}
      onRegenerate={onRegenerate}
      proposal={proposal}
      request={request}
    />
  );
}

function buildSuggestions(
  proposal: SessionAdaptationProposalResponse,
): readonly ConversationSuggestion[] {
  const suggestions: ConversationSuggestion[] = [];
  const types = new Set(proposal.changes.map((item) => item.changeType));

  if (
    types.has("ExerciseSubstituted") ||
    types.has("OptionalAccessoryRemovedNoSubstitute") ||
    types.has("OptionalAccessoryRemovedForTime") ||
    types.has("RequiredExerciseUnavailable")
  ) {
    suggestions.push({
      id: "exercises",
      label: "¿Por qué cambiaste estos ejercicios?",
      query: "¿Por qué sustituiste o retiraste estos ejercicios en la sesión de hoy?",
    });
  }

  if (
    types.has("ExerciseSetsReducedForTime") ||
    types.has("OptionalAccessorySetsReducedForLighter")
  ) {
    suggestions.push({
      id: "volume",
      label: "¿Qué cambió en el volumen?",
      query: "¿Qué cambió en el volumen de series para esta sesión?",
    });
  }

  if (types.has("RirIncreased")) {
    suggestions.push({
      id: "effort",
      label: "¿Cómo interpreto el esfuerzo previsto?",
      query: "¿Cómo tengo que interpretar el RIR y el esfuerzo previsto para hoy?",
    });
  }

  if (suggestions.length < 3) {
    const fallbacks: ConversationSuggestion[] = [
      {
        id: "summary",
        label: "¿Cómo quedó adaptada esta sesión?",
        query: "¿Cómo quedó estructurada esta sesión con las condiciones de hoy?",
      },
      {
        id: "effort-general",
        label: "¿Cómo interpreto el esfuerzo previsto?",
        query: "¿Cómo tengo que interpretar el esfuerzo y el RIR previstos para hoy?",
      },
      {
        id: "duration",
        label: "¿Cómo se calculó la duración?",
        query: "¿Cómo influye el tiempo disponible en los ajustes de esta sesión?",
      },
    ];

    for (const fallback of fallbacks) {
      if (suggestions.length >= 3) break;
      if (!suggestions.some((item) => item.label === fallback.label)) {
        suggestions.push(fallback);
      }
    }
  }

  return suggestions.slice(0, 3);
}

function AdaptiveTrainingConversationController({
  onInvalidate,
  onRegenerate,
  proposal,
  request,
}: AdaptiveTrainingConversationSheetProps) {
  const router = useRouter();
  const { invalidateSession } = useTrainingProfileGate();
  const titleId = useId();
  const composerInputRef = useRef<HTMLTextAreaElement>(null);
  const requestEpochRef = useRef(0);
  const exchangeIdRef = useRef(0);
  const isSendingRef = useRef(false);

  const [open, setOpen] = useState(false);
  const [confirmClearOpen, setConfirmClearOpen] = useState(false);
  const [exchanges, setExchanges] = useState<ConversationExchange[]>([]);
  const [question, setQuestion] = useState("");
  const [pendingQuestion, setPendingQuestion] = useState<string | null>(null);
  const [failedQuestion, setFailedQuestion] = useState<string | null>(null);
  const [requestError, setRequestError] = useState<string | null>(null);
  const [isSending, setIsSending] = useState(false);
  const [isStale, setIsStale] = useState(false);

  const sensitiveValues = useMemo(
    () => [
      ...new Set([
        proposal.proposalId,
        proposal.proposalHash,
        request.routineDayId,
        ...(request.availableEquipmentIds ?? []),
        ...request.excludedExerciseIds,
        ...proposal.originalExercises.map((exercise) => exercise.exerciseId),
        ...proposal.adaptedExercises.map((exercise) => exercise.exerciseId),
        ...proposal.changes.map((change) => change.sourceRoutineExerciseId),
      ]),
    ],
    [proposal, request],
  );

  const suggestions = useMemo(() => buildSuggestions(proposal), [proposal]);

  useEffect(() => {
    const epochRef = requestEpochRef;
    return () => {
      epochRef.current += 1;
    };
  }, []);

  useEffect(() => {
    if (!open || isStale) return;
    const frame = window.requestAnimationFrame(() => {
      composerInputRef.current?.focus();
    });
    return () => window.cancelAnimationFrame(frame);
  }, [isStale, open]);

  function handleClose() {
    setConfirmClearOpen(false);
    if (isSendingRef.current) {
      requestEpochRef.current += 1;
      isSendingRef.current = false;
      setIsSending(false);
      setPendingQuestion(null);
    }
    setOpen(false);
    if (isStale) {
      onInvalidate();
    }
  }

  function handleClearThread() {
    if (isSendingRef.current) return;
    requestEpochRef.current += 1;
    exchangeIdRef.current = 0;
    setExchanges([]);
    setQuestion("");
    setPendingQuestion(null);
    setFailedQuestion(null);
    setRequestError(null);
    setConfirmClearOpen(false);
  }

  function handleRegenerate() {
    setConfirmClearOpen(false);
    setOpen(false);
    void onRegenerate();
  }

  async function sendQuestion(questionToSend: string) {
    if (isSendingRef.current || isStale) return;

    const normalizedQuestion = questionToSend.trim();
    if (
      normalizedQuestion.length === 0 ||
      questionToSend.length > MAX_QUESTION_LENGTH
    ) {
      return;
    }

    const requestEpoch = requestEpochRef.current;
    isSendingRef.current = true;
    setIsSending(true);
    setPendingQuestion(normalizedQuestion);
    setRequestError(null);
    setFailedQuestion(null);

    try {
      const result = await askSessionAdaptationQuestionAction(
        proposal.proposalId,
        proposal.proposalHash,
        request,
        normalizedQuestion,
      );

      if (requestEpoch !== requestEpochRef.current) return;

      if (result.status === "unauthenticated") {
        invalidateSession();
        router.replace("/login");
        return;
      }

      if (result.status === "stale") {
        setPendingQuestion(null);
        setIsStale(true);
        return;
      }

      if (result.status !== "ready") {
        setPendingQuestion(null);
        setFailedQuestion(normalizedQuestion);
        setRequestError(
          result.message ??
            "No pudimos obtener una respuesta. Podés reintentar la última pregunta.",
        );
        return;
      }

      exchangeIdRef.current += 1;
      setExchanges((current) => [
        ...current,
        {
          answer: result.answer,
          id: exchangeIdRef.current,
          question: normalizedQuestion,
        },
      ]);
      setPendingQuestion(null);
      setQuestion((current) =>
        current.trim() === normalizedQuestion ? "" : current,
      );
    } catch {
      if (requestEpoch !== requestEpochRef.current) return;

      setPendingQuestion(null);
      setFailedQuestion(normalizedQuestion);
      setRequestError(
        "No pudimos obtener una respuesta. Podés reintentar la última pregunta.",
      );
    } finally {
      if (requestEpoch === requestEpochRef.current) {
        isSendingRef.current = false;
        setIsSending(false);
      }
    }
  }

  const hasThreadContent =
    exchanges.length > 0 ||
    Boolean(pendingQuestion) ||
    Boolean(failedQuestion) ||
    isStale;
  const hasClearableContent =
    exchanges.length > 0 || Boolean(failedQuestion) || question.trim().length > 0;
  const headerExpression = isSending
    ? "concentration"
    : requestError || isStale
      ? "concern"
      : "neutral";
  const autoScrollKey = `${exchanges.length}-${pendingQuestion ?? ""}-${failedQuestion ?? ""}-${requestError ?? ""}-${isStale}`;

  return (
    <>
      <Button
        fullWidth
        onClick={() => setOpen(true)}
        size="lg"
        variant="secondary"
      >
        <MessageCircle aria-hidden="true" strokeWidth={2} />
        Consultar al Coach
      </Button>

      <ConversationShell
        ariaLabelledBy={titleId}
        composer={
          <ConversationComposer
            disabled={isStale}
            inputRef={composerInputRef}
            isSending={isSending}
            maxLength={MAX_QUESTION_LENGTH}
            onChange={(nextValue) => {
              setQuestion(nextValue);
              if (requestError && !failedQuestion) {
                setRequestError(null);
              }
            }}
            onSubmit={() => void sendQuestion(question)}
            placeholder={
              isStale
                ? "Regenerá la adaptación para seguir consultando."
                : "Escribí tu consulta sobre esta adaptación..."
            }
            value={question}
          />
        }
        header={
          <ConversationHeader
            action={
              hasClearableContent && !isSending ? (
                <button
                  aria-label="Limpiar conversación"
                  className="flex size-11 items-center justify-center rounded-control-sm text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
                  onClick={() => setConfirmClearOpen(true)}
                  title="Limpiar conversación"
                  type="button"
                >
                  <Trash2 aria-hidden="true" size={18} strokeWidth={2} />
                </button>
              ) : undefined
            }
            backIcon="back"
            backLabel="Volver a la propuesta de adaptación"
            contextLabel="Tu sesión adaptada"
            expression={headerExpression}
            onBack={handleClose}
            operationalState={isSending ? "processing" : "available"}
            titleId={titleId}
          />
        }
        mode="modal"
        onClose={handleClose}
        open={open}
      >
        <ConversationThread autoScrollKey={autoScrollKey}>
          {!hasThreadContent ? (
            <ConversationEmptyState
              description="Consultame sobre los cambios, el volumen o el esfuerzo previsto. Las consultas explican esta propuesta sin modificarla."
              disabled={isSending || isStale}
              ephemeralNotice="Conversación temporal. Cada consulta se responde de forma independiente."
              onSelectSuggestion={(suggestion) => void sendQuestion(suggestion.query)}
              suggestions={suggestions}
              title="Hablemos de tu sesión."
            />
          ) : (
            <>
              <p className="text-center text-[0.8125rem] leading-5 text-text-muted">
                Conversación temporal. Cada consulta se responde de forma independiente.
              </p>

              {exchanges.map((exchange) => (
                <div className="flex flex-col gap-6" key={exchange.id}>
                  <UserMessage content={exchange.question} />
                  <CoachMessage>
                    <CoachResponseMarkdown
                      content={exchange.answer}
                      sensitiveValues={sensitiveValues}
                    />
                  </CoachMessage>
                </div>
              ))}

              {pendingQuestion ? (
                <div className="flex flex-col gap-6">
                  <UserMessage content={pendingQuestion} status="sending" />
                  <ConversationProcessing label="Analizando tu sesión..." />
                </div>
              ) : null}

              {failedQuestion && requestError && !isSending && !isStale ? (
                <div className="flex flex-col gap-4">
                  <UserMessage content={failedQuestion} status="error" />
                  <ConversationError
                    isRetrying={isSending}
                    message={requestError}
                    onRetry={() => void sendQuestion(failedQuestion)}
                  />
                </div>
              ) : null}

              {isStale ? (
                <div className="space-y-3">
                  <Alert title="Esta propuesta quedó desactualizada" variant="warning">
                    Tu rutina, perfil o catálogo cambiaron. Regenerá la adaptación para seguir consultando.
                  </Alert>
                  <Button
                    fullWidth
                    onClick={handleRegenerate}
                    size="md"
                    variant="primary"
                  >
                    Generar nueva adaptación
                  </Button>
                </div>
              ) : null}
            </>
          )}
        </ConversationThread>
      </ConversationShell>

      <BottomSheet
        closeLabel="Cancelar limpieza"
        description="Se borrarán los mensajes visibles y el borrador actual sobre esta adaptación."
        footer={
          <div className="flex flex-col gap-2 sm:flex-row-reverse">
            <Button
              fullWidth
              onClick={handleClearThread}
              size="md"
              variant="destructive"
            >
              Limpiar conversación
            </Button>
            <Button
              fullWidth
              onClick={() => setConfirmClearOpen(false)}
              size="md"
              variant="secondary"
            >
              Cancelar
            </Button>
          </div>
        }
        onClose={() => setConfirmClearOpen(false)}
        open={confirmClearOpen}
        title="¿Limpiar conversación?"
      >
        <p className="text-sm leading-6 text-text-secondary">
          Esta acción limpia únicamente la conversación temporal en pantalla. Tu propuesta de adaptación sigue intacta.
        </p>
      </BottomSheet>
    </>
  );
}
