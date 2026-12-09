"use client";

import { ArrowUpRight } from "lucide-react";
import Link from "next/link";
import { type ReactNode, useEffect, useMemo, useRef, useState } from "react";
import {
  CoachMessage,
  ConversationError,
  ConversationProcessing,
  UserMessage,
} from "@/components/conversation";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  CoachEyes,
  type CoachExpression,
} from "@/components/ui/coach-eyes";
import { Skeleton } from "@/components/ui/skeleton";
import {
  answerPostSessionCoachQuestionAction,
  getPostSessionCoachSummaryAction,
} from "@/features/coach/actions/post-session-coach.actions";
import type { PostSessionCoachSummary as PostSessionCoachSummaryDto } from "@/features/coach/types/live-coach.types";
import type { TrainingSessionExercise } from "@/features/training/types/training.types";
import {
  AdaptationsRow,
  BestSetsRow,
  computeSessionEvaluationCoverage,
  consolidateBestSets,
  ExerciseLogRow,
  ExercisePerformanceRow,
} from "./post-session-detail-sections";

type SummaryState =
  | { status: "loading" }
  | { status: "error" }
  | { status: "not-found" }
  | { status: "ready"; summary: PostSessionCoachSummaryDto };

type GuidedQuestion = {
  id: string;
  label: string;
  /** Exact phrase matched by PostSessionCoachAnswerResolver.cs */
  payload: string;
};

type ActiveExchange = {
  answer: string | null;
  error: boolean;
  label: string;
  payload: string;
  pending: boolean;
};

const GUIDED_QUESTIONS: readonly GuidedQuestion[] = [
  {
    id: "next-time",
    label: "¿Qué puedo mejorar?",
    payload: "¿Qué debería mirar la próxima vez?",
  },
  {
    id: "best-set",
    label: "¿Cuál fue mi mejor serie?",
    payload: "¿Cuál fue mi mejor serie?",
  },
  {
    id: "overall",
    label: "¿Cómo me fue?",
    payload: "¿Cómo me fue hoy?",
  },
  {
    id: "positive",
    label: "¿Qué salió bien?",
    payload: "¿Qué salió bien?",
  },
  {
    id: "worst",
    label: "¿Dónde rendí peor?",
    payload: "¿Dónde rendí peor?",
  },
  {
    id: "adaptations",
    label: "¿Qué adaptaciones hicimos?",
    payload: "¿Qué adaptaciones hicimos?",
  },
];

export type PostSessionCoachSummaryProps = {
  date: string | null;
  duration: string | null;
  exerciseLog: ReactNode;
  exercises: TrainingSessionExercise[];
  onUnauthenticated: () => void;
  plannedExerciseCount: number;
  registeredSetCount: number;
  sessionId: string;
  time: string | null;
};

export function PostSessionCoachSummary(props: PostSessionCoachSummaryProps) {
  return <PostSessionCoachController key={props.sessionId} {...props} />;
}

