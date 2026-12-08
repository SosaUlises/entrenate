import { apiRequest } from "@/services/api-client";
import type {
  GlobalCoachConversationPage,
  GlobalCoachConversationSummary,
  GlobalCoachProposalCancelResponse,
  GlobalCoachProposalConfirmationResponse,
  GlobalCoachProposalDetail,
  GlobalCoachRawTurnPage,
  GlobalCoachSendTurnRequest,
  GlobalCoachTurnResponse,
} from "../types/global-coach.types";

export const GLOBAL_COACH_API_BASE = "/api/coach/global";

export const GLOBAL_COACH_API_PATHS = {
  conversations: () => `${GLOBAL_COACH_API_BASE}/conversations`,
  listConversations: (
    limitOrOptions?:
      | number
      | { limit?: number; cursor?: string | null; paged?: boolean },
  ) => {
    const base = `${GLOBAL_COACH_API_BASE}/conversations`;
    const options =
      typeof limitOrOptions === "number"
        ? { limit: limitOrOptions }
        : (limitOrOptions ?? {});
    const params = new URLSearchParams();
    if (
      typeof options.limit === "number" &&
      Number.isInteger(options.limit) &&
      options.limit > 0
    ) {
      params.set("limit", String(options.limit));
    }
    if (typeof options.cursor === "string" && options.cursor.trim().length > 0) {
      params.set("cursor", options.cursor.trim());
    }
    if (options.paged === true) {
      params.set("paged", "true");
    }
    const qs = params.toString();
    return qs ? `${base}?${qs}` : base;
  },
  conversation: (conversationId: string) =>
    `${GLOBAL_COACH_API_BASE}/conversations/${encodeURIComponent(conversationId)}`,
  turns: (
    conversationId: string,
    options?: { pageSize?: number; beforeSequence?: number },
  ) => {
    const base = `${GLOBAL_COACH_API_BASE}/conversations/${encodeURIComponent(conversationId)}/turns`;
    const params = new URLSearchParams();
    if (
      typeof options?.pageSize === "number" &&
      Number.isInteger(options.pageSize) &&
      options.pageSize > 0
    ) {
      params.set("pageSize", String(options.pageSize));
    }
    if (
      typeof options?.beforeSequence === "number" &&
      Number.isInteger(options.beforeSequence) &&
      options.beforeSequence > 0
    ) {
      params.set("beforeSequence", String(options.beforeSequence));
    }
    const qs = params.toString();
    return qs ? `${base}?${qs}` : base;
  },
  proposal: (conversationId: string, proposalId: string) =>
    `${GLOBAL_COACH_API_BASE}/conversations/${encodeURIComponent(conversationId)}/proposals/${encodeURIComponent(proposalId)}`,
  confirmProposal: (conversationId: string, proposalId: string) =>
    `${GLOBAL_COACH_API_BASE}/conversations/${encodeURIComponent(conversationId)}/proposals/${encodeURIComponent(proposalId)}/confirm`,
  cancelProposal: (conversationId: string, proposalId: string) =>
    `${GLOBAL_COACH_API_BASE}/conversations/${encodeURIComponent(conversationId)}/proposals/${encodeURIComponent(proposalId)}/cancel`,
} as const;

/**
 * Creates a new Global Coach conversation.
 * Note: POST /api/coach/global/conversations is NOT idempotent. If the network
 * response is lost after server creation, an empty conversation may remain on
 * the backend (covered by scheduled 90-day retention). By contrast, sendGlobalCoachTurn
 * IS idempotent via clientTurnId.
 */
export function createGlobalCoachConversation(
  authToken: string,
): Promise<GlobalCoachConversationSummary> {
  return apiRequest<GlobalCoachConversationSummary>(
    GLOBAL_COACH_API_PATHS.conversations(),
    {
      authToken,
      cache: "no-store",
      method: "POST",
    },
  );
}

export function listGlobalCoachConversations(
  authToken: string,
  options?: { limit?: number },
): Promise<GlobalCoachConversationSummary[]> {
  return apiRequest<GlobalCoachConversationSummary[]>(
    GLOBAL_COACH_API_PATHS.listConversations(options?.limit),
    {
      authToken,
      cache: "no-store",
      method: "GET",
    },
  );
}

export function listGlobalCoachConversationsPage(
  authToken: string,
  options?: { limit?: number; cursor?: string | null },
): Promise<GlobalCoachConversationPage> {
  return apiRequest<GlobalCoachConversationPage>(
    GLOBAL_COACH_API_PATHS.listConversations({
      limit: options?.limit,
      cursor: options?.cursor ?? null,
      paged: true,
    }),
    {
      authToken,
      cache: "no-store",
      method: "GET",
    },
  );
}

export function getGlobalCoachTurns(
  conversationId: string,
  authToken: string,
  options?: { pageSize?: number; beforeSequence?: number },
): Promise<GlobalCoachRawTurnPage> {
  return apiRequest<GlobalCoachRawTurnPage>(
    GLOBAL_COACH_API_PATHS.turns(conversationId, options),
    {
      authToken,
      cache: "no-store",
      method: "GET",
    },
  );
}

export function sendGlobalCoachTurn(
  conversationId: string,
  body: GlobalCoachSendTurnRequest,
  authToken: string,
): Promise<GlobalCoachTurnResponse> {
  return apiRequest<GlobalCoachTurnResponse, GlobalCoachSendTurnRequest>(
    GLOBAL_COACH_API_PATHS.turns(conversationId),
    {
      authToken,
      body,
      cache: "no-store",
      method: "POST",
    },
  );
}

export function deleteGlobalCoachConversation(
  conversationId: string,
  authToken: string,
): Promise<void> {
  return apiRequest<void>(GLOBAL_COACH_API_PATHS.conversation(conversationId), {
    authToken,
    cache: "no-store",
    method: "DELETE",
  });
}

export function getGlobalCoachProposal(
  conversationId: string,
  proposalId: string,
  authToken: string,
): Promise<GlobalCoachProposalDetail> {
  return apiRequest<GlobalCoachProposalDetail>(
    GLOBAL_COACH_API_PATHS.proposal(conversationId, proposalId),
    {
      authToken,
      cache: "no-store",
      method: "GET",
    },
  );
}

/**
 * Explicitly confirms a pending proposal (or reconciles a ResultadoIncierto proposal
 * before any retry). Must ONLY be invoked from an explicit user confirmation action.
 */
export function confirmGlobalCoachProposal(
  conversationId: string,
  proposalId: string,
  authToken: string,
): Promise<GlobalCoachProposalConfirmationResponse> {
  return apiRequest<GlobalCoachProposalConfirmationResponse>(
    GLOBAL_COACH_API_PATHS.confirmProposal(conversationId, proposalId),
    {
      authToken,
      cache: "no-store",
      method: "POST",
    },
  );
}

export function cancelGlobalCoachProposal(
  conversationId: string,
  proposalId: string,
  authToken: string,
): Promise<GlobalCoachProposalCancelResponse> {
  return apiRequest<GlobalCoachProposalCancelResponse>(
    GLOBAL_COACH_API_PATHS.cancelProposal(conversationId, proposalId),
    {
      authToken,
      cache: "no-store",
      method: "POST",
    },
  );
}
