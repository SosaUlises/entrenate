"use server";

import {
  clearAuthSession,
  getAuthToken,
} from "@/features/auth/services/session.service";
import {
  cancelGlobalCoachProposal,
  confirmGlobalCoachProposal,
  createGlobalCoachConversation,
  deleteGlobalCoachConversation,
  getGlobalCoachProposal,
  getGlobalCoachTurns,
  listGlobalCoachConversations,
  listGlobalCoachConversationsPage,
  sendGlobalCoachTurn,
} from "../services/global-coach.service";
import {
  GLOBAL_COACH_MAX_MESSAGE_CHARS,
  type GlobalCoachConversationPage,
  type GlobalCoachConversationSummary,
  type GlobalCoachErrorKind,
  type GlobalCoachNormalizedTurn,
  type GlobalCoachProposalCancelResponse,
  type GlobalCoachProposalConfirmationResponse,
  type GlobalCoachProposalDetail,
  type GlobalCoachTurnPage,
} from "../types/global-coach.types";
import { mapGlobalCoachError } from "../utils/global-coach-errors";
import {
  isValidUuid,
  normalizeConversationPage,
  normalizeConversationSummary,
  normalizeProposalCancelResponse,
  normalizeProposalConfirmationResponse,
  normalizeProposalDetail,
  normalizeRawTurnPage,
  normalizeTurnResponse,
} from "../utils/global-coach-validation";

export type GlobalCoachActionResult<TData> =
  | { status: "ready"; data: TData }
  | { status: "unauthenticated" }
  | { status: "not-found"; message: string }
  | {
      status: "conflict";
      message: string;
      problemCode?: string;
      retryable: boolean;
    }
  | {
      status: "error";
      kind: GlobalCoachErrorKind;
      message: string;
      retryable: boolean;
    };

async function handleActionError<TData>(
  error: unknown,
): Promise<GlobalCoachActionResult<TData>> {
  const mapped = mapGlobalCoachError(error);

  if (mapped.kind === "unauthenticated") {
    await clearAuthSession();
    return { status: "unauthenticated" };
  }

  if (mapped.kind === "not_found") {
    return { status: "not-found", message: mapped.message };
  }

  if (mapped.kind === "conflict") {
    return {
      status: "conflict",
      message: mapped.message,
      problemCode: mapped.problemCode,
      retryable: mapped.retryable,
    };
  }

  return {
    status: "error",
    kind: mapped.kind,
    message: mapped.message,
    retryable: mapped.retryable,
  };
}

function invalidPayloadResult<TData>(): GlobalCoachActionResult<TData> {
  return {
    status: "error",
    kind: "invalid_payload",
    message: "Recibimos una respuesta inesperada de Coach. Intentá nuevamente.",
    retryable: true,
  };
}

function validationErrorResult<TData>(message: string): GlobalCoachActionResult<TData> {
  return {
    status: "error",
    kind: "validation",
    message,
    retryable: false,
  };
}

export async function createGlobalCoachConversationAction(): Promise<
  GlobalCoachActionResult<GlobalCoachConversationSummary>
> {
  const token = await getAuthToken();
  if (!token) return { status: "unauthenticated" };

  try {
    const raw = await createGlobalCoachConversation(token);
    const normalized = normalizeConversationSummary(raw);
    if (!normalized) return invalidPayloadResult();
    return { status: "ready", data: normalized };
  } catch (error) {
    return handleActionError(error);
  }
}

export async function listGlobalCoachConversationsAction(options?: {
  limit?: number;
}): Promise<GlobalCoachActionResult<GlobalCoachConversationSummary[]>> {
  const token = await getAuthToken();
  if (!token) return { status: "unauthenticated" };

  try {
    const rawList = await listGlobalCoachConversations(token, options);
    if (!Array.isArray(rawList)) return invalidPayloadResult();

    const normalized = rawList
      .map(normalizeConversationSummary)
      .filter((item): item is GlobalCoachConversationSummary => item !== null);

    return { status: "ready", data: normalized };
  } catch (error) {
    return handleActionError(error);
  }
}

export async function listGlobalCoachConversationsPageAction(options?: {
  limit?: number;
  cursor?: string | null;
}): Promise<GlobalCoachActionResult<GlobalCoachConversationPage>> {
  const token = await getAuthToken();
  if (!token) return { status: "unauthenticated" };

  try {
    const rawPage = await listGlobalCoachConversationsPage(token, options);
    const normalized = normalizeConversationPage(rawPage);
    if (!normalized) return invalidPayloadResult();
    return { status: "ready", data: normalized };
  } catch (error) {
    return handleActionError(error);
  }
}

