import type { SessionAdaptationProposalResponse } from "../../types/adaptive-training.types";
import type { RoutinePlannerProposalResponse } from "../../types/routine-planner.types";

export const GLOBAL_COACH_MAX_MESSAGE_CHARS = 500;
export const GLOBAL_COACH_SUPPORTED_SCHEMA_VERSION = 1;

/** Matches backend EstadoTurnoConversacionalCoach numeric enum. */
export type GlobalCoachTurnStatus = 1 | 2 | 3;

export const GLOBAL_COACH_TURN_STATUS = {
  Procesando: 1 as GlobalCoachTurnStatus,
  Completado: 2 as GlobalCoachTurnStatus,
  Fallido: 3 as GlobalCoachTurnStatus,
} as const;

export const GLOBAL_COACH_STRUCTURED_KINDS = [
  "training_profile",
  "routine_summary",
  "recent_history",
  "exercise_progress",
  "post_session_summary",
  "routine_proposal",
  "session_adaptation_proposal",
] as const;

export type GlobalCoachStructuredContentKind =
  (typeof GLOBAL_COACH_STRUCTURED_KINDS)[number];

export const GLOBAL_COACH_PROPOSAL_TYPES = [
  "PlanificacionRutina",
  "AdaptacionSesion",
] as const;

export type GlobalCoachProposalType =
  (typeof GLOBAL_COACH_PROPOSAL_TYPES)[number];

export const GLOBAL_COACH_PROPOSAL_STATUSES = [
  "PendienteConfirmacion",
  "Confirmando",
  "Ejecutada",
  "Cancelada",
  "Reemplazada",
  "Desactualizada",
  "Expirada",
  "ResultadoIncierto",
] as const;

export type GlobalCoachProposalStatus =
  (typeof GLOBAL_COACH_PROPOSAL_STATUSES)[number];

export const GLOBAL_COACH_CLARIFICATION_CODES = [
  "select_exercise",
  "select_routine_day",
  "confirm_routine_with_current_profile",
  "invalid_minutes",
  "explicit_confirmation_required",
  "clarify_intent",
] as const;

export type GlobalCoachClarificationCode =
  (typeof GLOBAL_COACH_CLARIFICATION_CODES)[number];

export type GlobalCoachStructuredConstraints = {
  availableMinutes?: number | null;
  effortPreference?: string | null;
  limitedEquipmentMentioned?: boolean | null;
  equipmentMode?: string | null;
  equipmentNames?: string[] | null;
  excludedExerciseNames?: string[] | null;
};

export type GlobalCoachStructuredState = {
  schemaVersion: number;
  activeIntent?: string | null;
  selectedExerciseId?: string | null;
  selectedRoutineId?: string | null;
  selectedRoutineDayId?: string | null;
  referencedSessionId?: string | null;
  pendingClarificationCode?: string | null;
  userConstraints?: GlobalCoachStructuredConstraints | null;
  activeProposalId?: string | null;
  activeProposalType?: string | null;
};

export type GlobalCoachConversationSummary = {
  conversationId: string;
  createdAtUtc: string;
  lastActivityAtUtc: string;
  lastSequence: number;
  structuredState: GlobalCoachStructuredState | null;
  firstUserMessage?: string | null;
};

export type GlobalCoachConversationPage = {
  items: GlobalCoachConversationSummary[];
  hasMore: boolean;
  nextCursor: string | null;
};

export type GlobalCoachStructuredMetric = {
  label: string;
  value: string;
};

export type GlobalCoachStructuredContent = {
  schemaVersion: number;
  kind: GlobalCoachStructuredContentKind;
  title: string;
  subtitle?: string | null;
  metrics?: GlobalCoachStructuredMetric[] | null;
  highlights?: string[] | null;
};

export type GlobalCoachClarification = {
  code: GlobalCoachClarificationCode | string;
  question: string;
  options: string[];
};

export type GlobalCoachHandoff = {
  target: string;
  label: string;
  route: string;
  contextNote?: string | null;
};

export type GlobalCoachRecoverableError = {
  code: string;
  message: string;
  retryable: boolean;
};

export type GlobalCoachProposalSummary = {
  proposalId: string;
  conversationId: string;
  type: GlobalCoachProposalType;
  status: GlobalCoachProposalStatus;
  isFeasible: boolean;
  isConfirmable: boolean;
  title: string;
  subtitle?: string | null;
  metrics: GlobalCoachStructuredMetric[];
  highlights: string[];
  warnings: string[];
  expiresAtUtc: string;
  createdResourceId: string | null;
};

