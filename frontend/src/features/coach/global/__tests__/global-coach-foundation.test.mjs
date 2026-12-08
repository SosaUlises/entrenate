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
      if (resolved) {
        return { shortCircuit: true, url: resolved };
      }
    }

    if (
      (specifier.startsWith("./") || specifier.startsWith("../")) &&
      context.parentURL?.startsWith("file://")
    ) {
      const parentDir = path.dirname(fileURLToPath(context.parentURL));
      const target = path.resolve(parentDir, specifier);
      const resolved = resolveFileWithExtensions(target);
      if (resolved) {
        return { shortCircuit: true, url: resolved };
      }
    }

    return nextResolve(specifier, context);
  },
});

const validation = await import("../utils/global-coach-validation.ts");
const errors = await import("../utils/global-coach-errors.ts");
const handoffDraft = await import("../utils/global-coach-handoff-draft.ts");
const service = await import("../services/global-coach.service.ts");
const apiClient = await import("@/services/api-client.ts");
const appNav = await import("@/components/layout/app-navigation.ts");
const homeSuggestions = await import("@/features/home/home-coach-suggestions.ts");

const VALID_UUID_1 = "11111111-2222-3333-4444-555555555555";
const VALID_UUID_2 = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";

test("handoff route allowlist accepts only verified internal routes and rejects unsafe routes", () => {
  const allowed = [
    "/profile",
    "/routines",
    `/routines/${VALID_UUID_1}`,
    "/coach/routines",
    "/training",
    "/history",
    `/history/${VALID_UUID_2}`,
  ];
  for (const route of allowed) {
    assert.equal(
      validation.isAllowedGlobalCoachRoute(route),
      true,
      `Expected route to be allowed: ${route}`,
    );
  }

  const rejected = [
    "",
    "https://evil.example/profile",
    "http://localhost:3000/routines",
    "//evil.example/routines",
    "javascript:alert(1)",
    "/routines/not-a-uuid",
    "/routines/11111111-2222-3333-4444-555555555555/edit",
    "/history/../../profile",
    "/profile?redirect=https://evil.example",
    "/routines#section",
    "/admin",
    "/api/coach/global/conversations",
    "\\profile",
  ];
  for (const route of rejected) {
    assert.equal(
      validation.isAllowedGlobalCoachRoute(route),
      false,
      `Expected route to be rejected: ${route}`,
    );
  }
});

test("parsePersistedTurnPayload handles valid, malformed, and unknown schemaVersion payloads safely", () => {
  const validJson = JSON.stringify({
    schemaVersion: 1,
    structuredContent: {
      schemaVersion: 1,
      kind: "routine_summary",
      title: "Tu rutina actual",
      subtitle: "4 días",
      metrics: [{ label: "Días", value: "4" }],
      highlights: ["Empuje / Tirón"],
    },
    clarification: {
      code: "select_exercise",
      question: "¿Sobre qué ejercicio querés consultar?",
      options: ["Sentadilla", "Press banca"],
    },
    handoff: {
      target: "routines",
      label: "Ver rutina",
      route: `/routines/${VALID_UUID_1}`,
    },
    proposal: {
      proposalId: VALID_UUID_2,
      conversationId: VALID_UUID_1,
      type: "PlanificacionRutina",
      status: "PendienteConfirmacion",
      isFeasible: true,
      isConfirmable: true,
      title: "Rutina de 3 días",
      metrics: [{ label: "Frecuencia", value: "3 días" }],
      highlights: ["Full Body"],
      warnings: [],
      expiresAtUtc: "2026-12-04T00:00:00Z",
      createdResourceId: null,
    },
  });

  const ok = validation.parsePersistedTurnPayload(validJson);
  assert.equal(ok.invalid, false);
  assert.equal(ok.payload?.structuredContent?.kind, "routine_summary");
  assert.equal(ok.payload?.handoff?.route, `/routines/${VALID_UUID_1}`);
  assert.equal(ok.payload?.proposal?.isConfirmable, true);

  // Malformed JSON
  const malformed = validation.parsePersistedTurnPayload("{bad json");
  assert.equal(malformed.invalid, true);
  assert.equal(malformed.payload, null);

  // Unknown schemaVersion
  const futureSchema = validation.parsePersistedTurnPayload(
    JSON.stringify({ schemaVersion: 99, structuredContent: { schemaVersion: 99, kind: "routine_summary", title: "X" } }),
  );
  assert.equal(futureSchema.invalid, true);
  assert.equal(futureSchema.payload, null);

  // Malicious handoff route dropped without crashing the turn
  const maliciousHandoff = validation.parsePersistedTurnPayload(
    JSON.stringify({
      schemaVersion: 1,
      handoff: { target: "external", label: "Click", route: "https://evil.example" },
    }),
  );
  assert.equal(maliciousHandoff.invalid, true);
  assert.equal(maliciousHandoff.payload?.handoff, null);
});

