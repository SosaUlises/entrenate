import {
  GLOBAL_COACH_PROPOSAL_STATUSES,
  GLOBAL_COACH_PROPOSAL_TYPES,
  GLOBAL_COACH_STRUCTURED_KINDS,
  GLOBAL_COACH_SUPPORTED_SCHEMA_VERSION,
  GLOBAL_COACH_TURN_STATUS,
  type GlobalCoachClarification,
  type GlobalCoachConversationPage,
  type GlobalCoachConversationSummary,
  type GlobalCoachHandoff,
  type GlobalCoachNormalizedTurn,
  type GlobalCoachPersistedTurnPayload,
  type GlobalCoachProposalCancelResponse,
  type GlobalCoachProposalConfirmationResponse,
  type GlobalCoachProposalDetail,
  type GlobalCoachProposalStatus,
  type GlobalCoachProposalSummary,
  type GlobalCoachProposalType,
  type GlobalCoachRawTurn,
  type GlobalCoachRawTurnPage,
  type GlobalCoachStructuredContent,
  type GlobalCoachStructuredContentKind,
  type GlobalCoachStructuredMetric,
  type GlobalCoachStructuredState,
  type GlobalCoachTurnPage,
  type GlobalCoachTurnResponse,
  type GlobalCoachTurnStatus,
} from "../types/global-coach.types";
import {
  validateAdaptationProposalPayload,
  validateRoutineProposalPayload,
} from "./global-coach-proposal-validation";

const UUID_PATTERN =
  /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

const STATIC_ALLOWED_ROUTES = new Set<string>([
  "/profile",
  "/routines",
  "/coach/routines",
  "/training",
  "/history",
]);

const STRUCTURED_KIND_SET = new Set<string>(GLOBAL_COACH_STRUCTURED_KINDS);
const PROPOSAL_TYPE_SET = new Set<string>(GLOBAL_COACH_PROPOSAL_TYPES);
const PROPOSAL_STATUS_SET = new Set<string>(GLOBAL_COACH_PROPOSAL_STATUSES);

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function asNonEmptyString(value: unknown): string | null {
  return typeof value === "string" && value.trim().length > 0 ? value : null;
}

function asNullableString(value: unknown): string | null {
  return typeof value === "string" ? value : null;
}

function asStringArray(value: unknown): string[] {
  if (!Array.isArray(value)) return [];
  return value.filter((item): item is string => typeof item === "string" && item.trim().length > 0);
}

function asMetricArray(value: unknown): GlobalCoachStructuredMetric[] {
  if (!Array.isArray(value)) return [];
  const metrics: GlobalCoachStructuredMetric[] = [];
  for (const item of value) {
    if (!isRecord(item)) continue;
    const label = asNonEmptyString(item.label);
    const val = asNonEmptyString(item.value);
    if (label && val) {
      metrics.push({ label, value: val });
    }
  }
  return metrics;
}

export function isValidUuid(value: unknown): value is string {
  return typeof value === "string" && UUID_PATTERN.test(value.trim());
}

/**
 * Strict allowlist for Global Coach handoff and confirmation routes.
 * Rejects external URLs, protocol-relative URLs, path traversal, queries/hashes,
 * and any route outside verified Next.js App Router destinations.
 */
export function isAllowedGlobalCoachRoute(route: unknown): route is string {
  if (typeof route !== "string") return false;
  const trimmed = route.trim();
  if (!trimmed.startsWith("/") || trimmed.startsWith("//")) return false;
  if (trimmed.includes("..") || trimmed.includes("?") || trimmed.includes("#") || trimmed.includes("\\")) {
    return false;
  }

  if (STATIC_ALLOWED_ROUTES.has(trimmed)) {
    return true;
  }

  const routineMatch = /^\/routines\/([^/]+)$/.exec(trimmed);
  if (routineMatch && isValidUuid(routineMatch[1])) {
    return true;
  }

  const historyMatch = /^\/history\/([^/]+)$/.exec(trimmed);
  if (historyMatch && isValidUuid(historyMatch[1])) {
    return true;
  }

  return false;
}