export async function getGlobalCoachTurnsAction(
  conversationId: string,
  options?: { pageSize?: number; beforeSequence?: number },
): Promise<GlobalCoachActionResult<GlobalCoachTurnPage>> {
  if (!isValidUuid(conversationId)) {
    return validationErrorResult("Identificador de conversación inválido.");
  }

  const token = await getAuthToken();
  if (!token) return { status: "unauthenticated" };

  try {
    const rawPage = await getGlobalCoachTurns(conversationId, token, options);
    if (!rawPage || typeof rawPage.conversationId !== "string") {
      return invalidPayloadResult();
    }
    return { status: "ready", data: normalizeRawTurnPage(rawPage) };
  } catch (error) {
    return handleActionError(error);
  }
}

export async function sendGlobalCoachTurnAction(
  conversationId: string,
  input: { clientTurnId: string; message: string },
): Promise<GlobalCoachActionResult<GlobalCoachNormalizedTurn>> {
  if (!isValidUuid(conversationId)) {
    return validationErrorResult("Identificador de conversación inválido.");
  }

  const trimmedMessage = input.message.trim();
  if (trimmedMessage.length === 0) {
    return validationErrorResult("Escribí un mensaje para consultar con Coach.");
  }
  if (trimmedMessage.length > GLOBAL_COACH_MAX_MESSAGE_CHARS) {
    return validationErrorResult(
      `El mensaje no puede superar los ${GLOBAL_COACH_MAX_MESSAGE_CHARS} caracteres.`,
    );
  }

  const trimmedClientTurnId = input.clientTurnId.trim();
  if (trimmedClientTurnId.length === 0 || trimmedClientTurnId.length > 128) {
    return validationErrorResult("Identificador de turno inválido.");
  }

  const token = await getAuthToken();
  if (!token) return { status: "unauthenticated" };

  try {
    const rawTurn = await sendGlobalCoachTurn(
      conversationId,
      {
        clientTurnId: trimmedClientTurnId,
        message: trimmedMessage,
      },
      token,
    );
    if (!rawTurn || typeof rawTurn.turnId !== "string") {
      return invalidPayloadResult();
    }
    return {
      status: "ready",
      data: normalizeTurnResponse(rawTurn, trimmedMessage),
    };
  } catch (error) {
    return handleActionError(error);
  }
}

export async function deleteGlobalCoachConversationAction(
  conversationId: string,
): Promise<GlobalCoachActionResult<null>> {
  if (!isValidUuid(conversationId)) {
    return validationErrorResult("Identificador de conversación inválido.");
  }

  const token = await getAuthToken();
  if (!token) return { status: "unauthenticated" };

  try {
    await deleteGlobalCoachConversation(conversationId, token);
    return { status: "ready", data: null };
  } catch (error) {
    return handleActionError(error);
  }
}

export async function getGlobalCoachProposalAction(
  conversationId: string,
  proposalId: string,
): Promise<GlobalCoachActionResult<GlobalCoachProposalDetail>> {
  if (!isValidUuid(conversationId) || !isValidUuid(proposalId)) {
    return validationErrorResult("Identificador de propuesta inválido.");
  }

  const token = await getAuthToken();
  if (!token) return { status: "unauthenticated" };

  try {
    const rawDetail = await getGlobalCoachProposal(conversationId, proposalId, token);
    const normalized = normalizeProposalDetail(rawDetail);
    if (!normalized) return invalidPayloadResult();
    return { status: "ready", data: normalized };
  } catch (error) {
    return handleActionError(error);
  }
}

/**
 * Explicit user confirmation action for a Global Coach proposal.
 * Backend validates ownership, state, feasibility, and reconciles ResultadoIncierto
 * before any retry. Must ONLY be wired to an explicit user confirmation control.
 */
export async function confirmGlobalCoachProposalAction(
  conversationId: string,
  proposalId: string,
): Promise<GlobalCoachActionResult<GlobalCoachProposalConfirmationResponse>> {
  if (!isValidUuid(conversationId) || !isValidUuid(proposalId)) {
    return validationErrorResult("Identificador de propuesta inválido.");
  }

  const token = await getAuthToken();
  if (!token) return { status: "unauthenticated" };

  try {
    const rawResult = await confirmGlobalCoachProposal(conversationId, proposalId, token);
    const normalized = normalizeProposalConfirmationResponse(rawResult);
    if (!normalized) return invalidPayloadResult();
    return { status: "ready", data: normalized };
  } catch (error) {
    return handleActionError(error);
  }
}

export async function cancelGlobalCoachProposalAction(
  conversationId: string,
  proposalId: string,
): Promise<GlobalCoachActionResult<GlobalCoachProposalCancelResponse>> {
  if (!isValidUuid(conversationId) || !isValidUuid(proposalId)) {
    return validationErrorResult("Identificador de propuesta inválido.");
  }

  const token = await getAuthToken();
  if (!token) return { status: "unauthenticated" };

  try {
    const rawResult = await cancelGlobalCoachProposal(conversationId, proposalId, token);
    const normalized = normalizeProposalCancelResponse(rawResult);
    if (!normalized) return invalidPayloadResult();
    return { status: "ready", data: normalized };
  } catch (error) {
    return handleActionError(error);
  }
}
