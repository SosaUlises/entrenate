import { ApiClientError } from "@/services/api-client";
import { getCoachProviderMessage } from "../../coach-provider-errors";
import type { GlobalCoachErrorKind } from "../types/global-coach.types";

export type MappedGlobalCoachError = {
  kind: GlobalCoachErrorKind;
  message: string;
  retryable: boolean;
  status?: number;
  problemCode?: string;
};

/**
 * Maps API/transport errors into safe user-facing messages.
 * Does NOT infer conflict subtypes from raw backend textual messages:
 * backend ConflictException returns HTTP 409 without subtype problemCodes,
 * whereas AI provider failures emit explicit ProviderRateLimited / ProviderTimeout / ProviderUnavailable.
 */
export function mapGlobalCoachError(error: unknown): MappedGlobalCoachError {
  if (error instanceof ApiClientError) {
    const providerMessage = getCoachProviderMessage(error.status, error.problemCode);
    if (providerMessage) {
      if (error.status === 429) {
        return {
          kind: "rate_limited",
          message: providerMessage,
          retryable: true,
          status: error.status,
          problemCode: error.problemCode,
        };
      }
      if (error.status === 504) {
        return {
          kind: "provider_timeout",
          message: providerMessage,
          retryable: true,
          status: error.status,
          problemCode: error.problemCode,
        };
      }
      if (error.status === 503 && error.problemCode === "ProviderRateLimited") {
        return {
          kind: "provider_busy",
          message: providerMessage,
          retryable: true,
          status: error.status,
          problemCode: error.problemCode,
        };
      }
      return {
        kind: "provider_unavailable",
        message: providerMessage,
        retryable: true,
        status: error.status,
        problemCode: error.problemCode,
      };
    }

    if (error.code === "network_error") {
      return {
        kind: "network",
        message: "No pudimos conectar con Entrenate. Revisá tu conexión e intentá nuevamente.",
        retryable: true,
      };
    }

    if (error.code === "invalid_response") {
      return {
        kind: "invalid_payload",
        message: "Recibimos una respuesta inesperada de Coach. Intentá nuevamente.",
        retryable: true,
        status: error.status,
      };
    }

    if (error.status === 400) {
      return {
        kind: "validation",
        message: "Revisá el mensaje o los datos enviados e intentá nuevamente.",
        retryable: false,
        status: 400,
        problemCode: error.problemCode,
      };
    }

    if (error.status === 401) {
      return {
        kind: "unauthenticated",
        message: "Necesitás iniciar sesión para continuar con Coach.",
        retryable: false,
        status: 401,
        problemCode: error.problemCode,
      };
    }

    if (error.status === 404) {
      return {
        kind: "not_found",
        message: "No encontramos la conversación o propuesta solicitada.",
        retryable: false,
        status: 404,
        problemCode: error.problemCode,
      };
    }

    if (error.status === 409) {
      return {
        kind: "conflict",
        message:
          "La conversación o propuesta cambió de estado mientras procesábamos tu solicitud. Actualizá la vista o intentá nuevamente.",
        retryable: true,
        status: 409,
        problemCode: error.problemCode,
      };
    }
  }

  return {
    kind: "unknown",
    message: "No pudimos completar tu solicitud con Coach en este momento. Intentá nuevamente.",
    retryable: true,
  };
}