export function normalizeStructuredContent(
  raw: unknown,
): GlobalCoachStructuredContent | null {
  if (!isRecord(raw)) return null;

  const schemaVersion = typeof raw.schemaVersion === "number" ? raw.schemaVersion : null;
  if (schemaVersion !== GLOBAL_COACH_SUPPORTED_SCHEMA_VERSION) return null;

  const kind = asNonEmptyString(raw.kind);
  if (!kind || !STRUCTURED_KIND_SET.has(kind)) return null;

  const title = asNonEmptyString(raw.title);
  if (!title) return null;

  const metrics = raw.metrics != null ? asMetricArray(raw.metrics) : null;
  const highlights = raw.highlights != null ? asStringArray(raw.highlights) : null;

  return {
    schemaVersion,
    kind: kind as GlobalCoachStructuredContentKind,
    title,
    subtitle: asNullableString(raw.subtitle),
    metrics: metrics && metrics.length > 0 ? metrics : null,
    highlights: highlights && highlights.length > 0 ? highlights : null,
  };
}

export function normalizeClarification(
  raw: unknown,
): GlobalCoachClarification | null {
  if (!isRecord(raw)) return null;
  const code = asNonEmptyString(raw.code);
  const question = asNonEmptyString(raw.question);
  if (!code || !question) return null;

  return {
    code,
    question,
    options: asStringArray(raw.options),
  };
}

export function normalizeHandoff(raw: unknown): GlobalCoachHandoff | null {
  if (!isRecord(raw)) return null;
  const target = asNonEmptyString(raw.target);
  const label = asNonEmptyString(raw.label);
  const route = raw.route;
  if (!target || !label || !isAllowedGlobalCoachRoute(route)) {
    return null;
  }

  return {
    target,
    label,
    route: route.trim(),
    contextNote: asNullableString(raw.contextNote),
  };
}

export function normalizeProposalSummary(
  raw: unknown,
): GlobalCoachProposalSummary | null {
  if (!isRecord(raw)) return null;

  const proposalId = asNonEmptyString(raw.proposalId);
  const conversationId = asNonEmptyString(raw.conversationId);
  const type = asNonEmptyString(raw.type);
  const status = asNonEmptyString(raw.status);
  const title = asNonEmptyString(raw.title);
  const expiresAtUtc = asNonEmptyString(raw.expiresAtUtc);

  if (
    !proposalId ||
    !conversationId ||
    !type ||
    !PROPOSAL_TYPE_SET.has(type) ||
    !status ||
    !PROPOSAL_STATUS_SET.has(status) ||
    !title ||
    !expiresAtUtc
  ) {
    return null;
  }

  const isFeasible = raw.isFeasible === true;
  // Never assume confirmable unless backend explicitly says isConfirmable === true
  // AND status is PendienteConfirmacion AND proposal is feasible.
  const isConfirmable =
    raw.isConfirmable === true &&
    isFeasible &&
    status === "PendienteConfirmacion";

  return {
    proposalId,
    conversationId,
    type: type as GlobalCoachProposalType,
    status: status as GlobalCoachProposalStatus,
    isFeasible,
    isConfirmable,
    title,
    subtitle: asNullableString(raw.subtitle),
    metrics: asMetricArray(raw.metrics),
    highlights: asStringArray(raw.highlights),
    warnings: asStringArray(raw.warnings),
    expiresAtUtc,
    createdResourceId: asNullableString(raw.createdResourceId),
  };
}

export function parsePersistedTurnPayload(rawJson: string | null | undefined): {
  payload: GlobalCoachPersistedTurnPayload | null;
  invalid: boolean;
} {
  if (!rawJson || rawJson.trim().length === 0) {
    return { payload: null, invalid: false };
  }

  let parsed: unknown;
  try {
    parsed = JSON.parse(rawJson);
  } catch {
    return { payload: null, invalid: true };
  }

  if (!isRecord(parsed)) {
    return { payload: null, invalid: true };
  }

  const schemaVersion = typeof parsed.schemaVersion === "number" ? parsed.schemaVersion : null;
  if (schemaVersion !== GLOBAL_COACH_SUPPORTED_SCHEMA_VERSION) {
    return { payload: null, invalid: true };
  }

  const structuredContent = normalizeStructuredContent(parsed.structuredContent);
  const clarification = normalizeClarification(parsed.clarification);
  const handoff = normalizeHandoff(parsed.handoff);
  const proposal = normalizeProposalSummary(parsed.proposal);

  const invalid =
    (parsed.structuredContent != null && structuredContent === null) ||
    (parsed.clarification != null && clarification === null) ||
    (parsed.handoff != null && handoff === null) ||
    (parsed.proposal != null && proposal === null);

  return {
    payload: {
      schemaVersion,
      structuredContent,
      clarification,
      handoff,
      proposal,
    },
    invalid,
  };
}

function normalizeTurnStatus(raw: unknown): GlobalCoachTurnStatus {
  if (raw === 1 || raw === 2 || raw === 3) return raw;
  return GLOBAL_COACH_TURN_STATUS.Fallido;
}