export type GlobalCoachProposalExecutionResult = {
  createdResourceId: string;
  resourceKind: "routine" | "training_session" | string;
  route: string;
  isActiveRoutine?: boolean | null;
  summary: string;
};

export type GlobalCoachProposalDetail = {
  proposalId: string;
  conversationId: string;
  turnId: string;
  type: GlobalCoachProposalType;
  externalProposalId: string;
  proposalHash: string;
  status: GlobalCoachProposalStatus | "Desconocido";
  isFeasible: boolean;
  isConfirmable: boolean;
  createdAtUtc: string;
  expiresAtUtc: string;
  createdResourceId: string | null;
  routineProposal: RoutinePlannerProposalResponse | null;
  adaptationProposal: SessionAdaptationProposalResponse | null;
  executionResult: GlobalCoachProposalExecutionResult | null;
  hasInvalidReviewablePayload: boolean;
};

export type GlobalCoachProposalConfirmationResponse = {
  proposalId: string;
  conversationId: string;
  type: GlobalCoachProposalType;
  status: GlobalCoachProposalStatus;
  wasReplayed: boolean;
  createdResourceId: string;
  resourceKind: "routine" | "training_session" | string;
  route: string;
  summary: string;
};

export type GlobalCoachProposalCancelResponse = {
  proposalId: string;
  conversationId: string;
  status: GlobalCoachProposalStatus;
  message: string;
};

export type GlobalCoachPersistedTurnPayload = {
  schemaVersion: number;
  structuredContent: GlobalCoachStructuredContent | null;
  clarification: GlobalCoachClarification | null;
  handoff: GlobalCoachHandoff | null;
  proposal: GlobalCoachProposalSummary | null;
};

/** Raw wire DTO returned by GET /api/coach/global/conversations/{id}/turns. */
export type GlobalCoachRawTurn = {
  turnId: string;
  conversationId: string;
  clientTurnId: string;
  sequence: number;
  userMessage: string;
  coachResponse: string | null;
  status: GlobalCoachTurnStatus;
  activeAttemptId?: string | null;
  errorCode?: string | null;
  safeErrorMessage?: string | null;
  createdAtUtc: string;
  completedAtUtc?: string | null;
  structuredPayloadJson?: string | null;
};

export type GlobalCoachRawTurnPage = {
  conversationId: string;
  turns: GlobalCoachRawTurn[];
  hasMore: boolean;
  nextBeforeSequence: number | null;
};

export type GlobalCoachSendTurnRequest = {
  clientTurnId: string;
  message: string;
};

/** Wire DTO returned by POST /api/coach/global/conversations/{id}/turns. */
export type GlobalCoachTurnResponse = {
  conversationId: string;
  turnId: string;
  clientTurnId: string;
  sequence: number;
  status: GlobalCoachTurnStatus;
  answer: string | null;
  wasReplayed: boolean;
  structuredContent?: GlobalCoachStructuredContent | null;
  clarification?: GlobalCoachClarification | null;
  handoff?: GlobalCoachHandoff | null;
  proposal?: GlobalCoachProposalSummary | null;
  error?: GlobalCoachRecoverableError | null;
};

/** Unified, defensively validated frontend representation for both history & live turns. */
export type GlobalCoachNormalizedTurn = {
  turnId: string;
  conversationId: string;
  clientTurnId: string;
  sequence: number;
  userMessage: string;
  answer: string | null;
  status: GlobalCoachTurnStatus;
  wasReplayed: boolean;
  createdAtUtc: string;
  completedAtUtc: string | null;
  structuredContent: GlobalCoachStructuredContent | null;
  clarification: GlobalCoachClarification | null;
  handoff: GlobalCoachHandoff | null;
  proposal: GlobalCoachProposalSummary | null;
  errorCode: string | null;
  safeErrorMessage: string | null;
  hadInvalidPayload: boolean;
};

export type GlobalCoachTurnPage = {
  conversationId: string;
  turns: GlobalCoachNormalizedTurn[];
  hasMore: boolean;
  nextBeforeSequence: number | null;
};

export type GlobalCoachErrorKind =
  | "validation"
  | "unauthenticated"
  | "not_found"
  | "conflict"
  | "rate_limited"
  | "provider_busy"
  | "provider_timeout"
  | "provider_unavailable"
  | "network"
  | "invalid_payload"
  | "unknown";
