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
    if (
      (specifier.startsWith("./") || specifier.startsWith("../")) &&
      context.parentURL?.startsWith("file://")
    ) {
      const parentDir = path.dirname(fileURLToPath(context.parentURL));
      const target = path.resolve(parentDir, specifier);
      const resolved = resolveFileWithExtensions(target);
      if (resolved) return { shortCircuit: true, url: resolved };
    }
    return nextResolve(specifier, context);
  },
});

const nav = await import("../../../../components/layout/app-navigation.ts");
const validation = await import("../utils/global-coach-validation.ts");
const proposalValidation = await import("../utils/global-coach-proposal-validation.ts");

const SAMPLE_ROUTINE_PAYLOAD = {
  proposalId: "11111111-1111-4111-8111-111111111111",
  proposalHash: "hash-routine-1",
  policyVersion: "v1",
  goal: "Hypertrophy",
  experienceLevel: "Beginner",
  feasibility: "Feasible",
  requestedDaysPerWeek: 3,
  days: [
    {
      order: 1,
      scheduledDay: "Lunes",
      dayOrigin: "Preferred",
      focus: "FullBody",
      variant: "A",
      estimatedDurationSeconds: 2700,
      targetDurationMinutes: 60,
      exercises: [
        {
          exerciseId: "22222222-2222-4222-8222-222222222222",
          code: "bench_press",
          name: "Press banca con barra",
          exerciseType: "Compound",
          movementPattern: "HorizontalPush",
          role: "Primary",
          order: 1,
          sets: 3,
          minReps: 8,
          maxReps: 10,
          minRir: 2,
          maxRir: 2,
          restSeconds: 120,
        },
      ],
    },
  ],
  weeklyVolumes: [{ muscleGroup: "Pecho", effectiveSets: 6 }],
  selectionDiagnostics: [],
  prescriptionDiagnostics: [],
};

const SAMPLE_ADAPTATION_PAYLOAD = {
  proposalId: "adapt-1",
  proposalHash: "hash-adapt-1",
  policyVersion: "v1",
  feasibility: "FeasibleWithChanges",
  originalDurationSeconds: 2700,
  adaptedDurationSeconds: 1800,
  originalExercises: [
    {
      exerciseId: "22222222-2222-4222-8222-222222222222",
      name: "Press banca con barra",
      order: 1,
      sets: 4,
      minReps: 8,
      maxReps: 10,
      minRir: 2,
      maxRir: 2,
      restSeconds: 120,
    },
  ],
  adaptedExercises: [
    {
      exerciseId: "22222222-2222-4222-8222-222222222222",
      name: "Press banca con barra",
      order: 1,
      sets: 3,
      minReps: 8,
      maxReps: 10,
      minRir: 2,
      maxRir: 2,
      restSeconds: 90,
    },
  ],
  changes: [
    {
      changeType: "ExerciseSetsReducedForTime",
      originalExerciseId: "22222222-2222-4222-8222-222222222222",
      sourceRoutineExerciseId: "33333333-3333-4333-8333-333333333333",
      originalExerciseCode: "bench_press",
      adaptedExerciseId: "22222222-2222-4222-8222-222222222222",
      adaptedExerciseCode: "bench_press",
      originalSets: 4,
      adaptedSets: 3,
      originalRirMin: 2,
      originalRirMax: 2,
      adaptedRirMin: 2,
      adaptedRirMax: 2,
      reason: "Tiempo limitado",
    },
  ],
  diagnostics: [
    {
      code: "ExerciseSetsReducedForTime",
      message: "Se redujeron series por tiempo.",
      severity: "Info",
    },
  ],
};

function makeRawDetail(overrides = {}) {
  return {
    proposalId: "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa",
    conversationId: "bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb",
    turnId: "cccccccc-cccc-4ccc-8ccc-cccccccccccc",
    type: "PlanificacionRutina",
    externalProposalId: "11111111-1111-4111-8111-111111111111",
    proposalHash: "hash-routine-1",
    status: "PendienteConfirmacion",
    isFeasible: true,
    isConfirmable: true,
    createdAtUtc: "2026-12-07T10:00:00Z",
    expiresAtUtc: "2026-12-07T10:30:00Z",
    createdResourceId: null,
    routineProposal: SAMPLE_ROUTINE_PAYLOAD,
    adaptationProposal: null,
    executionResult: null,
    ...overrides,
  };
}

test("normalizeProposalDetail validates valid routine and adaptation details cleanly", () => {
  const routineDetail = validation.normalizeProposalDetail(makeRawDetail());
  assert.ok(routineDetail);
  assert.equal(routineDetail.hasInvalidReviewablePayload, false);
  assert.equal(routineDetail.isConfirmable, true);
  assert.equal(routineDetail.routineProposal?.days.length, 1);

  const adaptDetail = validation.normalizeProposalDetail(
    makeRawDetail({
      type: "AdaptacionSesion",
      routineProposal: null,
      adaptationProposal: SAMPLE_ADAPTATION_PAYLOAD,
    }),
  );
  assert.ok(adaptDetail);
  assert.equal(adaptDetail.hasInvalidReviewablePayload, false);
  assert.equal(adaptDetail.isConfirmable, true);
  assert.equal(adaptDetail.adaptationProposal?.adaptedExercises.length, 1);
});