export function normalizeRawTurn(raw: GlobalCoachRawTurn): GlobalCoachNormalizedTurn {
  const { payload, invalid } = parsePersistedTurnPayload(raw.structuredPayloadJson);
  return {
    turnId: raw.turnId,
    conversationId: raw.conversationId,
    clientTurnId: raw.clientTurnId,
    sequence: raw.sequence,
    userMessage: raw.userMessage,
    answer: raw.coachResponse ?? null,
    status: normalizeTurnStatus(raw.status),
    wasReplayed: false,
    createdAtUtc: raw.createdAtUtc,
    completedAtUtc: raw.completedAtUtc ?? null,
    structuredContent: payload?.structuredContent ?? null,
    clarification: payload?.clarification ?? null,
    handoff: payload?.handoff ?? null,
    proposal: payload?.proposal ?? null,
    errorCode: raw.errorCode ?? null,
    safeErrorMessage: raw.safeErrorMessage ?? null,
    hadInvalidPayload: invalid,
  };
}

export function normalizeRawTurnPage(raw: GlobalCoachRawTurnPage): GlobalCoachTurnPage {
  const normalized = (Array.isArray(raw.turns) ? raw.turns : [])
    .map(normalizeRawTurn)
    .sort((a, b) => a.sequence - b.sequence);

  return {
    conversationId: raw.conversationId,
    turns: normalized,
    hasMore: raw.hasMore === true,
    nextBeforeSequence:
      typeof raw.nextBeforeSequence === "number" ? raw.nextBeforeSequence : null,
  };
}

export function normalizeTurnResponse(
  raw: GlobalCoachTurnResponse,
  userMessage: string,
): GlobalCoachNormalizedTurn {
  const structuredContent = normalizeStructuredContent(raw.structuredContent);
  const clarification = normalizeClarification(raw.clarification);
  const handoff = normalizeHandoff(raw.handoff);
  const proposal = normalizeProposalSummary(raw.proposal);

  const invalid =
    (raw.structuredContent != null && structuredContent === null) ||
    (raw.clarification != null && clarification === null) ||
    (raw.handoff != null && handoff === null) ||
    (raw.proposal != null && proposal === null);

  const nowIso = new Date().toISOString();
  return {
    turnId: raw.turnId,
    conversationId: raw.conversationId,
    clientTurnId: raw.clientTurnId,
    sequence: raw.sequence,
    userMessage,
    answer: raw.answer ?? null,
    status: normalizeTurnStatus(raw.status),
    wasReplayed: raw.wasReplayed === true,
    createdAtUtc: nowIso,
    completedAtUtc: raw.status === GLOBAL_COACH_TURN_STATUS.Completado ? nowIso : null,
    structuredContent,
    clarification,
    handoff,
    proposal,
    errorCode: raw.error?.code ?? null,
    safeErrorMessage: raw.error?.message ?? null,
    hadInvalidPayload: invalid,
  };
}

export function normalizeProposalDetail(raw: unknown): GlobalCoachProposalDetail | null {
  if (!isRecord(raw)) return null;

  const proposalId = asNonEmptyString(raw.proposalId);
  const conversationId = asNonEmptyString(raw.conversationId);
  const turnId = asNonEmptyString(raw.turnId);
  const type = asNonEmptyString(raw.type);
  const externalProposalId = asNonEmptyString(raw.externalProposalId);
  const proposalHash = asNonEmptyString(raw.proposalHash);
  const status = asNonEmptyString(raw.status);
  const createdAtUtc = asNonEmptyString(raw.createdAtUtc);
  const expiresAtUtc = asNonEmptyString(raw.expiresAtUtc);

  if (
    !proposalId ||
    !conversationId ||
    !turnId ||
    !type ||
    !PROPOSAL_TYPE_SET.has(type) ||
    !externalProposalId ||
    !proposalHash ||
    !status ||
    !createdAtUtc ||
    !expiresAtUtc
  ) {
    return null;
  }

  const knownStatus = PROPOSAL_STATUS_SET.has(status)
    ? (status as GlobalCoachProposalStatus)
    : "Desconocido";

  const isRoutine = type === "PlanificacionRutina";
  const validatedRoutine = isRoutine
    ? validateRoutineProposalPayload(raw.routineProposal)
    : null;
  const validatedAdaptation = !isRoutine
    ? validateAdaptationProposalPayload(raw.adaptationProposal)
    : null;

  const hasInvalidReviewablePayload = isRoutine
    ? validatedRoutine === null
    : validatedAdaptation === null;

  const isFeasible = raw.isFeasible === true;
  const isConfirmable =
    raw.isConfirmable === true &&
    isFeasible &&
    knownStatus === "PendienteConfirmacion" &&
    !hasInvalidReviewablePayload;

  const executionResult = isRecord(raw.executionResult) &&
    asNonEmptyString(raw.executionResult.createdResourceId) &&
    asNonEmptyString(raw.executionResult.resourceKind) &&
    isAllowedGlobalCoachRoute(raw.executionResult.route) &&
    asNonEmptyString(raw.executionResult.summary)
    ? {
        createdResourceId: raw.executionResult.createdResourceId as string,
        resourceKind: raw.executionResult.resourceKind as string,
        route: (raw.executionResult.route as string).trim(),
        isActiveRoutine:
          typeof raw.executionResult.isActiveRoutine === "boolean"
            ? raw.executionResult.isActiveRoutine
            : null,
        summary: raw.executionResult.summary as string,
      }
    : null;

  return {
    proposalId,
    conversationId,
    turnId,
    type: type as GlobalCoachProposalType,
    externalProposalId,
    proposalHash,
    status: knownStatus,
    isFeasible,
    isConfirmable,
    createdAtUtc,
    expiresAtUtc,
    createdResourceId: asNullableString(raw.createdResourceId),
    routineProposal: validatedRoutine,
    adaptationProposal: validatedAdaptation,
    executionResult,
    hasInvalidReviewablePayload,
  };
}

