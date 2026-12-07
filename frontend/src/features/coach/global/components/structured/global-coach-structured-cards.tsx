"use client";

import { AlertTriangle, ArrowRight, ChevronDown, ChevronUp } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { buttonClassName } from "@/components/ui/button";
import { CoachResponseMarkdown } from "@/features/coach/components/coach-response-markdown";
import { cn } from "@/lib/class-names";
import type {
  GlobalCoachHandoff,
  GlobalCoachProposalSummary,
  GlobalCoachStructuredContent,
  GlobalCoachStructuredMetric,
} from "../../types/global-coach.types";
import {
  formatCompactProposalWarning,
  formatRoutineProposalMetricLabel,
  isSummaryAdaptationWithoutChanges,
} from "../../utils/global-coach-proposal-validation";
import {
  areAdaptationDurationsEqual,
  deduplicateHighlights,
  formatProgressMetricLabel,
  formatTrainingProfileView,
  getEvidenceLevelPresentation,
  getProposalStatusPresentation,
  parseRecentHistoryHighlight,
  parseRoutineDayHighlight,
  type ProposalStatusTone,
} from "../../utils/global-coach-structured";
import {
  GlobalCoachHandoffLink,
  GlobalCoachStructuredCard,
  StructuredMetricsGrid,
  type StructuredCardEyebrowTone,
} from "./global-coach-structured-card";

const STATUS_BADGE_CLASSES: Record<ProposalStatusTone, string> = {
  thermal: "border-thermal-accent/40 bg-thermal-accent/12 text-thermal-accent",
  neutral: "border-border-strong bg-surface-active/60 text-text-secondary",
  success: "border-success/40 bg-success/12 text-success",
  warning: "border-warning/40 bg-warning/12 text-warning",
};

const STATUS_TO_EYEBROW: Record<ProposalStatusTone, StructuredCardEyebrowTone> = {
  thermal: "thermal",
  neutral: "muted",
  success: "success",
  warning: "warning",
};

export function TrainingProfileCard({
  content,
  handoff,
}: {
  content: GlobalCoachStructuredContent;
  handoff?: GlobalCoachHandoff | null;
}) {
  const view = formatTrainingProfileView(content.metrics, content.title);

  return (
    <GlobalCoachStructuredCard
      eyebrow="Tu perfil"
      footer={
        handoff ? <GlobalCoachHandoffLink handoff={handoff} variant="footer" /> : undefined
      }
      subtitle={content.subtitle}
      title={view.title}
    >
      <div className="space-y-3">
        {view.primaryMetrics.length > 0 ? (
          <StructuredMetricsGrid columns={2} metrics={view.primaryMetrics} />
        ) : null}

        {view.equipmentLabel ? (
          <p className="border-t border-border/60 pt-2.5 text-sm leading-5 text-text-secondary">
            {view.equipmentLabel}
          </p>
        ) : null}
      </div>
    </GlobalCoachStructuredCard>
  );
}

