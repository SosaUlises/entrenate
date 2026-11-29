import { env } from "@/lib/env";

type JsonBody =
  | Record<string, unknown>
  | Array<unknown>
  | string
  | number
  | boolean
  | null;

type ProblemDetails = {
  code?: string;
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
  message?: string;
};

type RequestBody = JsonBody | FormData;

type ApiRequestOptions<TBody extends RequestBody | undefined = undefined> = Omit<
  RequestInit,
  "body" | "headers"
> & {
  authToken?: string;
  body?: TBody;
  headers?: HeadersInit;
};

type ApiClientErrorOptions = {
  code: string;
  problemCode?: string;
  details?: unknown;
  problemDetail?: string;
  status?: number;
};

const statusMessages: Record<number, string> = {
  400: "Revisa los datos ingresados.",
  401: "Necesitás iniciar sesión para continuar.",
  403: "No tenés permisos para realizar esta acción.",
  404: "No encontramos el recurso solicitado.",
  409: "No se pudo completar la acción por el estado actual.",
  429: "Demasiados intentos. Esperá unos minutos antes de volver a intentarlo.",
  500: "Ocurrió un error inesperado. Intentalo nuevamente.",
};

export class ApiClientError extends Error {
  readonly code: string;
  readonly problemCode?: string;
  readonly details?: unknown;
  readonly problemDetail?: string;
  readonly status?: number;

  constructor(message: string, options: ApiClientErrorOptions) {
    super(message);
    this.name = "ApiClientError";
    this.code = options.code;
    this.problemCode = options.problemCode;
    this.details = options.details;
    this.problemDetail = options.problemDetail;
    this.status = options.status;
  }
}

export async function apiRequest<
  TResponse,
  TBody extends RequestBody | undefined = undefined,
>(path: string, options: ApiRequestOptions<TBody> = {}): Promise<TResponse> {
  const { authToken, body, headers, ...requestOptions } = options;
  const requestHeaders = new Headers(headers);

  const isFormData = typeof FormData !== "undefined" && body instanceof FormData;

  if (body !== undefined && !isFormData && !requestHeaders.has("Content-Type")) {
    requestHeaders.set("Content-Type", "application/json");
  }

  if (!requestHeaders.has("Accept")) {
    requestHeaders.set("Accept", "application/json");
  }

  if (authToken) {
    requestHeaders.set("Authorization", `Bearer ${authToken}`);
  }

  const requestUrl = buildApiUrl(path);
  let response: Response;

  try {
    response = await fetch(requestUrl, {
      ...requestOptions,
      body: body === undefined ? undefined : isFormData ? body : JSON.stringify(body),
      headers: requestHeaders,
    });
  } catch {
    throw new ApiClientError("No pudimos conectar con la API.", {
      code: "network_error",
    });
  }

  const payload = await parseResponsePayload(response);

  if (!response.ok) {
    throw createApiError(response, payload);
  }

  return payload as TResponse;
}

function buildApiUrl(path: string): string {
  if (!env.apiUrl) {
    throw new ApiClientError("La URL de la API no está configurada.", {
      code: "missing_api_url",
    });
  }

  const baseUrl = env.apiUrl.replace(/\/+$/, "");
  const normalizedPath = path.startsWith("/") ? path : `/${path}`;

  return `${baseUrl}${normalizedPath}`;
}

async function parseResponsePayload(response: Response): Promise<unknown> {
  if (response.status === 204) {
    return undefined;
  }

  const contentType = response.headers.get("Content-Type");

  if (!contentType?.includes("json")) {
    return undefined;
  }

  try {
    return await response.json();
  } catch {
    if (response.ok) {
      throw new ApiClientError("La API devolvió una respuesta inválida.", {
        code: "invalid_response",
        status: response.status,
      });
    }
    return undefined;
  }
}

function createApiError(response: Response, payload: unknown): ApiClientError {
  const problemDetails = getProblemDetails(payload);
  const message =
    statusMessages[response.status] ??
    "No se pudo completar la solicitud.";

  return new ApiClientError(message, {
    code: `http_${response.status}`,
    problemCode: problemDetails?.code,
    details: problemDetails?.errors,
    problemDetail: problemDetails?.detail,
    status: response.status,
  });
}

function getProblemDetails(payload: unknown): ProblemDetails | undefined {
  if (!payload || typeof payload !== "object") {
    return undefined;
  }

  return payload as ProblemDetails;
}