/**
 * Merges two sets of turns without duplicates (deduping by turnId and clientTurnId)
 * and sorts chronologically by sequence ascending. Incoming turns overwrite older
 * snapshots for the same turn so live proposal state stays fresh.
 */
export function mergeGlobalCoachTurns(
  existing: readonly GlobalCoachNormalizedTurn[],
  incoming: readonly GlobalCoachNormalizedTurn[],
): GlobalCoachNormalizedTurn[] {
  const byTurnId = new Map<string, GlobalCoachNormalizedTurn>();
  const clientIdToTurnId = new Map<string, string>();

  const upsert = (turn: GlobalCoachNormalizedTurn) => {
    const existingKeyByClient = clientIdToTurnId.get(turn.clientTurnId);
    if (existingKeyByClient && existingKeyByClient !== turn.turnId) {
      byTurnId.delete(existingKeyByClient);
    }
    byTurnId.set(turn.turnId, turn);
    clientIdToTurnId.set(turn.clientTurnId, turn.turnId);
  };

  for (const turn of existing) upsert(turn);
  for (const turn of incoming) upsert(turn);

  return Array.from(byTurnId.values()).sort((a, b) => a.sequence - b.sequence);
}

export function normalizeStructuredState(
  raw: unknown,
): GlobalCoachStructuredState | null {
  if (!isRecord(raw)) return null;
  const schemaVersion = typeof raw.schemaVersion === "number" ? raw.schemaVersion : null;
  if (schemaVersion !== GLOBAL_COACH_SUPPORTED_SCHEMA_VERSION) return null;

  return {
    schemaVersion,
    activeIntent: asNullableString(raw.activeIntent),
    selectedExerciseId: asNullableString(raw.selectedExerciseId),
    selectedRoutineId: asNullableString(raw.selectedRoutineId),
    selectedRoutineDayId: asNullableString(raw.selectedRoutineDayId),
    referencedSessionId: asNullableString(raw.referencedSessionId),
    pendingClarificationCode: asNullableString(raw.pendingClarificationCode),
    userConstraints: isRecord(raw.userConstraints)
      ? {
          availableMinutes:
            typeof raw.userConstraints.availableMinutes === "number"
              ? raw.userConstraints.availableMinutes
              : null,
          effortPreference: asNullableString(raw.userConstraints.effortPreference),
          limitedEquipmentMentioned:
            typeof raw.userConstraints.limitedEquipmentMentioned === "boolean"
              ? raw.userConstraints.limitedEquipmentMentioned
              : null,
          equipmentMode: asNullableString(raw.userConstraints.equipmentMode),
          equipmentNames:
            raw.userConstraints.equipmentNames != null
              ? asStringArray(raw.userConstraints.equipmentNames)
              : null,
          excludedExerciseNames:
            raw.userConstraints.excludedExerciseNames != null
              ? asStringArray(raw.userConstraints.excludedExerciseNames)
              : null,
        }
      : null,
    activeProposalId: asNullableString(raw.activeProposalId),
    activeProposalType: asNullableString(raw.activeProposalType),
  };
}