function PostSessionCoachController({
  date,
  duration,
  exerciseLog,
  exercises,
  onUnauthenticated,
  plannedExerciseCount,
  registeredSetCount,
  sessionId,
  time,
}: PostSessionCoachSummaryProps) {
  const [state, setState] = useState<SummaryState>({ status: "loading" });
  const [requestKey, setRequestKey] = useState(0);
  const [showAllQuestions, setShowAllQuestions] = useState(false);
  const [exchange, setExchange] = useState<ActiveExchange | null>(null);

  const summaryEpochRef = useRef(0);
  const questionEpochRef = useRef(0);
  const questionInFlightRef = useRef(false);

  useEffect(() => {
    const epoch = ++summaryEpochRef.current;

    void getPostSessionCoachSummaryAction(sessionId).then(
      (result) => {
        if (epoch !== summaryEpochRef.current) return;
        if (result.status === "unauthenticated") {
          onUnauthenticated();
          return;
        }
        if (result.status === "ready") {
          setState({ status: "ready", summary: result.summary });
          return;
        }
        setState({
          status: result.status === "not-found" ? "not-found" : "error",
        });
      },
      () => {
        if (epoch === summaryEpochRef.current) {
          setState({ status: "error" });
        }
      },
    );

    return () => {
      summaryEpochRef.current += 1;
    };
  }, [onUnauthenticated, requestKey, sessionId]);

  useEffect(() => {
    const epochRef = questionEpochRef;
    return () => {
      epochRef.current += 1;
    };
  }, []);

  async function askQuestion(question: GuidedQuestion) {
    if (questionInFlightRef.current) return;

    const epoch = ++questionEpochRef.current;
    questionInFlightRef.current = true;
    setExchange({
      answer: null,
      error: false,
      label: question.label,
      payload: question.payload,
      pending: true,
    });

    try {
      const result = await answerPostSessionCoachQuestionAction(
        sessionId,
        question.payload,
      );
      if (epoch !== questionEpochRef.current) return;

      if (result.status === "unauthenticated") {
        onUnauthenticated();
        return;
      }

      if (result.status === "ready") {
        setExchange({
          answer: result.answer,
          error: false,
          label: question.label,
          payload: question.payload,
          pending: false,
        });
        return;
      }

      setExchange({
        answer: null,
        error: true,
        label: question.label,
        payload: question.payload,
        pending: false,
      });
    } catch {
      if (epoch === questionEpochRef.current) {
        setExchange({
          answer: null,
          error: true,
          label: question.label,
          payload: question.payload,
          pending: false,
        });
      }
    } finally {
      if (epoch === questionEpochRef.current) {
        questionInFlightRef.current = false;
      }
    }
  }

  const summary = state.status === "ready" ? state.summary : null;
  const evaluationCoverage = useMemo(
    () => computeSessionEvaluationCoverage(exercises),
    [exercises],
  );

  const totalAssessedSets = summary
    ? summary.exercises.reduce((sum, ex) => sum + ex.assessedSets, 0)
    : 0;
  const totalRepTargetMetSets = summary
    ? summary.exercises.reduce((sum, ex) => sum + ex.repetitionTargetMetSets, 0)
    : 0;

  const totalRepAssessedSets =
    evaluationCoverage.totalRepAssessedSets > 0
      ? evaluationCoverage.totalRepAssessedSets
      : totalAssessedSets;
  const totalEffortAssessedSets = evaluationCoverage.totalEffortAssessedSets;

  const hasInsufficientData = summary !== null && totalAssessedSets === 0;
  const hasAllRepsMet =
    summary !== null &&
    totalRepAssessedSets > 0 &&
    summary.underperformanceEvents === 0 &&
    totalRepTargetMetSets === totalRepAssessedSets;
  const hasProvenGoodCompliance =
    hasAllRepsMet &&
    summary.excessiveEffortEvents === 0 &&
    totalEffortAssessedSets > 0;

  const coachExpression: CoachExpression =
    state.status === "loading" || exchange?.pending
      ? "concentration"
      : hasInsufficientData
        ? "curiosity"
        : hasProvenGoodCompliance
          ? "joy"
          : "neutral";

  const metadataLine = [date ?? "Fecha no disponible", time]
    .filter(Boolean)
    .join(" · ");

  const feedback = summary
    ? buildConversationalFeedback({
        hasAllRepsMet,
        hasInsufficientData,
        summary,
        totalEffortAssessedSets,
        totalRepAssessedSets,
        totalRepTargetMetSets,
      })
    : null;

  const consolidatedBestSets = summary
    ? consolidateBestSets(summary.bestSets)
    : [];
  const visibleQuestions = showAllQuestions
    ? GUIDED_QUESTIONS
    : GUIDED_QUESTIONS.slice(0, 2);

  return (
    <div className="mt-3 space-y-6 pb-4">
      {/* Hero: CoachEyes + Saved confirmation + borderless metrics */}
      <header className="flex flex-col items-center text-center">
        <CoachEyes
          ambientMotion
          expression={coachExpression}
          operationalState={
            state.status === "loading" || exchange?.pending
              ? "processing"
              : "available"
          }
          size={88}
        />
        <p className="mt-3 text-[0.75rem] font-semibold uppercase tracking-[0.12em] text-success">
          Entrenamiento guardado
        </p>
        <h1 className="mt-1.5 font-brand text-[1.625rem] font-bold leading-tight tracking-[-0.02em] text-text-primary sm:text-[1.75rem]">
          Entrenamiento completado
        </h1>
        <p className="mt-1.5 text-[0.875rem] leading-5 text-text-muted">
          {metadataLine}
        </p>

        {/* Borderless 3-column metrics directly on Obsidiana */}
        <dl
          aria-label="Resumen de la sesión"
          className="mt-6 grid w-full grid-cols-3 gap-2 border-b border-border/50 pb-6 text-center tabular-data"
        >
          <div className="min-w-0">
            <dd className="break-words font-brand text-[1.375rem] font-bold leading-tight text-text-primary sm:text-[1.5rem]">
              {duration ?? "—"}
            </dd>
            <dt className="mt-1 text-[0.8125rem] text-text-muted">Duración</dt>
          </div>

          <div className="min-w-0">
            <dd className="font-brand text-[1.375rem] font-bold leading-tight text-text-primary sm:text-[1.5rem]">
              {summary ? (
                <>
                  {summary.completedExercises}
                  <span className="text-[1.125rem] font-semibold text-text-secondary">
                    /{summary.totalExercises}
                  </span>
                </>
              ) : (
                plannedExerciseCount
              )}
            </dd>
            <dt className="mt-1 text-[0.8125rem] text-text-muted">Ejercicios</dt>
          </div>

          <div className="min-w-0">
            <dd className="font-brand text-[1.375rem] font-bold leading-tight text-text-primary sm:text-[1.5rem]">
              {summary ? summary.completedSets : registeredSetCount}
            </dd>
            <dt className="mt-1 text-[0.8125rem] text-text-muted">Series</dt>
          </div>
        </dl>
      </header>

      {/* Sección «Mi devolución» con jerarquía conversacional y sin duplicación */}
      <section aria-labelledby="post-session-analysis-title" className="space-y-3">
        <h2
          className="font-brand text-[1.0625rem] font-bold leading-6 text-text-primary"
          id="post-session-analysis-title"
        >
          Mi devolución
        </h2>

        {state.status === "loading" ? (
          <div
            aria-label="Cargando devolución del Coach"
            className="space-y-2.5"
            role="status"
          >
            <Skeleton className="h-4 w-full" rounded="sm" />
            <Skeleton className="h-4 w-5/6" rounded="sm" />
            <Skeleton className="h-4 w-2/3" rounded="sm" />
          </div>
        ) : state.status === "error" ? (
          <div className="space-y-3">
            <Alert title="No pudimos cargar el análisis del Coach" variant="error">
              Revisá tu conexión e intentá nuevamente. Tus series registradas siguen disponibles más abajo.
            </Alert>
            <Button
              onClick={() => {
                setState({ status: "loading" });
                setRequestKey((key) => key + 1);
              }}
              size="md"
              variant="secondary"
            >
              Reintentar
            </Button>
          </div>
        ) : state.status === "not-found" ? (
          <p className="text-[0.9375rem] leading-6 text-text-secondary">
            El análisis del Coach no está disponible para esta sesión, pero podés consultar tu registro completo de series más abajo.
          </p>
        ) : feedback ? (
          <div className="space-y-2.5">
            <p className="text-[0.9375rem] font-semibold leading-6 text-text-primary">
              {feedback.lead}
            </p>
            {feedback.details.map((detail) => (
              <p
                className="text-[0.9375rem] leading-6 text-text-secondary"
                key={detail}
              >
                {detail}
              </p>
            ))}
            {feedback.warning ? (
              <p className="text-[0.875rem] leading-5 text-warning/95">
                {feedback.warning}
              </p>
            ) : null}
            <p className="pt-0.5 text-[0.8125rem] leading-5 text-text-muted">
              Basado en los registros de esta sesión.
            </p>
          </div>
        ) : null}
      </section>

      {/* Bloque «Hablemos de tu entrenamiento» */}
      {summary ? (
        <section
          aria-labelledby="post-session-ask-title"
          className="rounded-container bg-surface p-4"
        >
          <div className="flex items-center gap-2.5">
            <CoachEyes
              ambientMotion={false}
              expression="neutral"
              operationalState="available"
              size={30}
            />
            <h2
              className="font-brand text-[0.9375rem] font-bold leading-5 text-text-primary"
              id="post-session-ask-title"
            >
              Hablemos de tu entrenamiento
            </h2>
          </div>

          <div className="mt-3 space-y-2">
            {visibleQuestions.map((question) => (
              <button
                className="flex min-h-11 w-full items-center justify-between gap-3 rounded-control-sm bg-surface-elevated/75 px-3.5 py-2.5 text-left text-[0.875rem] font-medium text-text-primary transition-colors duration-[var(--motion-fast)] hover:bg-surface-elevated disabled:opacity-50 focus-visible:outline-2 focus-visible:outline-focus"
                disabled={exchange?.pending}
                key={question.id}
                onClick={() => void askQuestion(question)}
                type="button"
              >
                <span className="min-w-0 truncate">{question.label}</span>
                <ArrowUpRight
                  aria-hidden="true"
                  className="shrink-0 text-text-muted"
                  size={15}
                  strokeWidth={1.85}
                />
              </button>
            ))}
          </div>

          {!showAllQuestions ? (
            <div className="mt-2.5 flex justify-center">
              <button
                className="inline-flex min-h-9 items-center rounded-control-sm px-3 text-[0.8125rem] font-medium text-text-secondary transition-colors hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
                onClick={() => setShowAllQuestions(true)}
                type="button"
              >
                Más preguntas
              </button>
            </div>
          ) : null}

          {exchange ? (
            <div className="mt-4 space-y-4 border-t border-border/50 pt-4">
              <UserMessage
                content={exchange.label}
                status={
                  exchange.pending
                    ? "sending"
                    : exchange.error
                      ? "error"
                      : "sent"
                }
              />

              {exchange.pending ? (
                <ConversationProcessing label="Revisando los registros de esta sesión..." />
              ) : exchange.error ? (
                <ConversationError
                  message="No pudimos obtener esta respuesta. Revisá tu conexión e intentá nuevamente."
                  onRetry={() =>
                    void askQuestion({
                      id: "retry",
                      label: exchange.label,
                      payload: exchange.payload,
                    })
                  }
                />
              ) : exchange.answer ? (
                <CoachMessage>
                  <p>{exchange.answer}</p>
                </CoachMessage>
              ) : null}
            </div>
          ) : null}
        </section>
      ) : null}

      {/* Detalles deportivos colapsados por defecto */}
      <section aria-labelledby="post-session-details-title" className="pt-1">
        <h2
          className="text-[0.75rem] font-semibold uppercase tracking-[0.08em] text-text-muted"
          id="post-session-details-title"
        >
          Detalle del entrenamiento
        </h2>

        <div className="mt-2 border-b border-border/50">
          {summary ? (
            <ExercisePerformanceRow
              coverageByExercise={evaluationCoverage.byExerciseSessionId}
              exercises={summary.exercises}
              notableObservations={summary.notableObservations}
            />
          ) : null}

          {summary ? <BestSetsRow bestSets={consolidatedBestSets} /> : null}

          {summary ? (
            <AdaptationsRow adaptations={summary.adaptationsApplied} />
          ) : null}

          <ExerciseLogRow
            exerciseCount={plannedExerciseCount}
            registeredSetCount={registeredSetCount}
          >
            {exerciseLog}
          </ExerciseLogRow>
        </div>
      </section>

      {/* CTA cerámico «Volver a Coach» */}
      <div className="pt-1">
        <Link
          className="inline-flex min-h-12 w-full items-center justify-center rounded-control bg-primary px-5 font-brand text-[0.9375rem] font-semibold text-primary-foreground transition-opacity hover:opacity-90 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
          href="/home"
        >
          Volver a Coach
        </Link>
      </div>
    </div>
  );
}

