import { NextResponse } from "next/server";
import { getAuthToken } from "@/features/auth/services/session.service";
import { isValidUuid } from "@/features/coach/global/utils/global-coach-validation";
import { env } from "@/lib/env";

/**
 * Bounded buffered TTS audio limit matching backend GlobalCoachVoiceOptions.DefaultMaxTtsAudioBytes (2 MB).
 */
const MAX_TTS_AUDIO_BYTES = 2 * 1024 * 1024;

function problemJson(status: number, title: string, detail: string, code: string) {
  return NextResponse.json(
    { status, title, detail, code },
    {
      status,
      headers: {
        "Cache-Control": "no-store",
        "Content-Type": "application/problem+json",
        "X-Content-Type-Options": "nosniff",
      },
    },
  );
}

async function readBoundedAudio(
  body: ReadableStream<Uint8Array> | null,
  maxBytes: number,
  signal: AbortSignal,
): Promise<{ ok: true; bytes: Uint8Array } | { ok: false; reason: "empty" | "too_large" | "aborted" }> {
  if (!body) return { ok: false, reason: "empty" };

  const reader = body.getReader();
  const chunks: Uint8Array[] = [];
  let totalBytes = 0;

  try {
    while (true) {
      if (signal.aborted) {
        await reader.cancel().catch(() => {});
        return { ok: false, reason: "aborted" };
      }

      const { done, value } = await reader.read();
      if (done) break;
      if (!value || value.byteLength === 0) continue;

      totalBytes += value.byteLength;
      if (totalBytes > maxBytes) {
        await reader.cancel().catch(() => {});
        return { ok: false, reason: "too_large" };
      }

      chunks.push(value);
    }
  } catch {
    await reader.cancel().catch(() => {});
    return { ok: false, reason: signal.aborted ? "aborted" : "empty" };
  } finally {
    reader.releaseLock();
  }

  if (totalBytes === 0) return { ok: false, reason: "empty" };

  const combined = new Uint8Array(totalBytes);
  let offset = 0;
  for (const chunk of chunks) {
    combined.set(chunk, offset);
    offset += chunk.byteLength;
  }

  return { ok: true, bytes: combined };
}

export async function POST(
  request: Request,
  context: { params: Promise<{ conversationId: string; turnId: string }> },
) {
  if (!env.globalCoachVoiceEnabled) {
    return problemJson(
      404,
      "Voz global no habilitada",
      "La función de voz global no está habilitada en este entorno.",
      "GlobalCoachVoiceDisabled",
    );
  }

  const authToken = await getAuthToken();
  if (!authToken) {
    return NextResponse.json(
      { message: "No autorizado." },
      { status: 401, headers: { "Cache-Control": "no-store" } },
    );
  }

  const { conversationId, turnId } = await context.params;
  if (!isValidUuid(conversationId) || !isValidUuid(turnId)) {
    return problemJson(
      404,
      "Turno no encontrado",
      "Los identificadores de conversación o turno no son válidos.",
      "TurnNotFound",
    );
  }

  if (!env.apiUrl) {
    return problemJson(
      503,
      "Servicio no disponible",
      "La URL de la API no está configurada.",
      "TtsProviderUnavailable",
    );
  }

  const baseUrl = env.apiUrl.replace(/\/+$/, "");

  // Never read or forward any client body (no arbitrary text, voiceId, modelId, or URLs).
  let backendResponse: Response;
  try {
    backendResponse = await fetch(
      `${baseUrl}/api/coach/global/conversations/${encodeURIComponent(conversationId)}/turns/${encodeURIComponent(turnId)}/speech`,
      {
        method: "POST",
        cache: "no-store",
        headers: {
          Accept: "audio/mpeg",
          Authorization: `Bearer ${authToken}`,
        },
        signal: request.signal,
      },
    );
  } catch {
    if (request.signal.aborted) {
      return problemJson(
        499,
        "Operación cancelada",
        "La solicitud de síntesis fue cancelada.",
        "Canceled",
      );
    }
    return problemJson(
      503,
      "Servicio no disponible",
      "El servicio de síntesis de voz no está disponible en este momento.",
      "TtsProviderUnavailable",
    );
  }

  if (!backendResponse.ok) {
    const errorBody = await backendResponse.text();
    const retryAfter = backendResponse.headers.get("Retry-After");
    return new Response(errorBody, {
      status: backendResponse.status,
      headers: {
        "Cache-Control": "no-store",
        "Content-Type": backendResponse.headers.get("Content-Type") || "application/problem+json",
        "X-Content-Type-Options": "nosniff",
        ...(retryAfter ? { "Retry-After": retryAfter } : {}),
      },
    });
  }

  const rawContentType = (backendResponse.headers.get("Content-Type") ?? "").toLowerCase();
  const baseContentType = rawContentType.split(";")[0]?.trim() ?? "";
  if (baseContentType !== "audio/mpeg") {
    return problemJson(
      503,
      "Respuesta inválida",
      "El servicio de síntesis no devolvió audio/mpeg válido.",
      "TtsProviderUnavailable",
    );
  }

  const declaredLength = Number(backendResponse.headers.get("Content-Length"));
  if (Number.isFinite(declaredLength) && declaredLength > MAX_TTS_AUDIO_BYTES) {
    return problemJson(
      502,
      "Audio demasiado grande",
      "El audio generado supera el límite permitido.",
      "TtsAudioTooLarge",
    );
  }

  // Bounded buffered audio transfer (explicitly NOT end-to-end streaming in V1).
  const bounded = await readBoundedAudio(
    backendResponse.body,
    MAX_TTS_AUDIO_BYTES,
    request.signal,
  );

  if (!bounded.ok) {
    if (bounded.reason === "too_large") {
      return problemJson(
        502,
        "Audio demasiado grande",
        "El audio generado supera el límite permitido.",
        "TtsAudioTooLarge",
      );
    }
    if (bounded.reason === "aborted") {
      return problemJson(
        499,
        "Operación cancelada",
        "La solicitud de síntesis fue cancelada.",
        "Canceled",
      );
    }
    return problemJson(
      503,
      "Respuesta vacía",
      "El servicio de síntesis devolvió un audio vacío.",
      "TtsProviderUnavailable",
    );
  }

  return new Response(new Blob([bounded.bytes as BlobPart], { type: "audio/mpeg" }), {
    status: 200,
    headers: {
      "Cache-Control": "no-store",
      "Content-Type": "audio/mpeg",
      "Content-Length": String(bounded.bytes.byteLength),
      "X-Content-Type-Options": "nosniff",
    },
  });
}
