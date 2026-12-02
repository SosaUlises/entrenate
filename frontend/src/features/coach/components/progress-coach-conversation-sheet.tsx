"use client";

import { Trash2 } from "lucide-react";
import { useRouter } from "next/navigation";
import { useEffect, useId, useRef, useState } from "react";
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
import { BottomSheet } from "@/components/ui/bottom-sheet";
import { Button } from "@/components/ui/button";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import { askCoachProgressQuestionAction } from "../actions/ask-coach-progress-question.action";
import { CoachResponseMarkdown } from "./coach-response-markdown";

const MAX_QUESTION_LENGTH = 500;

const PROGRESS_SUGGESTIONS: readonly ConversationSuggestion[] = [
  {
    id: "why-recommendation",
    label: "¿Por qué me recomendás este ajuste?",
    query: "¿Por qué me recomendás este ajuste?",
  },
  {
    id: "how-to-progress",
    label: "¿Qué necesito para progresar?",
    query: "¿Qué tendría que lograr para progresar en este ejercicio?",
  },
  {
    id: "consistency",
    label: "¿Cómo viene mi constancia?",
    query: "¿Cómo viene mi constancia en este ejercicio?",
  },
];

type ConversationExchange = {
  answer: string;
  id: number;
  question: string;
};

type ProgressCoachConversationSheetProps = {
  exerciseId: string;
  exerciseName: string;
};

export function ProgressCoachConversationSheet({
  exerciseId,
  exerciseName,
}: ProgressCoachConversationSheetProps) {
  return (
    <ProgressCoachConversationController
      exerciseId={exerciseId}
      exerciseName={exerciseName}
      key={exerciseId}
    />
  );
}

function ProgressCoachConversationController({
  exerciseId,
  exerciseName,
}: ProgressCoachConversationSheetProps) {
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

  // Invalidate any in-flight request if this exercise context unmounts.
  useEffect(() => {
    const epochRef = requestEpochRef;
    return () => {
      epochRef.current += 1;
    };
  }, []);

  // Focus composer when opening the conversation.
  useEffect(() => {
    if (!open) return;
    const frame = window.requestAnimationFrame(() => {
      composerInputRef.current?.focus();
    });
    return () => window.cancelAnimationFrame(frame);
  }, [open]);

  function handleClose() {
    setConfirmClearOpen(false);
    if (isSendingRef.current) {
      // Cancels local waiting and ignores late responses without cancelling remote execution.
      requestEpochRef.current += 1;
      isSendingRef.current = false;
      setIsSending(false);
      setPendingQuestion(null);
    }
    setOpen(false);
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

  async function sendQuestion(questionToSend: string) {
    if (isSendingRef.current) return;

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
      const result = await askCoachProgressQuestionAction(
        exerciseId,
        normalizedQuestion,
      );

      if (requestEpoch !== requestEpochRef.current) return;

      if (result.status === "unauthenticated") {
        invalidateSession();
        router.replace("/login");
        return;
      }

      if (result.status !== "ready") {
        setPendingQuestion(null);
        setFailedQuestion(normalizedQuestion);
        setRequestError(
          result.status === "not-found"
            ? "No encontramos el ejercicio para responder esta pregunta."
            : (result.message ??
                "No pudimos obtener una respuesta. Podés reintentar la última pregunta."),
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
    exchanges.length > 0 || Boolean(pendingQuestion) || Boolean(failedQuestion);
  const hasClearableContent =
    exchanges.length > 0 || Boolean(failedQuestion) || question.trim().length > 0;
  const headerExpression = isSending
    ? "concentration"
    : requestError
      ? "concern"
      : "neutral";
  const autoScrollKey = `${exchanges.length}-${pendingQuestion ?? ""}-${failedQuestion ?? ""}-${requestError ?? ""}`;

  return (
    <>
      <div className="mt-3 border-t border-border/70 pt-6">
        <Button fullWidth onClick={() => setOpen(true)} size="lg">
          Preguntar al Coach
        </Button>
      </div>

      <ConversationShell
        ariaLabelledBy={titleId}
        composer={
          <ConversationComposer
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
            placeholder="Escribí tu consulta..."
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
            backLabel="Volver al análisis de progreso"
            contextLabel={exerciseName}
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
              description="Preguntame sobre tu rendimiento en este ejercicio."
              disabled={isSending}
              ephemeralNotice="Conversación temporal. Cada consulta se responde de forma independiente."
              onSelectSuggestion={(suggestion) => void sendQuestion(suggestion.query)}
              suggestions={PROGRESS_SUGGESTIONS}
              title="Hablemos de tu progreso."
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
                    <CoachResponseMarkdown content={exchange.answer} />
                  </CoachMessage>
                </div>
              ))}

              {pendingQuestion ? (
                <div className="flex flex-col gap-6">
                  <UserMessage content={pendingQuestion} status="sending" />
                  <ConversationProcessing label="Analizando tu progreso..." />
                </div>
              ) : null}

              {failedQuestion && requestError && !isSending ? (
                <div className="flex flex-col gap-4">
                  <UserMessage content={failedQuestion} status="error" />
                  <ConversationError
                    isRetrying={isSending}
                    message={requestError}
                    onRetry={() => void sendQuestion(failedQuestion)}
                  />
                </div>
              ) : null}
            </>
          )}
        </ConversationThread>
      </ConversationShell>

      <BottomSheet
        closeLabel="Cancelar limpieza"
        description="Se borrarán los mensajes visibles y el borrador actual de este ejercicio."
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
          Esta acción limpia únicamente la conversación temporal en pantalla. No modifica tu historial ni tus registros de entrenamiento.
        </p>
      </BottomSheet>
    </>
  );
}