export function RoutineSummaryCard({
  content,
  handoff,
}: {
  content: GlobalCoachStructuredContent;
  handoff?: GlobalCoachHandoff | null;
}) {
  const [expanded, setExpanded] = useState(false);
  const isScheduleVariant = /^planificaci[oó]n/i.test(content.title.trim());
  const highlights = deduplicateHighlights(content.highlights, content.subtitle);
  const initialVisibleCount = 4;
  const canExpand = highlights.length > initialVisibleCount;
  const visibleItems = expanded
    ? highlights
    : highlights.slice(0, initialVisibleCount);
  const remaining = highlights.length - initialVisibleCount;

  return (
    <GlobalCoachStructuredCard
      eyebrow={isScheduleVariant ? "Tu planificación" : "Tu rutina"}
      footer={
        handoff ? <GlobalCoachHandoffLink handoff={handoff} variant="footer" /> : undefined
      }
      subtitle={content.subtitle}
      title={content.title}
    >
      {visibleItems.length > 0 ? (
        <div className="space-y-1">
          <ul className="divide-y divide-border/60">
            {visibleItems.map((item, idx) => {
              const parsed = parseRoutineDayHighlight(item);
              if (!parsed) {
                return (
                  <li
                    className="py-2 text-sm leading-5 text-text-primary first:pt-0 last:pb-0 break-words"
                    key={`${idx}-${item}`}
                  >
                    {item}
                  </li>
                );
              }

              return (
                <li
                  className="flex items-baseline justify-between gap-3 py-2 first:pt-0 last:pb-0"
                  key={`${idx}-${item}`}
                >
                  <div className="flex min-w-0 flex-1 items-baseline gap-2.5">
                    <span className="w-5 shrink-0 font-brand text-[0.75rem] font-semibold text-text-muted tabular-data">
                      {parsed.ordinal}
                    </span>
                    <span className="min-w-0 break-words text-sm font-medium leading-5 text-text-primary">
                      {parsed.name}
                    </span>
                  </div>
                  <span className="shrink-0 text-[0.75rem] font-medium text-text-muted tabular-data">
                    {parsed.exercisesLabel}
                  </span>
                </li>
              );
            })}
          </ul>

          {canExpand ? (
            <button
              aria-expanded={expanded}
              className="inline-flex min-h-11 items-center gap-1.5 rounded-control-sm text-[0.8125rem] font-semibold text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
              onClick={() => setExpanded((prev) => !prev)}
              type="button"
            >
              {expanded ? (
                <>
                  <ChevronUp aria-hidden="true" size={16} />
                  <span>Mostrar menos días</span>
                </>
              ) : (
                <>
                  <ChevronDown aria-hidden="true" size={16} />
                  <span>{`Ver más días (${remaining})`}</span>
                </>
              )}
            </button>
          ) : null}
        </div>
      ) : null}
    </GlobalCoachStructuredCard>
  );
}

export function RecentHistoryCard({
  content,
  handoff,
}: {
  content: GlobalCoachStructuredContent;
  handoff?: GlobalCoachHandoff | null;
}) {
  const highlights = deduplicateHighlights(content.highlights, content.subtitle);
  const displayTitle = /^historial\s+reciente$/i.test(content.title.trim())
    ? highlights.length === 1
      ? "Tu último entrenamiento"
      : "Tus últimos entrenamientos"
    : content.title;

  const displaySubtitle =
    content.subtitle && /ventana|m[aá]x\.?\s*\d/i.test(content.subtitle)
      ? "Entrenamientos recientes"
      : content.subtitle;

  return (
    <GlobalCoachStructuredCard
      eyebrow="Actividad reciente"
      footer={
        handoff ? <GlobalCoachHandoffLink handoff={handoff} variant="footer" /> : undefined
      }
      subtitle={displaySubtitle}
      title={displayTitle}
    >
      {highlights.length > 0 ? (
        <ul className="divide-y divide-border/60">
          {highlights.map((item, idx) => {
            const parsed = parseRecentHistoryHighlight(item);
            if (!parsed) {
              return (
                <li
                  className="py-2 text-sm leading-5 text-text-primary first:pt-0 last:pb-0 break-words"
                  key={`${idx}-${item}`}
                >
                  {item}
                </li>
              );
            }

            const isNoSets = parsed.setsLabel === "Sin series registradas";

            return (
              <li
                className="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-0.5 py-2.5 first:pt-0 last:pb-0"
                key={`${idx}-${item}`}
              >
                <div className="min-w-0 flex-1">
                  <p className="break-words text-sm font-medium leading-5 text-text-primary">
                    {parsed.name}
                  </p>
                  <p className="mt-0.5 text-[0.75rem] font-medium leading-4 text-text-muted tabular-data">
                    {parsed.date}
                  </p>
                </div>
                {parsed.setsLabel ? (
                  <span
                    className={cn(
                      "shrink-0 text-[0.75rem] font-medium tabular-data",
                      isNoSets ? "text-text-muted" : "text-text-secondary",
                    )}
                  >
                    {parsed.setsLabel}
                  </span>
                ) : null}
              </li>
            );
          })}
        </ul>
      ) : null}
    </GlobalCoachStructuredCard>
  );
}

