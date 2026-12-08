import { NextResponse } from "next/server";
import { getAuthToken } from "@/features/auth/services/session.service";
import { env } from "@/lib/env";

/**
 * Absolute HTTP body ceiling matching backend GlobalCoachVoiceOptions.AbsoluteMaxHttpRequestBytes
 * (3 MB audio + 64 KB multipart overhead = 3,211,264 bytes).
 */
const ABSOLUTE_MAX_HTTP_REQUEST_BYTES = 3 * 1024 * 1024 + 64 * 1024;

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

async function readBoundedBody(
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

export async function POST(request: Request) {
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

  const contentType = request.headers.get("content-type") ?? "";
  if (!contentType.toLowerCase().includes("multipart/form-data")) {
    return problemJson(
      400,
      "Audio no soportado",
      "La solicitud debe enviarse como multipart/form-data.",
      "UnsupportedAudio",
    );
  }

  // Reject oversized known Content-Length before reading any request body bytes.
  const declaredLength = Number(request.headers.get("content-length"));
  if (Number.isFinite(declaredLength) && declaredLength > ABSOLUTE_MAX_HTTP_REQUEST_BYTES) {
    return problemJson(
      413,
      "Audio demasiado grande",
      "El archivo de audio supera el tamaño máximo permitido.",
      "AudioPayloadTooLarge",
    );
  }

  if (!env.apiUrl) {
    return problemJson(
      503,
      "Servicio no disponible",
      "La URL de la API no está configurada.",
      "SttProviderUnavailable",
    );
  }

  // Read strictly bounded raw multipart bytes (protects chunked requests without Content-Length
  // and preserves the original multipart boundary without reconstructing FormData).
  const bounded = await readBoundedBody(
    request.body,
    ABSOLUTE_MAX_HTTP_REQUEST_BYTES,
    request.signal,
  );

  if (!bounded.ok) {
    if (bounded.reason === "too_large") {
      return problemJson(
        413,
        "Audio demasiado grande",
        "El archivo de audio supera el tamaño máximo permitido.",
        "AudioPayloadTooLarge",
      );
    }
    if (bounded.reason === "aborted") {
      return problemJson(
        499,
        "Operación cancelada",
        "La solicitud de transcripción fue cancelada.",
        "Canceled",
      );
    }
    return problemJson(
      400,
      "Audio vacío",
      "El archivo de audio es obligatorio.",
      "EmptyAudio",
    );
  }

  const baseUrl = env.apiUrl.replace(/\/+$/, "");

  let backendResponse: Response;
  try {
    backendResponse = await fetch(`${baseUrl}/api/coach/global/voice/transcriptions`, {
      method: "POST",
      cache: "no-store",
      headers: {
        Authorization: `Bearer ${authToken}`,
        "Content-Type": contentType,
      },
      body: new Blob([bounded.bytes as BlobPart]),
      signal: request.signal,
    });
  } catch {
    if (request.signal.aborted) {
      return problemJson(
        499,
        "Operación cancelada",
        "La solicitud de transcripción fue cancelada.",
        "Canceled",
      );
    }
    return problemJson(
      503,
      "Servicio no disponible",
      "El servicio de transcripción no está disponible en este momento.",
      "SttProviderUnavailable",
    );
  }

  const responseText = await backendResponse.text();
  const retryAfter = backendResponse.headers.get("Retry-After");

  return new Response(responseText, {
    status: backendResponse.status,
    headers: {
      "Cache-Control": "no-store",
      "Content-Type":
        backendResponse.headers.get("Content-Type") ||
        (backendResponse.ok ? "application/json" : "application/problem+json"),
      "X-Content-Type-Options": "nosniff",
      ...(retryAfter ? { "Retry-After": retryAfter } : {}),
    },
  });
}