test("normalizeProposalSummary never marks non-pending, infeasible, or unknown-status proposals confirmable", () => {
  const executed = validation.normalizeProposalSummary({
    proposalId: VALID_UUID_2,
    conversationId: VALID_UUID_1,
    type: "PlanificacionRutina",
    status: "Ejecutada",
    isFeasible: true,
    isConfirmable: true, // even if wire falsely says true, frontend enforces PendienteConfirmacion
    title: "Rutina",
    expiresAtUtc: "2026-12-04T00:00:00Z",
  });
  assert.equal(executed?.status, "Ejecutada");
  assert.equal(executed?.isConfirmable, false);

  const uncertain = validation.normalizeProposalSummary({
    proposalId: VALID_UUID_2,
    conversationId: VALID_UUID_1,
    type: "AdaptacionSesion",
    status: "ResultadoIncierto",
    isFeasible: true,
    isConfirmable: true,
    title: "Adaptación",
    expiresAtUtc: "2026-12-04T00:00:00Z",
  });
  assert.equal(uncertain?.status, "ResultadoIncierto");
  assert.equal(uncertain?.isConfirmable, false);

  const unknownStatus = validation.normalizeProposalSummary({
    proposalId: VALID_UUID_2,
    conversationId: VALID_UUID_1,
    type: "PlanificacionRutina",
    status: "EstadoDesconocidoFuturo",
    isFeasible: true,
    isConfirmable: true,
    title: "Rutina",
    expiresAtUtc: "2026-12-04T00:00:00Z",
  });
  assert.equal(unknownStatus, null);
});

test("mergeGlobalCoachTurns deduplicates by turnId/clientTurnId, sorts by sequence, and updates hydrated proposal state", () => {
  const existing = [
    validation.normalizeRawTurn({
      turnId: "t-2",
      conversationId: VALID_UUID_1,
      clientTurnId: "c-2",
      sequence: 2,
      userMessage: "Creame una rutina",
      coachResponse: "Propuesta lista",
      status: 2,
      createdAtUtc: "2026-12-03T10:01:00Z",
      structuredPayloadJson: JSON.stringify({
        schemaVersion: 1,
        proposal: {
          proposalId: VALID_UUID_2,
          conversationId: VALID_UUID_1,
          type: "PlanificacionRutina",
          status: "PendienteConfirmacion",
          isFeasible: true,
          isConfirmable: true,
          title: "Rutina 3 días",
          expiresAtUtc: "2026-12-04T00:00:00Z",
        },
      }),
    }),
  ];

  const incoming = [
    validation.normalizeRawTurn({
      turnId: "t-1",
      conversationId: VALID_UUID_1,
      clientTurnId: "c-1",
      sequence: 1,
      userMessage: "Hola",
      coachResponse: "Hola, ¿en qué te ayudo?",
      status: 2,
      createdAtUtc: "2026-12-03T10:00:00Z",
    }),
    // Updated snapshot for turn 2 with live hydrated proposal status Ejecutada
    validation.normalizeRawTurn({
      turnId: "t-2",
      conversationId: VALID_UUID_1,
      clientTurnId: "c-2",
      sequence: 2,
      userMessage: "Creame una rutina",
      coachResponse: "Propuesta lista",
      status: 2,
      createdAtUtc: "2026-12-03T10:01:00Z",
      structuredPayloadJson: JSON.stringify({
        schemaVersion: 1,
        proposal: {
          proposalId: VALID_UUID_2,
          conversationId: VALID_UUID_1,
          type: "PlanificacionRutina",
          status: "Ejecutada",
          isFeasible: true,
          isConfirmable: false,
          title: "Rutina 3 días",
          expiresAtUtc: "2026-12-04T00:00:00Z",
          createdResourceId: VALID_UUID_1,
        },
      }),
    }),
  ];

  const merged = validation.mergeGlobalCoachTurns(existing, incoming);
  assert.equal(merged.length, 2);
  assert.deepEqual(
    merged.map((t) => t.sequence),
    [1, 2],
  );
  assert.equal(merged[1].proposal?.status, "Ejecutada");
  assert.equal(merged[1].proposal?.isConfirmable, false);
});