test("incompatible or missing reviewable payloads preserve known status and force isConfirmable = false", () => {
  const brokenRoutine = validation.normalizeProposalDetail(
    makeRawDetail({
      routineProposal: { ...SAMPLE_ROUTINE_PAYLOAD, feasibility: "InventedFeasibility" },
    }),
  );
  assert.ok(brokenRoutine);
  assert.equal(brokenRoutine.status, "PendienteConfirmacion");
  assert.equal(brokenRoutine.hasInvalidReviewablePayload, true);
  assert.equal(brokenRoutine.routineProposal, null);
  assert.equal(brokenRoutine.isConfirmable, false);

  const perms = proposalValidation.getProposalActionPermissions(brokenRoutine);
  assert.equal(perms.canConfirm, false);

  const missingAdaptation = validation.normalizeProposalDetail(
    makeRawDetail({
      type: "AdaptacionSesion",
      routineProposal: null,
      adaptationProposal: null,
    }),
  );
  assert.ok(missingAdaptation);
  assert.equal(missingAdaptation.hasInvalidReviewablePayload, true);
  assert.equal(missingAdaptation.isConfirmable, false);
});

test("unknown proposal status degrades neutrally with zero mutation permissions", () => {
  const unknownStatus = validation.normalizeProposalDetail(
    makeRawDetail({ status: "EstadoFuturoDesconocido", isConfirmable: true }),
  );
  assert.ok(unknownStatus);
  assert.equal(unknownStatus.status, "Desconocido");
  assert.equal(unknownStatus.isConfirmable, false);

  const perms = proposalValidation.getProposalActionPermissions(unknownStatus);
  assert.deepEqual(perms, {
    canConfirm: false,
    canCancel: false,
    canCheckStatus: false,
    canExplicitRetryAfterUncertain: false,
  });
});

test("getProposalActionPermissions enforces strict rules across all 8 states including ResultadoIncierto", () => {
  const pending = validation.normalizeProposalDetail(makeRawDetail());
  assert.deepEqual(proposalValidation.getProposalActionPermissions(pending), {
    canConfirm: true,
    canCancel: true,
    canCheckStatus: false,
    canExplicitRetryAfterUncertain: false,
  });

  const confirming = validation.normalizeProposalDetail(
    makeRawDetail({ status: "Confirmando", isConfirmable: false }),
  );
  assert.deepEqual(proposalValidation.getProposalActionPermissions(confirming), {
    canConfirm: false,
    canCancel: false,
    canCheckStatus: true,
    canExplicitRetryAfterUncertain: false,
  });

  const uncertain = validation.normalizeProposalDetail(
    makeRawDetail({ status: "ResultadoIncierto", isConfirmable: false }),
  );
  assert.deepEqual(proposalValidation.getProposalActionPermissions(uncertain), {
    canConfirm: false,
    canCancel: false,
    canCheckStatus: true,
    canExplicitRetryAfterUncertain: true,
  });

  const uncertainInvalidPayload = validation.normalizeProposalDetail(
    makeRawDetail({ status: "ResultadoIncierto", isConfirmable: false, routineProposal: null }),
  );
  assert.equal(
    proposalValidation.getProposalActionPermissions(uncertainInvalidPayload)
      .canExplicitRetryAfterUncertain,
    false,
  );
  assert.equal(
    proposalValidation.getProposalActionPermissions(uncertainInvalidPayload).canCheckStatus,
    true,
  );

  for (const terminalStatus of [
    "Ejecutada",
    "Cancelada",
    "Reemplazada",
    "Desactualizada",
    "Expirada",
  ]) {
    const detail = validation.normalizeProposalDetail(
      makeRawDetail({ status: terminalStatus, isConfirmable: true }),
    );
    assert.deepEqual(proposalValidation.getProposalActionPermissions(detail), {
      canConfirm: false,
      canCancel: false,
      canCheckStatus: false,
      canExplicitRetryAfterUncertain: false,
    });
  }
});

test("malicious executionResult routes are stripped while valid internal routes are preserved", () => {
  const malicious = validation.normalizeProposalDetail(
    makeRawDetail({
      status: "Ejecutada",
      executionResult: {
        createdResourceId: "44444444-4444-4444-8444-444444444444",
        resourceKind: "routine",
        route: "https://evil.example/phish",
        isActiveRoutine: true,
        summary: "Rutina creada",
      },
    }),
  );
  assert.equal(malicious.executionResult, null);

  const valid = validation.normalizeProposalDetail(
    makeRawDetail({
      status: "Ejecutada",
      executionResult: {
        createdResourceId: "44444444-4444-4444-8444-444444444444",
        resourceKind: "routine",
        route: "/routines/44444444-4444-4444-8444-444444444444",
        isActiveRoutine: true,
        summary: "Rutina creada",
      },
    }),
  );
  assert.equal(
    valid.executionResult?.route,
    "/routines/44444444-4444-4444-8444-444444444444",
  );
});

