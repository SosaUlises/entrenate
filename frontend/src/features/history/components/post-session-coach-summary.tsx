"use client";

import { AlertTriangle, CheckCircle2, Info } from "lucide-react";
import { type ReactNode, useEffect, useMemo, useRef, useState } from "react";
import {
  CoachMessage,
  ConversationError,
  ConversationProcessing,
  UserMessage,
} from "@/components/conversation";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Chip } from "@/components/ui/chip";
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
    id: "overall",
    label: "¿Cómo me fue?",
    payload: "¿Cómo me fue hoy?",
  },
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

  const summaryObservation = buildSummaryObservation(state);
  const conclusionParagraphs = summary
    ? buildConclusionParagraphs({
        hasAllRepsMet,
        hasInsufficientData,
        summary,
        totalEffortAssessedSets,
        totalRepAssessedSets,
        totalRepTargetMetSets,
      })
    : [];

  const consolidatedBestSets = summary
    ? consolidateBestSets(summary.bestSets)
    : [];
  const visibleQuestions = showAllQuestions
    ? GUIDED_QUESTIONS
    : GUIDED_QUESTIONS.slice(0, 3);

  return (
    <div className="mt-4 space-y-8 pb-4">
      {/* NIVEL 1 — ENTENDER */}
      <header className="flex flex-col items-center text-center">
        <CoachEyes
          ambientMotion
          expression={coachExpression}
          operationalState={
            state.status === "loading" || exchange?.pending
              ? "processing"
              : "available"
          }
          size={112}
        />
        <h1 className="mt-2 font-brand text-[1.75rem] font-bold leading-[1.15] tracking-[-0.02em] text-text-primary sm:text-[2rem]">
          Entrenamiento completado.
        </h1>
        <p className="mt-1.5 text-[0.875rem] font-medium leading-5 text-text-secondary">
          {metadataLine}
        </p>
      </header>

      {/* Tarjeta única de resumen deportivo protagonista (Grafito, radio 20 px) */}
      <section
        aria-label="Resumen de la sesión"
        className="rounded-container border border-border bg-surface-elevated p-4 sm:p-5"
      >
        <dl className="grid grid-cols-3 gap-3">
          <div className="min-w-0">
            <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
              Duración
            </dt>
            <dd className="mt-1 break-words font-brand text-[1.375rem] font-bold leading-tight text-text-primary tabular-data sm:text-[1.625rem]">
              {duration ?? "—"}
            </dd>
          </div>

          <div className="min-w-0">
            <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
              Ejercicios
            </dt>
            <dd className="mt-1 font-brand text-[1.375rem] font-bold leading-tight text-text-primary tabular-data sm:text-[1.625rem]">
              {summary ? (
                <>
                  {summary.completedExercises}
                  <span className="text-base font-semibold text-text-muted sm:text-lg">
                    /{summary.totalExercises}
                  </span>
                </>
              ) : (
                plannedExerciseCount
              )}
            </dd>
          </div>

          <div className="min-w-0">
            <dt className="text-[0.8125rem] font-medium leading-5 text-text-muted">
              Series
            </dt>
            <dd className="mt-1 font-brand text-[1.375rem] font-bold leading-tight text-text-primary tabular-data sm:text-[1.625rem]">
              {summary ? summary.completedSets : registeredSetCount}
            </dd>
          </div>
        </dl>

        <p className="mt-3.5 border-t border-border/60 pt-3 text-[0.875rem] leading-5 text-text-secondary">
          {summaryObservation}
        </p>
      </section>

      {/* Conclusión abierta del Coach directamente sobre Obsidiana (sin tarjeta envolvente) */}
      <section aria-labelledby="post-session-analysis-title" className="space-y-3.5">
        <h2
          className="font-brand text-[1.125rem] font-semibold leading-6 text-text-primary"
          id="post-session-analysis-title"
        >
          Mi análisis de tu sesión
        </h2>

        {state.status === "loading" ? (
          <div
            aria-label="Cargando análisis del Coach"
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
          <p className="text-base font-normal leading-[1.6] text-text-secondary">
            El análisis del Coach no está disponible para esta sesión, pero podés consultar tu registro completo de series más abajo.
          </p>
        ) : summary ? (
          <>
            <div className="space-y-2.5 text-base font-normal leading-[1.6] text-text-primary/95">
              {conclusionParagraphs.map((paragraph) => (
                <p key={paragraph}>{paragraph}</p>
              ))}
            </div>

            {/* Indicadores compactos inline (sin tarjetas individuales) */}
            {hasInsufficientData ? (
              <p className="flex items-start gap-2 pt-0.5 text-[0.875rem] leading-5 text-text-muted">
                <Info
                  aria-hidden="true"
                  className="mt-0.5 shrink-0 text-text-muted"
                  size={16}
                />
                <span>Sin series evaluables contra objetivos de repeticiones o RIR</span>
              </p>
            ) : (
              <div className="space-y-1.5 pt-0.5">
                <ul className="space-y-1.5 text-[0.875rem] leading-5 tabular-data">
                  {totalRepAssessedSets > 0 ? (
                    <li className="flex items-start gap-2 text-text-secondary">
                      <CheckCircle2
                        aria-hidden="true"
                        className="mt-0.5 shrink-0 text-success"
                        size={16}
                      />
                      <span>
                        Repeticiones dentro del objetivo: {totalRepTargetMetSets} de{" "}
                        {totalRepAssessedSets}{" "}
                        {totalRepAssessedSets === 1 ? "serie" : "series"}
                      </span>
                    </li>
                  ) : null}

                  {summary.underperformanceEvents > 0 ? (
                    <li className="flex items-start gap-2 text-text-secondary">
                      <AlertTriangle
                        aria-hidden="true"
                        className="mt-0.5 shrink-0 text-warning"
                        size={16}
                      />
                      <span>
                        Repeticiones por debajo del objetivo en{" "}
                        {summary.underperformanceEvents}{" "}
                        {summary.underperformanceEvents === 1 ? "serie" : "series"}
                      </span>
                    </li>
                  ) : null}

                  {summary.excessiveEffortEvents > 0 ? (
                    <li className="flex items-start gap-2 text-text-secondary">
                      <AlertTriangle
                        aria-hidden="true"
                        className="mt-0.5 shrink-0 text-warning"
                        size={16}
                      />
                      <span>
                        Mayor esfuerzo del previsto en{" "}
                        {summary.excessiveEffortEvents}{" "}
                        {summary.excessiveEffortEvents === 1 ? "serie" : "series"}{" "}
                        (RIR por debajo del objetivo)
                      </span>
                    </li>
                  ) : totalEffortAssessedSets === 0 && totalRepAssessedSets > 0 ? (
                    <li className="flex items-start gap-2 text-text-muted">
                      <Info
                        aria-hidden="true"
                        className="mt-0.5 shrink-0 text-text-muted"
                        size={16}
                      />
                      <span>Esfuerzo no registrado o sin objetivo RIR evaluable</span>
                    </li>
                  ) : totalEffortAssessedSets > 0 &&
                    totalEffortAssessedSets < totalRepAssessedSets ? (
                    <li className="flex items-start gap-2 text-text-muted">
                      <Info
                        aria-hidden="true"
                        className="mt-0.5 shrink-0 text-text-muted"
                        size={16}
                      />
                      <span>
                        Esfuerzo evaluable en {totalEffortAssessedSets} de{" "}
                        {totalRepAssessedSets} series
                      </span>
                    </li>
                  ) : null}
                </ul>

                {summary.underperformanceEvents > 0 &&
                summary.excessiveEffortEvents > 0 ? (
                  <p className="text-[0.75rem] leading-4 text-text-muted">
                    Una misma serie puede registrar ambos criterios.
                  </p>
                ) : null}
              </div>
            )}
          </>
        ) : null}
      </section>

      {/* NIVEL 2 — CONSULTAR (solo con resumen disponible; sin input libre ni voz) */}
      {summary ? (
        <section aria-labelledby="post-session-ask-title" className="space-y-3.5">
          <h2
            className="font-brand text-[1.125rem] font-semibold leading-6 text-text-primary"
            id="post-session-ask-title"
          >
            ¿Qué querés revisar?
          </h2>

          <div className="flex flex-wrap gap-2">
            {visibleQuestions.map((question) => (
              <Chip
                disabled={exchange?.pending}
                key={question.id}
                onClick={() => void askQuestion(question)}
                variant="suggestion"
              >
                {question.label}
              </Chip>
            ))}
            {!showAllQuestions ? (
              <button
                className="inline-flex min-h-11 items-center rounded-full px-3 text-sm font-semibold text-text-secondary transition-colors hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-focus"
                onClick={() => setShowAllQuestions(true)}
                type="button"
              >
                Más preguntas
              </button>
            ) : null}
          </div>

          {exchange ? (
            <div className="space-y-5 pt-2">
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

          <p className="text-[0.8125rem] leading-5 text-text-muted">
            Análisis basado exclusivamente en esta sesión.
          </p>
        </section>
      ) : null}

      {/* NIVEL 3 — INVESTIGAR (todas las secciones cerradas inicialmente) */}
      <section aria-labelledby="post-session-details-title" className="space-y-3">
        <h2
          className="font-brand text-[1.125rem] font-semibold leading-6 text-text-primary"
          id="post-session-details-title"
        >
          Detalle del entrenamiento
        </h2>

        <div className="space-y-2.5">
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
    </div>
  );
}

function buildSummaryObservation(state: SummaryState): string {
  if (state.status === "loading") {
    return "Revisando los registros de esta sesión...";
  }
  if (state.status !== "ready") {
    return "Mostrando los datos registrados de esta sesión.";
  }

  const { summary } = state;
  if (
    summary.totalExercises > 0 &&
    summary.completedExercises === summary.totalExercises &&
    summary.omittedExercises === 0
  ) {
    return "Completaste todos los ejercicios previstos.";
  }
  if (summary.omittedExercises > 0) {
    return summary.omittedExercises === 1
      ? "Quedó 1 ejercicio omitido en esta sesión."
      : `Quedaron ${summary.omittedExercises} ejercicios omitidos en esta sesión.`;
  }
  if (summary.totalExercises > 0 && summary.completedExercises < summary.totalExercises) {
    return `Completaste ${summary.completedExercises} de ${summary.totalExercises} ejercicios con todas sus series planificadas.`;
  }
  return "Resumen basado en los registros completados de esta sesión.";
}

function buildConclusionParagraphs({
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
}): string[] {
  const paragraphs: string[] = [];

  if (hasInsufficientData) {
    paragraphs.push(
      `Registraste ${summary.completedSets} ${summary.completedSets === 1 ? "serie" : "series"} en esta sesión, pero ninguna tiene objetivos evaluables de repeticiones o RIR. No podemos afirmar cumplimiento ni diferencias contra lo planificado.`,
    );
  } else if (hasAllRepsMet) {
    if (summary.excessiveEffortEvents > 0) {
      paragraphs.push(
        `Completaste todas las series dentro del rango de repeticiones previsto. En ${summary.excessiveEffortEvents} ${summary.excessiveEffortEvents === 1 ? "serie" : "series"} entrenaste más cerca del fallo de lo planificado (RIR por debajo del objetivo), lo que indica mayor esfuerzo y no necesariamente bajo rendimiento.`,
      );
    } else if (totalEffortAssessedSets === 0) {
      paragraphs.push(
        "Completaste todas las series dentro del rango de repeticiones previsto. En esta sesión no hubo registros evaluables de RIR para analizar el esfuerzo.",
      );
    } else if (totalEffortAssessedSets < totalRepAssessedSets) {
      paragraphs.push(
        `Completaste todas las series dentro del rango de repeticiones previsto. El esfuerzo se evaluó en ${totalEffortAssessedSets} de ${totalRepAssessedSets} series, sin RIR por debajo del objetivo.`,
      );
    } else {
      paragraphs.push(
        "Completaste todas las series dentro del rango de repeticiones previsto y dentro del esfuerzo planificado.",
      );
    }
  } else if (summary.underperformanceEvents === 0 && summary.excessiveEffortEvents > 0) {
    paragraphs.push(
      `No hubo repeticiones por debajo del objetivo. En ${summary.excessiveEffortEvents} ${summary.excessiveEffortEvents === 1 ? "serie" : "series"} entrenaste más cerca del fallo de lo planificado (RIR por debajo del objetivo), lo que indica mayor esfuerzo y no necesariamente bajo rendimiento.`,
    );
  } else if (summary.underperformanceEvents > 0) {
    const repSentence = `De las ${totalRepAssessedSets} ${totalRepAssessedSets === 1 ? "serie evaluable" : "series evaluables"} para repeticiones, ${totalRepTargetMetSets} estuvieron dentro del objetivo y ${summary.underperformanceEvents} quedaron por debajo del mínimo previsto.`;
    const effortSentence =
      summary.excessiveEffortEvents > 0
        ? ` Además, en ${summary.excessiveEffortEvents} ${summary.excessiveEffortEvents === 1 ? "serie" : "series"} entrenaste con mayor esfuerzo del previsto (RIR por debajo del objetivo).`
        : "";
    paragraphs.push(`${repSentence}${effortSentence}`);
  } else {
    paragraphs.push(
      totalEffortAssessedSets === 0
        ? "No hubo repeticiones por debajo del objetivo en las series evaluadas. En esta sesión no hubo registros evaluables de RIR para analizar el esfuerzo."
        : "No hubo repeticiones por debajo del objetivo ni registros con RIR por debajo de lo previsto en las series evaluadas.",
    );
  }

  const contextParts: string[] = [];
  if (summary.adaptationsApplied.length > 0) {
    contextParts.push(
      summary.adaptationsApplied.length === 1
        ? "se aplicó 1 ajuste registrado"
        : `se aplicaron ${summary.adaptationsApplied.length} ajustes registrados`,
    );
  }
  if (summary.omittedExercises > 0) {
    contextParts.push(
      summary.omittedExercises === 1
        ? "quedó 1 ejercicio omitido"
        : `quedaron ${summary.omittedExercises} ejercicios omitidos`,
    );
  }

  if (contextParts.length > 0) {
    const joined = contextParts.join(" y ");
    paragraphs.push(
      `Además, ${joined} en esta sesión; podés revisar el detalle más abajo.`,
    );
  }

  return paragraphs;
}
