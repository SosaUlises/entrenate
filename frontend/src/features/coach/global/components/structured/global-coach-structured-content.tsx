"use client";

import type { ReactNode } from "react";
import { Chip } from "@/components/ui/chip";
import type { GlobalCoachNormalizedTurn } from "../../types/global-coach.types";
import { GlobalCoachHandoffLink } from "./global-coach-structured-card";
import {
  ExerciseProgressCard,
  GlobalCoachProposalCard,
  PostSessionSummaryCard,
  RecentHistoryCard,
  RoutineSummaryCard,
  TrainingProfileCard,
} from "./global-coach-structured-cards";

export type GlobalCoachStructuredContentProps = {
  turn: GlobalCoachNormalizedTurn;
  isLatestTurn: boolean;
  isSending: boolean;
  onSelectClarificationOption: (option: string) => void;
};

/**
 * Renders structured Coach content, active clarifications, proposal summaries (read-only in 03.C.3),
 * and allowlisted handoffs inside CoachMessage's structuredContent slot.
 */
export function GlobalCoachStructuredContent({
  turn,
  isLatestTurn,
  isSending,
  onSelectClarificationOption,
}: GlobalCoachStructuredContentProps): ReactNode {
  const blocks: ReactNode[] = [];

  // 1. Clarifications (interactive chips ONLY on the active latest turn)
  if (turn.clarification) {
    const showInteractiveOptions =
      isLatestTurn && turn.clarification.options.length > 0;
    const normalizedAnswer = (turn.answer ?? "").trim();
    const normalizedQuestion = turn.clarification.question.trim();
    const isConciseCodePrompt =
      showInteractiveOptions &&
      (turn.clarification.code === "select_routine_day" ||
        turn.clarification.code === "select_exercise");
    const showQuestion =
      !isConciseCodePrompt &&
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

  // 2. Structured Content Card (with integrated handoff when applicable)
  let handoffConsumedByCard = false;
  const sc = turn.structuredContent;

  if (sc) {
    switch (sc.kind) {
      case "training_profile":
        handoffConsumedByCard = Boolean(turn.handoff);
        blocks.push(
          <TrainingProfileCard
            content={sc}
            handoff={turn.handoff}
            key="structured-training-profile"
          />,
        );
        break;
      case "routine_summary":
        handoffConsumedByCard = Boolean(turn.handoff);
        blocks.push(
          <RoutineSummaryCard
            content={sc}
            handoff={turn.handoff}
            key="structured-routine-summary"
          />,
        );
        break;
      case "recent_history":
        handoffConsumedByCard = Boolean(turn.handoff);
        blocks.push(
          <RecentHistoryCard
            content={sc}
            handoff={turn.handoff}
            key="structured-recent-history"
          />,
        );
        break;
      case "exercise_progress":
        handoffConsumedByCard = Boolean(turn.handoff);
        blocks.push(
          <ExerciseProgressCard
            answer={turn.answer}
            content={sc}
            handoff={turn.handoff}
            key="structured-exercise-progress"
          />,
        );
        break;
      case "post_session_summary":
        handoffConsumedByCard = Boolean(turn.handoff);
        blocks.push(
          <PostSessionSummaryCard
            content={sc}
            handoff={turn.handoff}
            key="structured-post-session-summary"
          />,
        );
        break;
      case "routine_proposal":
      case "session_adaptation_proposal":
        blocks.push(
          <GlobalCoachProposalCard
            content={sc}
            key="structured-proposal"
            proposal={turn.proposal}
          />,
        );
        break;
    }
  } else if (turn.proposal) {
    // Fallback if a proposal summary exists without structuredContent
    blocks.push(
      <GlobalCoachProposalCard
        key="structured-proposal-only"
        proposal={turn.proposal}
      />,
    );
  }

  // 3. Standalone Handoff (only when not already integrated inside a structured card)
  if (turn.handoff && !handoffConsumedByCard) {
    blocks.push(
      <GlobalCoachHandoffLink
        handoff={turn.handoff}
        key="handoff-standalone"
        variant="standalone"
      />,
    );
  }

  if (blocks.length === 0) return null;
  return <div className="flex flex-col gap-3">{blocks}</div>;
}
