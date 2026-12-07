import type { GlobalCoachConversationSummary } from "../types/global-coach.types";

export const DEFAULT_CONVERSATION_TITLE = "Nueva conversación";

export const DELETE_CONVERSATION_CONFLICT_COPY =
  "Todavía estamos verificando el resultado de una propuesta de esta conversación. Podrás eliminarla cuando se resuelva.";

export type GroupedConversationHistory = {
  today: GlobalCoachConversationSummary[];
  earlier: GlobalCoachConversationSummary[];
};

/**
 * Returns the plain-text display title for a conversation row.
 * Uses exclusively the persisted first user message, never activeIntent or AI titles.
 */
export function getConversationDisplayTitle(
  conversation: Pick<GlobalCoachConversationSummary, "firstUserMessage">,
): string {
  const raw = conversation.firstUserMessage?.trim();
  if (!raw || raw.length === 0) {
    return DEFAULT_CONVERSATION_TITLE;
  }
  return raw;
}

/**
 * Deduplicates conversations by conversationId preserving first-seen order.
 */
export function dedupeConversationsById(
  items: readonly GlobalCoachConversationSummary[],
): GlobalCoachConversationSummary[] {
  const seen = new Set<string>();
  const result: GlobalCoachConversationSummary[] = [];
  for (const item of items) {
    if (seen.has(item.conversationId)) continue;
    seen.add(item.conversationId);
    result.push(item);
  }
  return result;
}

/**
 * Checks whether an ISO UTC timestamp falls on the same local calendar day as `now`.
 * Never compares UTC date strings so "Hoy" always matches the user's local timezone.
 */
export function isSameLocalCalendarDay(isoUtc: string, now: Date = new Date()): boolean {
  const parsed = new Date(isoUtc);
  if (Number.isNaN(parsed.getTime())) return false;

  return (
    parsed.getFullYear() === now.getFullYear() &&
    parsed.getMonth() === now.getMonth() &&
    parsed.getDate() === now.getDate()
  );
}

/**
 * Splits conversations into strictly two groups: "Hoy" and "Anteriores",
 * preserving the server-provided activity order within each group.
 */
export function groupConversationsByLocalRecency(
  items: readonly GlobalCoachConversationSummary[],
  now: Date = new Date(),
): GroupedConversationHistory {
  const today: GlobalCoachConversationSummary[] = [];
  const earlier: GlobalCoachConversationSummary[] = [];

  for (const item of items) {
    if (isSameLocalCalendarDay(item.lastActivityAtUtc, now)) {
      today.push(item);
    } else {
      earlier.push(item);
    }
  }

  return { today, earlier };
}

/**
 * Formats last activity timestamp in local es-AR format:
 * - Same local day: "HH:mm"
 * - Same local year: "d MMM"
 * - Previous year: "d MMM yyyy"
 */
export function formatConversationActivityLabel(
  isoUtc: string,
  now: Date = new Date(),
): string {
  const parsed = new Date(isoUtc);
  if (Number.isNaN(parsed.getTime())) {
    return "";
  }

  if (isSameLocalCalendarDay(isoUtc, now)) {
    return new Intl.DateTimeFormat("es-AR", {
      hour: "2-digit",
      minute: "2-digit",
      hour12: false,
    }).format(parsed);
  }

  if (parsed.getFullYear() === now.getFullYear()) {
    return new Intl.DateTimeFormat("es-AR", {
      day: "numeric",
      month: "short",
    }).format(parsed);
  }

  return new Intl.DateTimeFormat("es-AR", {
    day: "numeric",
    month: "short",
    year: "numeric",
  }).format(parsed);
}
