import assert from "node:assert/strict";
import fs from "node:fs";
import { registerHooks } from "node:module";
import path from "node:path";
import test from "node:test";
import { fileURLToPath, pathToFileURL } from "node:url";

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const SRC_ROOT = path.resolve(__dirname, "../../../..");

function resolveFileWithExtensions(candidatePath) {
  const candidates = [
    candidatePath,
    `${candidatePath}.ts`,
    `${candidatePath}.tsx`,
    `${candidatePath}.mjs`,
    `${candidatePath}.js`,
    path.join(candidatePath, "index.ts"),
    path.join(candidatePath, "index.tsx"),
  ];
  for (const fullPath of candidates) {
    if (fs.existsSync(fullPath) && fs.statSync(fullPath).isFile()) {
      return pathToFileURL(fullPath).href;
    }
  }
  return null;
}

registerHooks({
  resolve(specifier, context, nextResolve) {
    if (specifier.startsWith("@/")) {
      const target = path.join(SRC_ROOT, specifier.slice(2));
      const resolved = resolveFileWithExtensions(target);
      if (resolved) return { shortCircuit: true, url: resolved };
    }
    if ((specifier.startsWith("./") || specifier.startsWith("../")) && context.parentURL) {
      const parentDir = path.dirname(fileURLToPath(context.parentURL));
      const target = path.resolve(parentDir, specifier);
      const resolved = resolveFileWithExtensions(target);
      if (resolved) return { shortCircuit: true, url: resolved };
    }
    return nextResolve(specifier, context);
  },
});

const {
  getActiveAppNavSection,
  isGlobalCoachConversationPath,
  shouldShowBottomNav,
} = await import("../../../../components/layout/app-navigation.ts");
const {
  DEFAULT_CONVERSATION_TITLE,
  DELETE_CONVERSATION_CONFLICT_COPY,
  dedupeConversationsById,
  formatConversationActivityLabel,
  getConversationDisplayTitle,
  groupConversationsByLocalRecency,
  isSameLocalCalendarDay,
} = await import("../utils/global-coach-history.ts");
const {
  isAllowedHistoryReturnRoute,
  normalizeConversationPage,
  normalizeConversationSummary,
} = await import("../utils/global-coach-validation.ts");
const {
  clearAllComposerDrafts,
  clearComposerDraft,
  readComposerDraft,
  writeComposerDraft,
} = await import("../utils/global-coach-composer-draft.ts");

test("normalizeConversationSummary preserves firstUserMessage and degrades missing/empty to null", () => {
  const withTitle = normalizeConversationSummary({
    conversationId: "a8a117ab-e6d0-400c-8c7f-b64103003c63",
    createdAtUtc: "2026-12-07T15:00:00Z",
    lastActivityAtUtc: "2026-12-07T15:10:00Z",
    lastSequence: 2,
    structuredState: null,
    firstUserMessage: "¿Cómo vengo en press banca? 💪",
  });
  assert.ok(withTitle);
  assert.equal(withTitle.firstUserMessage, "¿Cómo vengo en press banca? 💪");
  assert.equal(getConversationDisplayTitle(withTitle), "¿Cómo vengo en press banca? 💪");

  const empty = normalizeConversationSummary({
    conversationId: "b8a117ab-e6d0-400c-8c7f-b64103003c63",
    createdAtUtc: "2026-12-07T15:00:00Z",
    lastActivityAtUtc: "2026-12-07T15:00:00Z",
    lastSequence: 0,
    structuredState: null,
    firstUserMessage: "   ",
  });
  assert.ok(empty);
  assert.equal(empty.firstUserMessage, null);
  assert.equal(getConversationDisplayTitle(empty), DEFAULT_CONVERSATION_TITLE);
});

