"use server";

import {
  clearAuthSession,
  getAuthToken,
} from "@/features/auth/services/session.service";
import { ApiClientError } from "@/services/api-client";
import { getCoachProviderMessage } from "../coach-provider-errors";
import { askRoutinePlannerQuestion } from "../services/routine-planner.service";

export type AskRoutinePlannerQuestionActionResult =
  | { answer: string; status: "ready" }
  | { status: "error"; message?: string }
  | { status: "stale" }
  | { status: "unauthenticated" };

export async function askRoutinePlannerQuestionAction(
  proposalId: string,
  proposalHash: string,
  question: string,
): Promise<AskRoutinePlannerQuestionActionResult> {
  const authToken = await getAuthToken();

  if (!authToken) return { status: "unauthenticated" };

  try {
    const response = await askRoutinePlannerQuestion(
      proposalId,
      proposalHash,
      question,
      authToken,
    );

    return { answer: response.answer, status: "ready" };
  } catch (error) {
    if (error instanceof ApiClientError) {
      const message = getCoachProviderMessage(error.status, error.problemCode);
      if (message) return { status: "error", message };

      if (error.status === 401) {
        await clearAuthSession();
        return { status: "unauthenticated" };
      }

      if (error.status === 409) {
        return { status: "stale" };
      }
    }

    return { status: "error" };
  }
}