test("createClientTurnId generates distinct non-empty IDs <= 64 chars", () => {
  const id1 = validation.createClientTurnId();
  const id2 = validation.createClientTurnId();
  assert.ok(id1.length > 0 && id1.length <= 64);
  assert.ok(id2.length > 0 && id2.length <= 64);
  assert.notEqual(id1, id2);
});

test("initial turn handoff is recoverable until cleared, enforces TTL and userScope isolation", () => {
  const now = 1_700_000_000_000;
  handoffDraft.stageInitialTurnHandoff({
    conversationId: VALID_UUID_1,
    clientTurnId: "gc-init-1",
    message: "¿Cómo vengo en sentadilla?",
    userScope: "user-a",
    createdAtMs: now,
  });

  // Different conversationId returns null
  assert.equal(handoffDraft.peekInitialTurnHandoff(VALID_UUID_2, "user-a", now), null);

  // Peeking does not destroy the draft before backend confirmation
  const first = handoffDraft.peekInitialTurnHandoff(VALID_UUID_1, "user-a", now + 1000);
  assert.equal(first?.clientTurnId, "gc-init-1");
  assert.equal(first?.message, "¿Cómo vengo en sentadilla?");

  const second = handoffDraft.peekInitialTurnHandoff(VALID_UUID_1, "user-a", now + 2000);
  assert.equal(second?.clientTurnId, "gc-init-1");

  // Different userScope cannot recover another user's draft and clears it
  assert.equal(handoffDraft.peekInitialTurnHandoff(VALID_UUID_1, "user-b", now + 2000), null);
  assert.equal(handoffDraft.peekInitialTurnHandoff(VALID_UUID_1, "user-a", now + 2000), null);

  // Expired draft is rejected and cleared
  handoffDraft.stageInitialTurnHandoff({
    conversationId: VALID_UUID_1,
    clientTurnId: "gc-init-2",
    message: "Hola",
    userScope: "user-a",
    createdAtMs: now,
  });
  assert.equal(
    handoffDraft.peekInitialTurnHandoff(
      VALID_UUID_1,
      "user-a",
      now + handoffDraft.GLOBAL_COACH_HANDOFF_TTL_MS + 1,
    ),
    null,
  );

  // Explicit clear removes the draft
  handoffDraft.stageInitialTurnHandoff({
    conversationId: VALID_UUID_1,
    clientTurnId: "gc-init-3",
    message: "Hola",
    userScope: "user-a",
    createdAtMs: now,
  });
  handoffDraft.clearInitialTurnHandoff(VALID_UUID_1);
  assert.equal(handoffDraft.peekInitialTurnHandoff(VALID_UUID_1, "user-a", now), null);
});

test("Global Coach API paths exclusively target /api/coach/global/ endpoints", () => {
  const paths = [
    service.GLOBAL_COACH_API_PATHS.conversations(),
    service.GLOBAL_COACH_API_PATHS.listConversations(10),
    service.GLOBAL_COACH_API_PATHS.conversation(VALID_UUID_1),
    service.GLOBAL_COACH_API_PATHS.turns(VALID_UUID_1, { pageSize: 20, beforeSequence: 5 }),
    service.GLOBAL_COACH_API_PATHS.proposal(VALID_UUID_1, VALID_UUID_2),
    service.GLOBAL_COACH_API_PATHS.confirmProposal(VALID_UUID_1, VALID_UUID_2),
    service.GLOBAL_COACH_API_PATHS.cancelProposal(VALID_UUID_1, VALID_UUID_2),
  ];

  for (const endpointPath of paths) {
    assert.ok(
      endpointPath.startsWith("/api/coach/global/"),
      `Unexpected non-global endpoint path: ${endpointPath}`,
    );
  }

  assert.equal(
    service.GLOBAL_COACH_API_PATHS.turns(VALID_UUID_1, { pageSize: 20, beforeSequence: 5 }),
    `/api/coach/global/conversations/${VALID_UUID_1}/turns?pageSize=20&beforeSequence=5`,
  );
});

