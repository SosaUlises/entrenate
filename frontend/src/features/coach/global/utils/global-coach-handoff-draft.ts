/**
 * Transient, TTL-bounded, user-scoped handoff for passing the initial user message
 * from Coach Home (/home) to the immersive conversation route (/coach/c/[conversationId])
 * WITHOUT placing private user messages in URL query parameters and WITHOUT
 * persisting conversations in localStorage.
 *
 * Lifecycle:
 * - stageInitialTurnHandoff() writes to memory + sessionStorage with a 5-minute TTL and optional userScope.
 * - peekInitialTurnHandoff() reads without deleting, so if the send fails or the page reloads
 *   mid-transition, the message and stable clientTurnId remain recoverable.
 * - clearInitialTurnHandoff() deletes the handoff only after the turn is confirmed by the backend
 *   or explicitly abandoned.
 * - clearAllInitialTurnHandoffs() clears every pending draft on logout / user switch.
 */

export const GLOBAL_COACH_HANDOFF_TTL_MS = 5 * 60 * 1000;

export type GlobalCoachInitialTurnHandoff = {
  conversationId: string;
  clientTurnId: string;
  message: string;
  createdAtMs: number;
  userScope?: string | null;
};

export type StageInitialTurnHandoffInput = {
  conversationId: string;
  clientTurnId: string;
  message: string;
  userScope?: string | null;
  createdAtMs?: number;
};

const STORAGE_PREFIX = "entrenate:gc:init:";
const memoryBuffer = new Map<string, GlobalCoachInitialTurnHandoff>();

function isExpired(createdAtMs: number, nowMs: number): boolean {
  return !Number.isFinite(createdAtMs) || nowMs - createdAtMs > GLOBAL_COACH_HANDOFF_TTL_MS;
}

function matchesUserScope(
  storedScope: string | null | undefined,
  expectedScope: string | null | undefined,
): boolean {
  if (!expectedScope && !storedScope) return true;
  if (!expectedScope || !storedScope) return false;
  return storedScope === expectedScope;
}

function removeFromSessionStorage(conversationId: string): void {
  try {
    if (typeof window !== "undefined" && window.sessionStorage) {
      window.sessionStorage.removeItem(`${STORAGE_PREFIX}${conversationId}`);
    }
  } catch {
    // Ignore storage access errors safely.
  }
}

export function stageInitialTurnHandoff(input: StageInitialTurnHandoffInput): void {
  const entry: GlobalCoachInitialTurnHandoff = {
    conversationId: input.conversationId,
    clientTurnId: input.clientTurnId,
    message: input.message,
    createdAtMs: input.createdAtMs ?? Date.now(),
    userScope: input.userScope ?? null,
  };

  memoryBuffer.set(entry.conversationId, entry);
  try {
    if (typeof window !== "undefined" && window.sessionStorage) {
      window.sessionStorage.setItem(
        `${STORAGE_PREFIX}${entry.conversationId}`,
        JSON.stringify(entry),
      );
    }
  } catch {
    // Fallback to in-memory buffer only if sessionStorage is unavailable.
  }
}

export function peekInitialTurnHandoff(
  conversationId: string,
  expectedUserScope?: string | null,
  nowMs: number = Date.now(),
): GlobalCoachInitialTurnHandoff | null {
  let candidate: GlobalCoachInitialTurnHandoff | null =
    memoryBuffer.get(conversationId) ?? null;

  if (!candidate) {
    try {
      if (typeof window !== "undefined" && window.sessionStorage) {
        const raw = window.sessionStorage.getItem(`${STORAGE_PREFIX}${conversationId}`);
        if (raw) {
          const parsed = JSON.parse(raw) as Partial<GlobalCoachInitialTurnHandoff>;
          if (
            parsed.conversationId === conversationId &&
            typeof parsed.clientTurnId === "string" &&
            parsed.clientTurnId.trim().length > 0 &&
            typeof parsed.message === "string" &&
            parsed.message.trim().length > 0 &&
            typeof parsed.createdAtMs === "number"
          ) {
            candidate = {
              conversationId: parsed.conversationId,
              clientTurnId: parsed.clientTurnId,
              message: parsed.message,
              createdAtMs: parsed.createdAtMs,
              userScope: typeof parsed.userScope === "string" ? parsed.userScope : null,
            };
            memoryBuffer.set(conversationId, candidate);
          } else {
            removeFromSessionStorage(conversationId);
          }
        }
      }
    } catch {
      // Ignore storage read/parse errors safely.
    }
  }

  if (!candidate) return null;

  if (
    isExpired(candidate.createdAtMs, nowMs) ||
    !matchesUserScope(candidate.userScope, expectedUserScope)
  ) {
    clearInitialTurnHandoff(conversationId);
    return null;
  }

  return candidate;
}

export function clearInitialTurnHandoff(conversationId: string): void {
  memoryBuffer.delete(conversationId);
  removeFromSessionStorage(conversationId);
}

export function clearAllInitialTurnHandoffs(): void {
  memoryBuffer.clear();
  try {
    if (typeof window !== "undefined" && window.sessionStorage) {
      const keysToRemove: string[] = [];
      for (let i = 0; i < window.sessionStorage.length; i += 1) {
        const key = window.sessionStorage.key(i);
        if (key && key.startsWith(STORAGE_PREFIX)) {
          keysToRemove.push(key);
        }
      }
      for (const key of keysToRemove) {
        window.sessionStorage.removeItem(key);
      }
    }
  } catch {
    // Ignore storage access errors safely.
  }
}
