import "server-only";
import { createHmac } from "node:crypto";
import { isIP } from "node:net";
import { headers } from "next/headers";
import { apiRequest } from "@/services/api-client";
import type {
  AuthResponse,
  ChangePasswordRequest,
  CurrentUser,
  ForgotPasswordRequest,
  ForgotPasswordResponse,
  LoginRequest,
  RegisterRequest,
  ResetPasswordRequest,
  ResetPasswordResponse,
} from "../types/auth.types";

export function changePassword(
  authToken: string,
  request: ChangePasswordRequest,
): Promise<void> {
  return apiRequest<void, ChangePasswordRequest>("/api/auth/change-password", {
    authToken,
    body: request,
    cache: "no-store",
    method: "PUT",
  });
}

export function login(request: LoginRequest): Promise<AuthResponse> {
  return postAuth<AuthResponse>("/api/auth/login", request);
}

export function register(request: RegisterRequest): Promise<AuthResponse> {
  return postAuth<AuthResponse>("/api/auth/register", request);
}

export function getCurrentUser(authToken: string): Promise<CurrentUser> {
  return apiRequest<CurrentUser>("/api/auth/me", {
    authToken,
    cache: "no-store",
    method: "GET",
  });
}

export function forgotPassword(
  request: ForgotPasswordRequest,
): Promise<ForgotPasswordResponse> {
  return postAuth<ForgotPasswordResponse>("/api/auth/forgot-password", request);
}

export function resetPassword(
  request: ResetPasswordRequest,
): Promise<ResetPasswordResponse> {
  return postAuth<ResetPasswordResponse>("/api/auth/reset-password", request);
}

type AnonymousAuthRequest = LoginRequest | RegisterRequest | ForgotPasswordRequest | ResetPasswordRequest;

async function postAuth<TResponse>(path: string, body: AnonymousAuthRequest): Promise<TResponse> {
  return apiRequest<TResponse, AnonymousAuthRequest>(path, {
    body,
    cache: "no-store",
    headers: await getSignedClientHeaders(path),
    method: "POST",
  });
}

async function getSignedClientHeaders(path: string): Promise<HeadersInit | undefined> {
  const key = process.env.AUTH_CLIENT_IP_SIGNING_KEY;
  if (process.env.VERCEL !== "1" || !key || Buffer.byteLength(key) < 32) {
    return undefined;
  }

  // Vercel supplies this header at ingress. Never copy client forwarding headers to the API.
  const address = (await headers()).get("x-vercel-forwarded-for")?.trim();
  if (!address || address.includes("%") || !isIP(address)) {
    return undefined;
  }

  const timestamp = Math.floor(Date.now() / 1000);
  const signature = createHmac("sha256", key)
    .update(`${timestamp}\nPOST\n${path}\n${address}`)
    .digest("hex");

  return { "X-Entrenate-Auth-Client": `${address};${timestamp};${signature}` };
}