export function normalizeConversationSummary(
  raw: unknown,
): GlobalCoachConversationSummary | null {
  if (!isRecord(raw)) return null;
  const conversationId = asNonEmptyString(raw.conversationId);
  const createdAtUtc = asNonEmptyString(raw.createdAtUtc);
  const lastActivityAtUtc = asNonEmptyString(raw.lastActivityAtUtc);
  const lastSequence =
    typeof raw.lastSequence === "number" && raw.lastSequence >= 0
      ? raw.lastSequence
      : null;

  if (!conversationId || !createdAtUtc || !lastActivityAtUtc || lastSequence === null) {
    return null;
  }

  return {
    conversationId,
    createdAtUtc,
    lastActivityAtUtc,
    lastSequence,
    structuredState: normalizeStructuredState(raw.structuredState),
    firstUserMessage: asNonEmptyString(raw.firstUserMessage)?.trim() ?? null,
  };
}

export function normalizeConversationPage(
  raw: unknown,
): GlobalCoachConversationPage | null {
  if (!isRecord(raw) || !Array.isArray(raw.items)) return null;

  const seen = new Set<string>();
  const items: GlobalCoachConversationSummary[] = [];
  for (const entry of raw.items) {
    const normalized = normalizeConversationSummary(entry);
    if (!normalized || seen.has(normalized.conversationId)) continue;
    seen.add(normalized.conversationId);
    items.push(normalized);
  }

  const hasMore = raw.hasMore === true;
  const nextCursor = hasMore ? asNonEmptyString(raw.nextCursor)?.trim() ?? null : null;

  return {
    items,
    hasMore: hasMore && nextCursor !== null,
    nextCursor,
  };
}

/**
 * Strict allowlist for return routes into /coach/history.
 * Accepts ONLY /home or /coach/c/<uuid> to prevent open redirects.
 */
export function isAllowedHistoryReturnRoute(route: unknown): route is string {
  if (typeof route !== "string") return false;
  const trimmed = route.trim();
  if (trimmed === "/home") return true;
  if (
    !trimmed.startsWith("/") ||
    trimmed.startsWith("//") ||
    trimmed.includes("..") ||
    trimmed.includes("?") ||
    trimmed.includes("#") ||
    trimmed.includes("\\")
  ) {
    return false;
  }

  const convMatch = /^\/coach\/c\/([^/]+)$/.exec(trimmed);
  return Boolean(convMatch && isValidUuid(convMatch[1]));
}

export function normalizeProposalConfirmationResponse(
  raw: unknown,
): GlobalCoachProposalConfirmationResponse | null {
  if (!isRecord(raw)) return null;
  const proposalId = asNonEmptyString(raw.proposalId);
  const conversationId = asNonEmptyString(raw.conversationId);
  const type = asNonEmptyString(raw.type);
  const status = asNonEmptyString(raw.status);
  const createdResourceId = asNonEmptyString(raw.createdResourceId);
  const resourceKind = asNonEmptyString(raw.resourceKind);
  const summary = asNonEmptyString(raw.summary);

  if (
    !proposalId ||
    !conversationId ||
    !type ||
    !PROPOSAL_TYPE_SET.has(type) ||
    !status ||
    !PROPOSAL_STATUS_SET.has(status) ||
    !createdResourceId ||
    !resourceKind ||
    !summary
  ) {
    return null;
  }

  const route = isAllowedGlobalCoachRoute(raw.route) ? raw.route.trim() : "";

  return {
    proposalId,
    conversationId,
    type: type as GlobalCoachProposalType,
    status: status as GlobalCoachProposalStatus,
    wasReplayed: raw.wasReplayed === true,
    createdResourceId,
    resourceKind,
    route,
    summary,
  };
}

export function normalizeProposalCancelResponse(
  raw: unknown,
): GlobalCoachProposalCancelResponse | null {
  if (!isRecord(raw)) return null;
  const proposalId = asNonEmptyString(raw.proposalId);
  const conversationId = asNonEmptyString(raw.conversationId);
  const status = asNonEmptyString(raw.status);
  const message = asNonEmptyString(raw.message);

  if (
    !proposalId ||
    !conversationId ||
    !status ||
    !PROPOSAL_STATUS_SET.has(status) ||
    !message
  ) {
    return null;
  }

  return {
    proposalId,
    conversationId,
    status: status as GlobalCoachProposalStatus,
    message,
  };
}

export function createClientTurnId(): string {
  if (typeof crypto !== "undefined" && typeof crypto.randomUUID === "function") {
    return `gc-${crypto.randomUUID()}`;
  }
  const randomPart = Math.random().toString(36).slice(2, 12);
  return `gc-${Date.now()}-${randomPart}`;
}