test("normalizeConversationPage validates paged contract, deduplicates items, and requires nextCursor when hasMore", () => {
  const page = normalizeConversationPage({
    items: [
      {
        conversationId: "11111111-1111-1111-1111-111111111111",
        createdAtUtc: "2026-12-07T15:00:00Z",
        lastActivityAtUtc: "2026-12-07T15:05:00Z",
        lastSequence: 2,
        structuredState: null,
        firstUserMessage: "Primera",
      },
      {
        conversationId: "11111111-1111-1111-1111-111111111111",
        createdAtUtc: "2026-12-07T15:00:00Z",
        lastActivityAtUtc: "2026-12-07T15:05:00Z",
        lastSequence: 2,
        structuredState: null,
        firstUserMessage: "Duplicada",
      },
      { invalid: true },
    ],
    hasMore: true,
    nextCursor: "opaque-cursor-1",
  });

  assert.ok(page);
  assert.equal(page.items.length, 1);
  assert.equal(page.items[0].firstUserMessage, "Primera");
  assert.equal(page.hasMore, true);
  assert.equal(page.nextCursor, "opaque-cursor-1");

  const missingCursor = normalizeConversationPage({
    items: [],
    hasMore: true,
    nextCursor: null,
  });
  assert.ok(missingCursor);
  assert.equal(missingCursor.hasMore, false);
  assert.equal(missingCursor.nextCursor, null);

  assert.equal(normalizeConversationPage(null), null);
  assert.equal(normalizeConversationPage([]), null);
});

test("dedupeConversationsById keeps first occurrence across concurrent activity shifts", () => {
  const deduped = dedupeConversationsById([
    {
      conversationId: "11111111-1111-1111-1111-111111111111",
      createdAtUtc: "2026-12-07T12:00:00Z",
      lastActivityAtUtc: "2026-12-07T18:00:00Z",
      lastSequence: 4,
      structuredState: null,
      firstUserMessage: "Actualizada",
    },
    {
      conversationId: "22222222-2222-2222-2222-222222222222",
      createdAtUtc: "2026-12-07T11:00:00Z",
      lastActivityAtUtc: "2026-12-07T17:00:00Z",
      lastSequence: 2,
      structuredState: null,
      firstUserMessage: "Otra",
    },
    {
      conversationId: "11111111-1111-1111-1111-111111111111",
      createdAtUtc: "2026-12-07T12:00:00Z",
      lastActivityAtUtc: "2026-12-07T16:00:00Z",
      lastSequence: 3,
      structuredState: null,
      firstUserMessage: "Vieja",
    },
  ]);

  assert.equal(deduped.length, 2);
  assert.equal(deduped[0].firstUserMessage, "Actualizada");
  assert.equal(deduped[1].conversationId, "22222222-2222-2222-2222-222222222222");
});

test("groupConversationsByLocalRecency groups strictly by local calendar day into Hoy and Anteriores", () => {
  const localNow = new Date(2026, 11, 7, 18, 30, 0); // Dec 7, 2026 18:30 local
  const sameLocalMorning = new Date(2026, 11, 7, 8, 15, 0).toISOString();
  const yesterdayLate = new Date(2026, 11, 6, 23, 45, 0).toISOString();

  assert.equal(isSameLocalCalendarDay(sameLocalMorning, localNow), true);
  assert.equal(isSameLocalCalendarDay(yesterdayLate, localNow), false);

  const grouped = groupConversationsByLocalRecency(
    [
      {
        conversationId: "11111111-1111-1111-1111-111111111111",
        createdAtUtc: sameLocalMorning,
        lastActivityAtUtc: sameLocalMorning,
        lastSequence: 1,
        structuredState: null,
        firstUserMessage: "Hoy",
      },
      {
        conversationId: "22222222-2222-2222-2222-222222222222",
        createdAtUtc: yesterdayLate,
        lastActivityAtUtc: yesterdayLate,
        lastSequence: 1,
        structuredState: null,
        firstUserMessage: "Ayer",
      },
    ],
    localNow,
  );

  assert.equal(grouped.today.length, 1);
  assert.equal(grouped.today[0].firstUserMessage, "Hoy");
  assert.equal(grouped.earlier.length, 1);
  assert.equal(grouped.earlier[0].firstUserMessage, "Ayer");

  const todayLabel = formatConversationActivityLabel(sameLocalMorning, localNow);
  assert.match(todayLabel, /^\d{2}:\d{2}$/);
  const yesterdayLabel = formatConversationActivityLabel(yesterdayLate, localNow);
  assert.ok(yesterdayLabel.length > 0 && !/^\d{2}:\d{2}$/.test(yesterdayLabel));
});