test("mapGlobalCoachError maps HTTP, provider, conflict, and network errors cleanly without raw leaks", () => {
  const { ApiClientError } = apiClient;

  assert.equal(
    errors.mapGlobalCoachError(new ApiClientError("raw", { code: "http_400", status: 400 })).kind,
    "validation",
  );
  assert.equal(
    errors.mapGlobalCoachError(new ApiClientError("raw", { code: "http_401", status: 401 })).kind,
    "unauthenticated",
  );
  assert.equal(
    errors.mapGlobalCoachError(new ApiClientError("raw", { code: "http_404", status: 404 })).kind,
    "not_found",
  );

  const conflict = errors.mapGlobalCoachError(
    new ApiClientError("raw", {
      code: "http_409",
      status: 409,
    }),
  );
  assert.equal(conflict.kind, "conflict");
  assert.equal(conflict.retryable, true);
  assert.ok(!conflict.message.includes("raw"));

  assert.equal(
    errors.mapGlobalCoachError(new ApiClientError("raw", { code: "http_429", status: 429 })).kind,
    "rate_limited",
  );
  assert.equal(
    errors.mapGlobalCoachError(
      new ApiClientError("raw", {
        code: "http_503",
        status: 503,
        problemCode: "ProviderRateLimited",
      }),
    ).kind,
    "provider_busy",
  );
  assert.equal(
    errors.mapGlobalCoachError(new ApiClientError("raw", { code: "http_504", status: 504 })).kind,
    "provider_timeout",
  );
  assert.equal(
    errors.mapGlobalCoachError(new ApiClientError("raw", { code: "http_503", status: 503 })).kind,
    "provider_unavailable",
  );
  assert.equal(
    errors.mapGlobalCoachError(new ApiClientError("raw", { code: "network_error" })).kind,
    "network",
  );
  assert.equal(
    errors.mapGlobalCoachError(new ApiClientError("raw", { code: "invalid_response" })).kind,
    "invalid_payload",
  );
});

test("app-navigation treats /coach/c/[conversationId] as immersive (no bottom nav) under coach section", () => {
  const convPath = `/coach/c/${VALID_UUID_1}`;
  assert.equal(appNav.isGlobalCoachConversationPath(convPath), true);
  assert.equal(appNav.shouldShowBottomNav(convPath), false);
  assert.equal(appNav.getActiveAppNavSection(convPath), "coach");

  // Existing routes remain unaffected
  assert.equal(appNav.shouldShowBottomNav("/home"), true);
  assert.equal(appNav.shouldShowBottomNav("/routines"), true);
  assert.equal(appNav.shouldShowBottomNav("/coach/routines"), true);
  assert.equal(appNav.shouldShowBottomNav("/training"), false);
});

test("Home V2 prompt suggestions stay within 3 items, <= 500 chars, and avoid internal module jargon", () => {
  const sets = [
    homeSuggestions.NO_ROUTINES_PROMPT_SUGGESTIONS,
    homeSuggestions.ROUTINES_AVAILABLE_PROMPT_SUGGESTIONS,
    homeSuggestions.ACTIVE_SESSION_PROMPT_SUGGESTIONS,
  ];
  const forbiddenTerms = /Routine Planner|Adaptive Training|Progress Coach|Post-Session|Live Coach|Global Coach/i;

  for (const list of sets) {
    assert.ok(list.length >= 1 && list.length <= 3);
    for (const item of list) {
      assert.ok(item.label.trim().length > 0);
      assert.ok(item.message.trim().length > 0 && item.message.length <= 500);
      assert.equal(forbiddenTerms.test(item.label), false);
      assert.equal(forbiddenTerms.test(item.message), false);
    }
  }
});

test("normalizeConversationSummary accepts exact backend GlobalCoachConversationSummaryDto with lastSequence", () => {
  const normalized = validation.normalizeConversationSummary({
    conversationId: VALID_UUID_1,
    createdAtUtc: "2026-12-04T11:00:00Z",
    lastActivityAtUtc: "2026-12-04T11:00:00Z",
    lastSequence: 0,
    structuredState: null,
  });
  assert.deepEqual(normalized, {
    conversationId: VALID_UUID_1,
    createdAtUtc: "2026-12-04T11:00:00Z",
    lastActivityAtUtc: "2026-12-04T11:00:00Z",
    lastSequence: 0,
    structuredState: null,
    firstUserMessage: null,
  });
});