export function ExerciseProgressCard({
  content,
  answer,
  handoff,
}: {
  content: GlobalCoachStructuredContent;
  answer?: string | null;
  handoff?: GlobalCoachHandoff | null;
}) {
  const [detailsOpen, setDetailsOpen] = useState(false);

  const rawMetrics = content.metrics ?? [];
  const evidenceMetric = rawMetrics.find((m) => /^evidencia$/i.test(m.label.trim()));
  const countMetrics: GlobalCoachStructuredMetric[] = rawMetrics
    .filter((m) => m !== evidenceMetric)
    .map((m) => ({
      label: formatProgressMetricLabel(m.label, m.value),
      value: m.value,
    }));
  const evidence = getEvidenceLevelPresentation(evidenceMetric?.value);

  const guidanceItems = deduplicateHighlights(
    content.highlights,
    content.subtitle,
    answer,
  );

  return (
    <GlobalCoachStructuredCard
      eyebrow="Tu progreso"
      footer={
        handoff ? <GlobalCoachHandoffLink handoff={handoff} variant="footer" /> : undefined
      }
      subtitle={content.subtitle}
      title={content.title}
    >
      <div className="space-y-3.5">
        {countMetrics.length > 0 ? (
          <StructuredMetricsGrid columns={2} metrics={countMetrics} />
        ) : null}

        {evidence ? (
          <div className="border-t border-border/60 pt-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <p className="text-sm font-medium leading-5 text-text-primary">
                {evidence.headline}
              </p>
              <span className="shrink-0 rounded-full border border-border-strong bg-surface-active/60 px-2.5 py-0.5 text-[0.75rem] font-semibold text-text-secondary">
                {evidence.label}
              </span>
            </div>
            <p className="mt-1 text-[0.8125rem] leading-5 text-text-muted">
              {evidence.explanation}
            </p>
          </div>
        ) : null}

        {guidanceItems.length > 0 ? (
          <div className="border-t border-border/60 pt-1.5">
            <button
              aria-expanded={detailsOpen}
              className="flex min-h-11 w-full items-center justify-between gap-2 rounded-control-sm text-left text-sm font-semibold text-text-primary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:text-thermal-accent focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
              onClick={() => setDetailsOpen((prev) => !prev)}
              type="button"
            >
              <span>Cómo seguir</span>
              {detailsOpen ? (
                <ChevronUp aria-hidden="true" size={16} />
              ) : (
                <ChevronDown aria-hidden="true" size={16} />
              )}
            </button>

            {detailsOpen ? (
              <ul className="mt-1.5 space-y-2 text-sm leading-5 text-text-secondary">
                {guidanceItems.map((item, idx) => (
                  <li className="break-words" key={`${idx}-${item}`}>
                    {item}
                  </li>
                ))}
              </ul>
            ) : null}
          </div>
        ) : null}
      </div>
    </GlobalCoachStructuredCard>
  );
}

export function PostSessionSummaryCard({
  content,
  handoff,
}: {
  content: GlobalCoachStructuredContent;
  handoff?: GlobalCoachHandoff | null;
}) {
  const rawMetrics = content.metrics ?? [];
  const preferredOrder = ["duración", "ejercicios", "series"];
  const orderedMetrics: GlobalCoachStructuredMetric[] = [...rawMetrics].sort((a, b) => {
    const idxA = preferredOrder.indexOf(a.label.trim().toLowerCase());
    const idxB = preferredOrder.indexOf(b.label.trim().toLowerCase());
    const rankA = idxA === -1 ? 99 : idxA;
    const rankB = idxB === -1 ? 99 : idxB;
    return rankA - rankB;
  });

  return (
    <GlobalCoachStructuredCard
      eyebrow="Último entrenamiento"
      footer={
        handoff ? <GlobalCoachHandoffLink handoff={handoff} variant="footer" /> : undefined
      }
      subtitle={content.subtitle}
      title={content.title}
    >
      {orderedMetrics.length > 0 ? (
        <StructuredMetricsGrid
          columns={orderedMetrics.length === 3 ? 3 : 2}
          metrics={orderedMetrics}
        />
      ) : null}
    </GlobalCoachStructuredCard>
  );
}