test("isAllowedHistoryReturnRoute accepts only /home and /coach/c/<uuid>", () => {
  assert.equal(isAllowedHistoryReturnRoute("/home"), true);
  assert.equal(
    isAllowedHistoryReturnRoute("/coach/c/a8a117ab-e6d0-400c-8c7f-b64103003c63"),
    true,
  );
  assert.equal(isAllowedHistoryReturnRoute("https://evil.example"), false);
  assert.equal(isAllowedHistoryReturnRoute("//evil.example"), false);
  assert.equal(isAllowedHistoryReturnRoute("/coach/c/not-a-uuid"), false);
  assert.equal(isAllowedHistoryReturnRoute("/coach/history?from=/home"), false);
  assert.equal(isAllowedHistoryReturnRoute("/routines"), false);
});

test("global-coach.service.ts preserves legacy limit and supports paged cursor", () => {
  const serviceSource = fs.readFileSync(
    path.resolve("frontend/src/features/coach/global/services/global-coach.service.ts"),
    "utf8",
  );
  assert.match(serviceSource, /listGlobalCoachConversationsPage/);
  assert.match(serviceSource, /params\.set\("paged", "true"\)/);
  assert.match(serviceSource, /params\.set\("cursor"/);
  assert.match(serviceSource, /params\.set\("limit"/);
});

test("app-navigation treats /coach/history and /coach/new as immersive coach routes", () => {
  for (const path of ["/coach/history", "/coach/new"]) {
    assert.equal(isGlobalCoachConversationPath(path), true);
    assert.equal(shouldShowBottomNav(path), false);
    assert.equal(getActiveAppNavSection(path), "coach");
  }
  assert.ok(DELETE_CONVERSATION_CONFLICT_COPY.includes("verificando"));
});

test("GlobalCoachHistoryView verifies uncertain delete outcome authoritatively by conversationId", () => {
  const viewSource = fs.readFileSync(
    path.resolve("frontend/src/features/coach/global/components/history/global-coach-history-view.tsx"),
    "utf8",
  );
  assert.match(viewSource, /getGlobalCoachTurnsAction\(target\.conversationId,\s*\{\s*pageSize:\s*1/s);
  assert.match(viewSource, /verify\.status === "not-found"/);
  assert.match(viewSource, /verify\.status === "ready"/);
});

test("composer drafts are isolated per user and conversation, survive navigation, and clear cleanly", () => {
  clearAllComposerDrafts();

  writeComposerDraft("conv-a", "Borrador privado de A", "user-1");
  writeComposerDraft("new", "Borrador de nueva conversación", "user-1");

  // Isolated across conversations
  assert.equal(readComposerDraft("conv-a", "user-1"), "Borrador privado de A");
  assert.equal(readComposerDraft("conv-b", "user-1"), "");
  assert.equal(readComposerDraft("new", "user-1"), "Borrador de nueva conversación");

  // Isolated across users (user-2 NEVER sees user-1 drafts)
  assert.equal(readComposerDraft("conv-a", "user-2"), "");
  assert.equal(readComposerDraft("new", "user-2"), "");

  // Clear single conversation draft without affecting others
  clearComposerDraft("conv-a");
  assert.equal(readComposerDraft("conv-a", "user-1"), "");
  assert.equal(readComposerDraft("new", "user-1"), "Borrador de nueva conversación");

  // Clear all on logout
  clearAllComposerDrafts();
  assert.equal(readComposerDraft("new", "user-1"), "");
});
