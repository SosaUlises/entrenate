/**
 * Ephemeral, session-scoped, user-isolated draft preservation for Global Coach
 * Composer across navigation (/coach/c/[id], /coach/history, /coach/new).
 *
 * Guarantees:
 * - Isolated strictly by (userScope, conversationKey) so drafts NEVER leak across
 *   conversations or users.
 * - Uses memory + sessionStorage (never localStorage, never stores full threads).
 * - Survives in-app navigation and same-tab reloads; cleared on tab close, logout,
 *   conversation deletion, or successful send.
 * - Never auto-submits recovered drafts.
 */

const DRAFT_STORAGE_PREFIX = "entrenate:gc:draft:";
const MAX_STORED_DRAFT_CHARS = 500;

type StoredDraftRecord = {
  conversationKey: string;
  userScope: string | null;
  text: string;
};

const memoryDrafts = new Map<string, StoredDraftRecord>();

function storageKey(conversationKey: string): string {
  return `${DRAFT_STORAGE_PREFIX}${conversationKey}`;
}

function matchesUserScope(
  storedScope: string | null | undefined,
  expectedScope: string | null | undefined,
): boolean {
  if (!expectedScope && !storedScope) return true;
  if (!expectedScope || !storedScope) return false;
  return storedScope === expectedScope;
}

export function readComposerDraft(
  conversationKey: string,
  expectedUserScope?: string | null,
): string {
  if (!conversationKey) return "";

  const mem = memoryDrafts.get(conversationKey);
  if (mem) {
    if (!matchesUserScope(mem.userScope, expectedUserScope)) {
      return "";
    }
    return mem.text;
  }

  try {
    if (typeof window !== "undefined" && window.sessionStorage) {
      const raw = window.sessionStorage.getItem(storageKey(conversationKey));
      if (!raw) return "";
      const parsed = JSON.parse(raw) as Partial<StoredDraftRecord>;
      if (
        parsed.conversationKey === conversationKey &&
        typeof parsed.text === "string" &&
        matchesUserScope(parsed.userScope ?? null, expectedUserScope)
      ) {
        const record: StoredDraftRecord = {
          conversationKey,
          userScope: parsed.userScope ?? null,
          text: parsed.text.slice(0, MAX_STORED_DRAFT_CHARS),
        };
        memoryDrafts.set(conversationKey, record);
        return record.text;
      }
    }
  } catch {
    // Ignore storage read errors safely.
  }

  return "";
}

export function writeComposerDraft(
  conversationKey: string,
  text: string,
  userScope?: string | null,
): void {
  if (!conversationKey) return;

  const bounded = text.slice(0, MAX_STORED_DRAFT_CHARS);
  if (bounded.length === 0) {
    clearComposerDraft(conversationKey);
    return;
  }

  const record: StoredDraftRecord = {
    conversationKey,
    userScope: userScope ?? null,
    text: bounded,
  };
  memoryDrafts.set(conversationKey, record);

  try {
    if (typeof window !== "undefined" && window.sessionStorage) {
      window.sessionStorage.setItem(
        storageKey(conversationKey),
        JSON.stringify(record),
      );
    }
  } catch {
    // Fallback to in-memory buffer only if sessionStorage is unavailable.
  }
}

export function clearComposerDraft(conversationKey: string): void {
  if (!conversationKey) return;
  memoryDrafts.delete(conversationKey);
  try {
    if (typeof window !== "undefined" && window.sessionStorage) {
      window.sessionStorage.removeItem(storageKey(conversationKey));
    }
  } catch {
    // Ignore storage errors safely.
  }
}

export function clearAllComposerDrafts(): void {
  memoryDrafts.clear();
  try {
    if (typeof window !== "undefined" && window.sessionStorage) {
      const keysToRemove: string[] = [];
      for (let i = 0; i < window.sessionStorage.length; i += 1) {
        const key = window.sessionStorage.key(i);
        if (key && key.startsWith(DRAFT_STORAGE_PREFIX)) {
          keysToRemove.push(key);
        }
      }
      for (const key of keysToRemove) {
        window.sessionStorage.removeItem(key);
      }
    }
  } catch {
    // Ignore storage errors safely.
  }
}