export function GlobalCoachProposalCard({
  content,
  proposal,
}: {
  content?: GlobalCoachStructuredContent | null;
  proposal?: GlobalCoachProposalSummary | null;
}) {
  const [detailsOpen, setDetailsOpen] = useState(false);

  const isRoutine =
    content?.kind === "routine_proposal" ||
    proposal?.type === "PlanificacionRutina";

  const statusInfo = getProposalStatusPresentation(proposal?.status);
  const title =
    proposal?.title ??
    content?.title ??
    (isRoutine ? "Propuesta de rutina" : "Adaptación propuesta");
  const rawMetrics =
    proposal && proposal.metrics.length > 0
      ? proposal.metrics
      : (content?.metrics ?? []);
  const highlights = deduplicateHighlights(
    proposal && proposal.highlights.length > 0
      ? proposal.highlights
      : content?.highlights,
    content?.subtitle,
    proposal?.subtitle,
  );
  const warnings = deduplicateHighlights(proposal?.warnings).map(
    formatCompactProposalWarning,
  );

  const isNoChangesAdaptation =
    !isRoutine && isSummaryAdaptationWithoutChanges(proposal, rawMetrics);

  const displayMetrics: GlobalCoachStructuredMetric[] = isRoutine
    ? rawMetrics.map((m) => ({
        label: formatRoutineProposalMetricLabel(m.label),
        value: m.value,
      }))
    : isNoChangesAdaptation
      ? rawMetrics
          .filter((m) => !/original|cambios/i.test(m.label.trim()))
          .map((m) =>
            /adaptad/i.test(m.label.trim())
              ? { label: "Duración estimada", value: m.value }
              : m,
          )
      : rawMetrics;

  const equalAdaptationDurations =
    !isRoutine && !isNoChangesAdaptation && areAdaptationDurationsEqual(rawMetrics);

  const displayTitle = isNoChangesAdaptation
    ? title.replace(/^Adaptaci[oó]n propuesta\s*·\s*/i, "").trim() || title
    : title;

  const eyebrowLabel = isRoutine
    ? "Propuesta de rutina"
    : isNoChangesAdaptation
      ? "Entrenamiento sin cambios"
      : "Adaptación propuesta";

  const isPending = proposal?.status === "PendienteConfirmacion";
  const hasProposalIds = Boolean(
    proposal?.proposalId && proposal?.conversationId,
  );
  const reviewHref = hasProposalIds
    ? `/coach/c/${proposal!.conversationId}/proposals/${proposal!.proposalId}`
    : null;
  const reviewLabel = isPending
    ? isRoutine
      ? "Revisar rutina"
      : isNoChangesAdaptation
        ? "Revisar entrenamiento"
        : "Revisar adaptación"
    : "Ver detalle de la propuesta";

  // When a full review screen is accessible via reviewHref, omit the redundant
  // inline detail accordion inside the chat card.
  const showFallbackHighlights = !reviewHref && highlights.length > 0;

  return (
    <GlobalCoachStructuredCard
      badge={
        <span
          className={cn(
            "inline-flex items-center rounded-full border px-2.5 py-0.5 text-[0.75rem] font-semibold leading-4",
            STATUS_BADGE_CLASSES[statusInfo.tone],
          )}
        >
          {statusInfo.label}
        </span>
      }
      eyebrow={eyebrowLabel}
      eyebrowTone={STATUS_TO_EYEBROW[statusInfo.tone]}
      footer={
        reviewHref ? (
          isPending ? (
            <div className="space-y-2 pt-2">
              <Link
                className={buttonClassName({
                  fullWidth: true,
                  size: "md",
                  variant: "primary",
                })}
                href={reviewHref}
              >
                <span>{reviewLabel}</span>
                <ArrowRight aria-hidden="true" size={17} strokeWidth={2} />
              </Link>
              <p className="text-center text-[0.75rem] leading-4 text-text-muted">
                {isRoutine
                  ? "Todavía no se realizaron cambios."
                  : "Todavía no se inició la sesión."}
              </p>
            </div>
          ) : (
            <Link
              className="inline-flex min-h-11 items-center gap-1.5 rounded-control-sm text-sm font-semibold text-text-primary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:text-thermal-accent focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
              href={reviewHref}
            >
              <span>{reviewLabel}</span>
              <ArrowRight aria-hidden="true" size={16} strokeWidth={2} />
            </Link>
          )
        ) : undefined
      }
      subtitle={
        isNoChangesAdaptation && isPending
          ? "Tu entrenamiento original no necesita modificaciones."
          : statusInfo.description
      }
      title={displayTitle}
    >
      <div className="space-y-3.5">
        {displayMetrics.length > 0 ? (
          <StructuredMetricsGrid columns={2} metrics={displayMetrics} />
        ) : null}

        {equalAdaptationDurations ? (
          <p className="text-[0.8125rem] leading-5 text-text-muted">
            La duración estimada coincide con la original; tu rutina base no se modifica.
          </p>
        ) : !isRoutine && !isNoChangesAdaptation ? (
          <p className="text-[0.8125rem] leading-5 text-text-muted">
            La duración es estimada y tu rutina original no se modifica.
          </p>
        ) : null}

        {proposal && !proposal.isFeasible ? (
          <div className="flex items-start gap-2 border-t border-warning/30 pt-3 text-[0.8125rem] leading-5 text-text-primary">
            <AlertTriangle
              aria-hidden="true"
              className="mt-0.5 shrink-0 text-warning"
              size={15}
            />
            <span>
              Esta propuesta no resultó viable con las restricciones actuales y no
              puede confirmarse.
            </span>
          </div>
        ) : null}

        {warnings.length > 0 ? (
          <div className="space-y-1.5 border-t border-border/60 pt-3">
            {warnings.length === 1 && /^\d+\s+observaci[oó]n(es)? para revisar$/i.test(warnings[0]) ? (
              <p className="inline-flex items-center gap-1.5 text-[0.8125rem] font-medium text-warning">
                <AlertTriangle aria-hidden="true" size={14} />
                <span>{warnings[0]}</span>
              </p>
            ) : (
              <>
                <p className="inline-flex items-center gap-1.5 text-[0.75rem] font-semibold text-warning">
                  <AlertTriangle aria-hidden="true" size={14} />
                  Observaciones a tener en cuenta
                </p>
                <ul className="space-y-1 text-[0.8125rem] leading-5 text-text-secondary">
                  {warnings.map((warning, idx) => (
                    <li className="break-words" key={`${idx}-${warning}`}>
                      <CoachResponseMarkdown content={warning} />
                    </li>
                  ))}
                </ul>
              </>
            )}
          </div>
        ) : null}

        {showFallbackHighlights ? (
          <div className="border-t border-border/60 pt-1.5">
            <button
              aria-expanded={detailsOpen}
              className="flex min-h-11 w-full items-center justify-between gap-2 rounded-control-sm text-left text-sm font-semibold text-text-primary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:text-thermal-accent focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
              onClick={() => setDetailsOpen((prev) => !prev)}
              type="button"
            >
              <span>
                {detailsOpen
                  ? "Ocultar detalle de la propuesta"
                  : `Ver detalle de la propuesta (${highlights.length})`}
              </span>
              {detailsOpen ? (
                <ChevronUp aria-hidden="true" size={16} />
              ) : (
                <ChevronDown aria-hidden="true" size={16} />
              )}
            </button>

            {detailsOpen ? (
              <ul className="mt-1.5 divide-y divide-border/60">
                {highlights.map((item, idx) => {
                  const parsedDay = isRoutine ? parseRoutineDayHighlight(item) : null;
                  if (parsedDay) {
                    return (
                      <li
                        className="flex items-baseline justify-between gap-3 py-2 first:pt-0 last:pb-0"
                        key={`${idx}-${item}`}
                      >
                        <div className="flex min-w-0 flex-1 items-baseline gap-2.5">
                          <span className="w-5 shrink-0 font-brand text-[0.75rem] font-semibold text-text-muted tabular-data">
                            {parsedDay.ordinal}
                          </span>
                          <span className="min-w-0 break-words text-sm font-medium leading-5 text-text-primary">
                            {parsedDay.name}
                          </span>
                        </div>
                        <span className="shrink-0 text-[0.75rem] font-medium text-text-muted tabular-data">
                          {parsedDay.exercisesLabel}
                        </span>
                      </li>
                    );
                  }

                  return (
                    <li
                      className="py-2 text-sm leading-5 text-text-secondary first:pt-0 last:pb-0 break-words"
                      key={`${idx}-${item}`}
                    >
                      {item}
                    </li>
                  );
                })}
              </ul>
            ) : null}
          </div>
        ) : null}
      </div>
    </GlobalCoachStructuredCard>
  );
}