test("app-navigation treats /coach/c/[conversationId]/proposals/[proposalId] as immersive under coach", () => {
  const proposalPath =
    "/coach/c/bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb/proposals/aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa";
  assert.equal(nav.isGlobalCoachConversationPath(proposalPath), true);
  assert.equal(nav.shouldShowBottomNav(proposalPath), false);
  assert.equal(nav.getActiveAppNavSection(proposalPath), "coach");
});

test("adaptation without changes regression matrix never masks real RIR, substitution, set, or feasibility differences", () => {
  const baseExercise = {
    exerciseId: "22222222-2222-4222-8222-222222222222",
    name: "Press banca con barra",
    order: 1,
    sets: 3,
    minReps: 8,
    maxReps: 10,
    minRir: 2,
    maxRir: 2,
    restSeconds: 120,
  };

  // 1. Equal duration + 0 verified changes + identical exercises -> true
  const exactNoChanges = {
    ...SAMPLE_ADAPTATION_PAYLOAD,
    feasibility: "Feasible",
    originalDurationSeconds: 1260,
    adaptedDurationSeconds: 1260,
    originalExercises: [baseExercise],
    adaptedExercises: [{ ...baseExercise }],
    changes: [],
    diagnostics: [],
  };
  assert.equal(proposalValidation.isAdaptationProposalWithoutChanges(exactNoChanges), true);

  // 2. Equal duration with RIR change -> false!
  assert.equal(
    proposalValidation.isAdaptationProposalWithoutChanges({
      ...exactNoChanges,
      adaptedExercises: [{ ...baseExercise, minRir: 3, maxRir: 3 }],
    }),
    false,
  );

  // 3. Equal duration with substitution -> false!
  assert.equal(
    proposalValidation.isAdaptationProposalWithoutChanges({
      ...exactNoChanges,
      adaptedExercises: [{ ...baseExercise, exerciseId: "99999999-9999-4999-8999-999999999999" }],
    }),
    false,
  );

  // 4. Reduced duration with real changes -> false!
  assert.equal(
    proposalValidation.isAdaptationProposalWithoutChanges(SAMPLE_ADAPTATION_PAYLOAD),
    false,
  );

  // 5. Summary with missing "Cambios" metric -> NEVER inferred as zero!
  assert.equal(
    proposalValidation.isSummaryAdaptationWithoutChanges(
      { type: "AdaptacionSesion", isFeasible: true, warnings: [] },
      [
        { label: "Original est.", value: "~21 min" },
        { label: "Adaptada est.", value: "~21 min" },
        { label: "Ejercicios", value: "4" },
      ],
    ),
    false,
  );

  // 6. Summary with explicit "Cambios" = "0", equal durations, feasible, 0 warnings -> true
  assert.equal(
    proposalValidation.isSummaryAdaptationWithoutChanges(
      { type: "AdaptacionSesion", isFeasible: true, warnings: [] },
      [
        { label: "Original est.", value: "~21 min" },
        { label: "Adaptada est.", value: "~21 min" },
        { label: "Ejercicios", value: "4" },
        { label: "Cambios", value: "0" },
      ],
    ),
    true,
  );

  // 7. NotFeasible -> false!
  assert.equal(
    proposalValidation.isAdaptationProposalWithoutChanges({
      ...exactNoChanges,
      feasibility: "NotFeasible",
    }),
    false,
  );
  assert.equal(
    proposalValidation.isSummaryAdaptationWithoutChanges(
      { type: "AdaptacionSesion", isFeasible: false, warnings: [] },
      [
        { label: "Original est.", value: "~21 min" },
        { label: "Adaptada est.", value: "~21 min" },
        { label: "Cambios", value: "0" },
      ],
    ),
    false,
  );
});

test("routine duration metric label and compact non-blocking planner warning preserve semantics", () => {
  assert.equal(
    proposalValidation.formatRoutineProposalMetricLabel("Duración estimada"),
    "Promedio por sesión",
  );
  assert.equal(
    proposalValidation.formatRoutineProposalMetricLabel("Series totales"),
    "Series totales",
  );

  assert.equal(
    proposalValidation.formatCompactProposalWarning(
      "Se registraron 6 observaciones del planificador para revisar antes de confirmar.",
    ),
    "6 observaciones para revisar",
  );
  assert.equal(
    proposalValidation.formatCompactProposalWarning(
      "Se registraron 1 observaciones del planificador para revisar antes de confirmar.",
    ),
    "1 observación para revisar",
  );
  // Blocking warning is preserved verbatim, never reduced to a counter
  const blocking = "La propuesta no es viable con la configuración actual y no puede confirmarse.";
  assert.equal(proposalValidation.formatCompactProposalWarning(blocking), blocking);
});