type ConversationalFeedback = {
  lead: string;
  details: string[];
  warning: string | null;
};

function buildConversationalFeedback({
  hasAllRepsMet,
  hasInsufficientData,
  summary,
  totalEffortAssessedSets,
  totalRepAssessedSets,
  totalRepTargetMetSets,
}: {
  hasAllRepsMet: boolean;
  hasInsufficientData: boolean;
  summary: PostSessionCoachSummaryDto;
  totalEffortAssessedSets: number;
  totalRepAssessedSets: number;
  totalRepTargetMetSets: number;
}): ConversationalFeedback {
  const details: string[] = [];
  let lead = "";
  let warning: string | null = null;

  if (hasInsufficientData) {
    lead = `Registraste ${summary.completedSets} ${summary.completedSets === 1 ? "serie" : "series"} en esta sesión, sin objetivos evaluables de repeticiones o RIR.`;
    details.push(
      "Por falta de objetivos evaluables no podemos confirmar cumplimiento ni diferencias contra lo planificado.",
    );
  } else if (hasAllRepsMet) {
    lead = `Completaste ${totalRepAssessedSets === 1 ? "la serie evaluada" : `las ${totalRepAssessedSets} series`} dentro del rango de repeticiones previsto.`;
    if (summary.excessiveEffortEvents > 0) {
      warning = `En ${summary.excessiveEffortEvents} ${summary.excessiveEffortEvents === 1 ? "serie" : "series"} entrenaste más cerca del fallo de lo planificado (RIR por debajo del objetivo).`;
    } else if (totalEffortAssessedSets === 0) {
      details.push("En esta sesión no registraste RIR evaluable para analizar el esfuerzo.");
    } else if (totalEffortAssessedSets < totalRepAssessedSets) {
      details.push(
        `Registraste el RIR en ${totalEffortAssessedSets} ${totalEffortAssessedSets === 1 ? "serie" : "series"}. En esas series no estuviste por debajo del esfuerzo objetivo.`,
      );
    } else {
      details.push("El esfuerzo registrado también se mantuvo dentro de lo planificado.");
    }
  } else if (summary.underperformanceEvents > 0) {
    lead = `De ${totalRepAssessedSets} ${totalRepAssessedSets === 1 ? "serie evaluable" : "series evaluables"}, ${totalRepTargetMetSets} estuvieron dentro del rango de repeticiones previsto.`;
    warning =
      summary.excessiveEffortEvents > 0
        ? `Quedaron ${summary.underperformanceEvents} ${summary.underperformanceEvents === 1 ? "serie" : "series"} por debajo del mínimo de repeticiones y ${summary.excessiveEffortEvents} con RIR por debajo del objetivo.`
        : `Quedaron ${summary.underperformanceEvents} ${summary.underperformanceEvents === 1 ? "serie" : "series"} por debajo del mínimo de repeticiones previsto.`;
  } else if (summary.excessiveEffortEvents > 0) {
    lead = "No hubo repeticiones por debajo del objetivo en las series evaluadas.";
    warning = `En ${summary.excessiveEffortEvents} ${summary.excessiveEffortEvents === 1 ? "serie" : "series"} entrenaste con mayor esfuerzo del previsto (RIR por debajo del objetivo).`;
  } else {
    lead = "No hubo repeticiones por debajo del objetivo en las series evaluadas.";
    details.push(
      totalEffortAssessedSets === 0
        ? "No hubo registros evaluables de RIR para analizar el esfuerzo."
        : "El esfuerzo registrado se mantuvo dentro de lo previsto.",
    );
  }

  const contextParts: string[] = [];
  if (summary.omittedExercises > 0) {
    contextParts.push(
      summary.omittedExercises === 1
        ? "quedó 1 ejercicio omitido"
        : `quedaron ${summary.omittedExercises} ejercicios omitidos`,
    );
  }
  if (summary.adaptationsApplied.length > 0) {
    contextParts.push(
      summary.adaptationsApplied.length === 1
        ? "se aplicó 1 ajuste registrado"
        : `se aplicaron ${summary.adaptationsApplied.length} ajustes registrados`,
    );
  }
  if (contextParts.length > 0) {
    details.push(`Además, ${contextParts.join(" y ")}; podés revisar el detalle abajo.`);
  }

  return { lead, details, warning };
}
