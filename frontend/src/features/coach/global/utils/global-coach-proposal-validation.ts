import type {
  SessionAdaptationChange,
  SessionAdaptationChangeType,
  SessionAdaptationDiagnostic,
  SessionAdaptationExercise,
  SessionAdaptationFeasibility,
  SessionAdaptationProposalResponse,
} from "../../types/adaptive-training.types";
import type {
  RoutinePlannerDayOrigin,
  RoutinePlannerPrescriptionDiagnosticCode,
  RoutinePlannerProposalDay,
  RoutinePlannerProposalExercise,
  RoutinePlannerProposalResponse,
  RoutinePlannerScheduledDay,
  RoutinePlannerSelectionDiagnosticCode,
  RoutinePlannerSessionFocus,
  RoutinePlannerSessionVariant,
  RoutineProposalFeasibility,
} from "../../types/routine-planner.types";
import type { GlobalCoachProposalDetail } from "../types/global-coach.types";

const ROUTINE_FEASIBILITIES = new Set<string>([
  "Feasible",
  "FeasibleWithWarnings",
  "NotFeasible",
]);

const SCHEDULED_DAYS = new Set<string>([
  "Lunes",
  "Martes",
  "Miercoles",
  "Jueves",
  "Viernes",
  "Sabado",
  "Domingo",
]);

const DAY_ORIGINS = new Set<string>(["Preferred", "Derived"]);

const SESSION_FOCUSES = new Set<string>([
  "FullBody",
  "Upper",
  "Lower",
  "Push",
  "Pull",
  "Legs",
  "CoreCalves",
]);

const SESSION_VARIANTS = new Set<string>(["None", "A", "B", "C"]);

const SELECTION_DIAG_CODES = new Set<string>([
  "ExerciseReusedAcrossVariants",
  "MissingOptionalExercise",
  "MissingRequiredExercise",
]);

const PRESCRIPTION_DIAG_CODES = new Set<string>([
  "ExerciseSetsReducedForDuration",
  "OptionalExerciseRemovedForDuration",
  "SelectionNotFeasible",
  "SessionDurationExceeded",
  "WeeklyVolumeTargetUnreachable",
]);

const ADAPTATION_FEASIBILITIES = new Set<string>([
  "Feasible",
  "FeasibleWithChanges",
  "NotFeasible",
]);

const ADAPTATION_CHANGE_TYPES = new Set<string>([
  "ExerciseSubstituted",
  "OptionalAccessoryRemovedNoSubstitute",
  "RequiredExerciseUnavailable",
  "ExerciseSetsReducedForTime",
  "OptionalAccessoryRemovedForTime",
  "RirIncreased",
  "OptionalAccessorySetsReducedForLighter",
]);

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function asNonEmptyString(value: unknown): string | null {
  if (typeof value !== "string") return null;
  const trimmed = value.trim();
  return trimmed.length > 0 ? trimmed : null;
}

function asNullableString(value: unknown): string | null {
  if (value === null || value === undefined) return null;
  if (typeof value !== "string") return null;
  const trimmed = value.trim();
  return trimmed.length > 0 ? trimmed : null;
}

function asFiniteNumber(value: unknown): number | null {
  return typeof value === "number" && Number.isFinite(value) ? value : null;
}

function asNullableNumber(value: unknown): number | null {
  if (value === null || value === undefined) return null;
  return asFiniteNumber(value);
}

function validateRoutineExercise(raw: unknown): RoutinePlannerProposalExercise | null {
  if (!isRecord(raw)) return null;

  const exerciseId = asNonEmptyString(raw.exerciseId);
  const name = asNonEmptyString(raw.name);
  const code = asNonEmptyString(raw.code);
  const exerciseType = asNonEmptyString(raw.exerciseType) ?? "Compound";
  const movementPattern = asNonEmptyString(raw.movementPattern) ?? "";
  const role = asNonEmptyString(raw.role) ?? "";
  const order = asFiniteNumber(raw.order);
  const sets = asFiniteNumber(raw.sets);
  const minReps = asFiniteNumber(raw.minReps);
  const maxReps = asFiniteNumber(raw.maxReps);
  const minRir = asFiniteNumber(raw.minRir);
  const maxRir = asFiniteNumber(raw.maxRir);
  const restSeconds = asFiniteNumber(raw.restSeconds);

  if (
    !exerciseId ||
    !name ||
    !code ||
    order === null ||
    sets === null ||
    sets < 0 ||
    minReps === null ||
    maxReps === null ||
    minRir === null ||
    maxRir === null ||
    restSeconds === null ||
    restSeconds < 0
  ) {
    return null;
  }

  return {
    code,
    exerciseId,
    exerciseType,
    maxReps,
    maxRir,
    minReps,
    minRir,
    movementPattern,
    name,
    order,
    restSeconds,
    role,
    sets,
  };
}

function validateRoutineDay(raw: unknown): RoutinePlannerProposalDay | null {
  if (!isRecord(raw)) return null;

  const order = asFiniteNumber(raw.order);
  const scheduledDay = asNonEmptyString(raw.scheduledDay);
  const dayOrigin = asNonEmptyString(raw.dayOrigin);
  const focus = asNonEmptyString(raw.focus);
  const variant = asNonEmptyString(raw.variant);
  const estimatedDurationSeconds = asFiniteNumber(raw.estimatedDurationSeconds);
  const targetDurationMinutes = asFiniteNumber(raw.targetDurationMinutes);

  if (
    order === null ||
    !scheduledDay ||
    !SCHEDULED_DAYS.has(scheduledDay) ||
    !dayOrigin ||
    !DAY_ORIGINS.has(dayOrigin) ||
    !focus ||
    !SESSION_FOCUSES.has(focus) ||
    !variant ||
    !SESSION_VARIANTS.has(variant) ||
    estimatedDurationSeconds === null ||
    estimatedDurationSeconds < 0 ||
    targetDurationMinutes === null ||
    targetDurationMinutes < 0 ||
    !Array.isArray(raw.exercises)
  ) {
    return null;
  }

  const exercises: RoutinePlannerProposalExercise[] = [];
  for (const item of raw.exercises) {
    const validated = validateRoutineExercise(item);
    if (!validated) return null;
    exercises.push(validated);
  }

  return {
    dayOrigin: dayOrigin as RoutinePlannerDayOrigin,
    estimatedDurationSeconds,
    exercises,
    focus: focus as RoutinePlannerSessionFocus,
    order,
    scheduledDay: scheduledDay as RoutinePlannerScheduledDay,
    targetDurationMinutes,
    variant: variant as RoutinePlannerSessionVariant,
  };
}

/**
 * Defensive runtime validation for RoutinePlannerProposalResponse contained inside
 * GlobalCoachProposalDetail (deserialized from persisted ReviewablePayloadJson).
 */
export function validateRoutineProposalPayload(
  raw: unknown,
): RoutinePlannerProposalResponse | null {
  if (!isRecord(raw)) return null;

  const proposalId = asNonEmptyString(raw.proposalId);
  const proposalHash = asNonEmptyString(raw.proposalHash);
  const policyVersion = asNonEmptyString(raw.policyVersion);
  const goal = asNonEmptyString(raw.goal);
  const experienceLevel = asNonEmptyString(raw.experienceLevel);
  const feasibility = asNonEmptyString(raw.feasibility);
  const requestedDaysPerWeek = asFiniteNumber(raw.requestedDaysPerWeek);

  if (
    !proposalId ||
    !proposalHash ||
    !policyVersion ||
    !goal ||
    !experienceLevel ||
    !feasibility ||
    !ROUTINE_FEASIBILITIES.has(feasibility) ||
    requestedDaysPerWeek === null ||
    requestedDaysPerWeek < 0 ||
    !Array.isArray(raw.days) ||
    !Array.isArray(raw.weeklyVolumes) ||
    !Array.isArray(raw.selectionDiagnostics) ||
    !Array.isArray(raw.prescriptionDiagnostics)
  ) {
    return null;
  }

  const days: RoutinePlannerProposalDay[] = [];
  for (const rawDay of raw.days) {
    const validatedDay = validateRoutineDay(rawDay);
    if (!validatedDay) return null;
    days.push(validatedDay);
  }

  const weeklyVolumes: RoutinePlannerProposalResponse["weeklyVolumes"] = [];
  for (const rawVol of raw.weeklyVolumes) {
    if (!isRecord(rawVol)) return null;
    const muscleGroup = asNonEmptyString(rawVol.muscleGroup);
    const effectiveSets = asFiniteNumber(rawVol.effectiveSets);
    if (!muscleGroup || effectiveSets === null || effectiveSets < 0) return null;
    weeklyVolumes.push({ effectiveSets, muscleGroup });
  }

  const selectionDiagnostics: RoutinePlannerProposalResponse["selectionDiagnostics"] = [];
  for (const rawDiag of raw.selectionDiagnostics) {
    if (!isRecord(rawDiag)) return null;
    const code = asNonEmptyString(rawDiag.code);
    const dayOrder = asFiniteNumber(rawDiag.dayOrder);
    const slotPosition = asFiniteNumber(rawDiag.slotPosition);
    if (!code || !SELECTION_DIAG_CODES.has(code) || dayOrder === null || slotPosition === null) {
      continue;
    }
    selectionDiagnostics.push({
      code: code as RoutinePlannerSelectionDiagnosticCode,
      dayOrder,
      slotPosition,
    });
  }

  const prescriptionDiagnostics: RoutinePlannerProposalResponse["prescriptionDiagnostics"] = [];
  for (const rawDiag of raw.prescriptionDiagnostics) {
    if (!isRecord(rawDiag)) return null;
    const code = asNonEmptyString(rawDiag.code);
    if (!code || !PRESCRIPTION_DIAG_CODES.has(code)) {
      continue;
    }
    prescriptionDiagnostics.push({
      code: code as RoutinePlannerPrescriptionDiagnosticCode,
      dayOrder: asNullableNumber(rawDiag.dayOrder),
      exerciseCode: asNullableString(rawDiag.exerciseCode),
      movementPattern: asNullableString(rawDiag.movementPattern),
      muscleGroup: asNullableString(rawDiag.muscleGroup),
    });
  }

  return {
    days,
    experienceLevel,
    feasibility: feasibility as RoutineProposalFeasibility,
    goal,
    policyVersion,
    prescriptionDiagnostics,
    proposalHash,
    proposalId,
    requestedDaysPerWeek,
    selectionDiagnostics,
    weeklyVolumes,
  };
}

function validateAdaptationExercise(raw: unknown): SessionAdaptationExercise | null {
  if (!isRecord(raw)) return null;

  const exerciseId = asNonEmptyString(raw.exerciseId);
  const name = asNonEmptyString(raw.name);
  const order = asFiniteNumber(raw.order);
  const sets = asFiniteNumber(raw.sets);
  const minReps = asFiniteNumber(raw.minReps);
  const maxReps = asFiniteNumber(raw.maxReps);
  const minRir = asFiniteNumber(raw.minRir);
  const maxRir = asFiniteNumber(raw.maxRir);
  const restSeconds = asFiniteNumber(raw.restSeconds);

  if (
    !exerciseId ||
    !name ||
    order === null ||
    sets === null ||
    sets < 0 ||
    minReps === null ||
    maxReps === null ||
    minRir === null ||
    maxRir === null ||
    restSeconds === null ||
    restSeconds < 0
  ) {
    return null;
  }

  return {
    exerciseId,
    maxReps,
    maxRir,
    minReps,
    minRir,
    name,
    order,
    restSeconds,
    sets,
  };
}

function validateAdaptationChange(raw: unknown): SessionAdaptationChange | null {
  if (!isRecord(raw)) return null;

  const changeType = asNonEmptyString(raw.changeType);
  const originalExerciseId = asNonEmptyString(raw.originalExerciseId);
  const sourceRoutineExerciseId = asNonEmptyString(raw.sourceRoutineExerciseId);

  if (
    !changeType ||
    !ADAPTATION_CHANGE_TYPES.has(changeType) ||
    !originalExerciseId ||
    !sourceRoutineExerciseId
  ) {
    return null;
  }

  return {
    adaptedExerciseCode: asNullableString(raw.adaptedExerciseCode),
    adaptedExerciseId: asNullableString(raw.adaptedExerciseId),
    adaptedRirMax: asNullableNumber(raw.adaptedRirMax),
    adaptedRirMin: asNullableNumber(raw.adaptedRirMin),
    adaptedSets: asNullableNumber(raw.adaptedSets),
    changeType: changeType as SessionAdaptationChangeType,
    originalExerciseCode: asNullableString(raw.originalExerciseCode),
    originalExerciseId,
    originalRirMax: asNullableNumber(raw.originalRirMax),
    originalRirMin: asNullableNumber(raw.originalRirMin),
    originalSets: asNullableNumber(raw.originalSets),
    reason: asNullableString(raw.reason),
    sourceRoutineExerciseId,
  };
}

function validateAdaptationDiagnostic(raw: unknown): SessionAdaptationDiagnostic | null {
  if (!isRecord(raw)) return null;
  const code = asNonEmptyString(raw.code);
  const message = asNonEmptyString(raw.message);
  const severity = asNonEmptyString(raw.severity);
  if (!code || !message || !severity) return null;
  return { code, message, severity };
}

/**
 * Defensive runtime validation for SessionAdaptationProposalResponse contained inside
 * GlobalCoachProposalDetail (deserialized from persisted ReviewablePayloadJson).
 */
export function validateAdaptationProposalPayload(
  raw: unknown,
): SessionAdaptationProposalResponse | null {
  if (!isRecord(raw)) return null;

  const proposalId = asNonEmptyString(raw.proposalId);
  const proposalHash = asNonEmptyString(raw.proposalHash);
  const policyVersion = asNonEmptyString(raw.policyVersion);
  const feasibility = asNonEmptyString(raw.feasibility);
  const originalDurationSeconds = asFiniteNumber(raw.originalDurationSeconds);
  const adaptedDurationSeconds = asFiniteNumber(raw.adaptedDurationSeconds);

  if (
    !proposalId ||
    !proposalHash ||
    !policyVersion ||
    !feasibility ||
    !ADAPTATION_FEASIBILITIES.has(feasibility) ||
    originalDurationSeconds === null ||
    originalDurationSeconds < 0 ||
    adaptedDurationSeconds === null ||
    adaptedDurationSeconds < 0 ||
    !Array.isArray(raw.originalExercises) ||
    !Array.isArray(raw.adaptedExercises) ||
    !Array.isArray(raw.changes) ||
    !Array.isArray(raw.diagnostics)
  ) {
    return null;
  }

  const originalExercises: SessionAdaptationExercise[] = [];
  for (const item of raw.originalExercises) {
    const validated = validateAdaptationExercise(item);
    if (!validated) return null;
    originalExercises.push(validated);
  }

  const adaptedExercises: SessionAdaptationExercise[] = [];
  for (const item of raw.adaptedExercises) {
    const validated = validateAdaptationExercise(item);
    if (!validated) return null;
    adaptedExercises.push(validated);
  }

  const changes: SessionAdaptationChange[] = [];
  for (const item of raw.changes) {
    const validated = validateAdaptationChange(item);
    if (!validated) return null;
    changes.push(validated);
  }

  const diagnostics: SessionAdaptationDiagnostic[] = [];
  for (const item of raw.diagnostics) {
    const validated = validateAdaptationDiagnostic(item);
    if (!validated) return null;
    diagnostics.push(validated);
  }

  return {
    adaptedDurationSeconds,
    adaptedExercises,
    changes,
    diagnostics,
    feasibility: feasibility as SessionAdaptationFeasibility,
    originalDurationSeconds,
    originalExercises,
    policyVersion,
    proposalHash,
    proposalId,
  };
}

export type ProposalActionPermissions = {
  canConfirm: boolean;
  canCancel: boolean;
  canCheckStatus: boolean;
  canExplicitRetryAfterUncertain: boolean;
};

/**
 * Computes effective UI permissions strictly from the authorized backend detail contract
 * and defensive payload validation. Never enables mutation on invalid payload or non-pending state.
 */
export function getProposalActionPermissions(
  detail: GlobalCoachProposalDetail,
): ProposalActionPermissions {
  const hasValidPayload = !detail.hasInvalidReviewablePayload;
  const isPending = detail.status === "PendienteConfirmacion";
  const isConfirming = detail.status === "Confirmando";
  const isUncertain = detail.status === "ResultadoIncierto";

  return {
    canConfirm: isPending && detail.isConfirmable && detail.isFeasible && hasValidPayload,
    canCancel: isPending,
    canCheckStatus: isConfirming || isUncertain,
    canExplicitRetryAfterUncertain: isUncertain && detail.isFeasible && hasValidPayload,
  };
}

function areAdaptationExercisesEquivalent(
  original: readonly SessionAdaptationExercise[],
  adapted: readonly SessionAdaptationExercise[],
): boolean {
  if (original.length !== adapted.length) return false;
  const sortByOrder = (list: readonly SessionAdaptationExercise[]) =>
    [...list].sort((a, b) => a.order - b.order);
  const origSorted = sortByOrder(original);
  const adaptSorted = sortByOrder(adapted);

  for (let i = 0; i < origSorted.length; i++) {
    const o = origSorted[i];
    const a = adaptSorted[i];
    if (
      o.exerciseId !== a.exerciseId ||
      o.order !== a.order ||
      o.sets !== a.sets ||
      o.minReps !== a.minReps ||
      o.maxReps !== a.maxReps ||
      o.minRir !== a.minRir ||
      o.maxRir !== a.maxRir ||
      o.restSeconds !== a.restSeconds
    ) {
      return false;
    }
  }
  return true;
}

/**
 * Unambiguously determines whether a detailed SessionAdaptationProposalResponse
 * has ZERO modifications compared to the original workout.
 * Never infers equivalence from equal durations alone: checks feasibility,
 * changes.length === 0, duration equality, and deep exercise/prescription equality.
 */
export function isAdaptationProposalWithoutChanges(
  proposal: SessionAdaptationProposalResponse | null | undefined,
): boolean {
  if (!proposal) return false;
  if (proposal.feasibility !== "Feasible") return false;
  if (proposal.changes.length > 0) return false;
  if (proposal.originalDurationSeconds !== proposal.adaptedDurationSeconds) return false;
  return areAdaptationExercisesEquivalent(
    proposal.originalExercises,
    proposal.adaptedExercises,
  );
}

/**
 * Conservatively determines whether a conversation-level GlobalCoachProposalSummary
 * represents a verified no-changes adaptation (explicit "Cambios" === "0",
 * equal estimated durations, feasible, and zero diagnostic warnings).
 * Never treats a missing "Cambios" metric as zero.
 */
export function isSummaryAdaptationWithoutChanges(
  proposal: {
    type: string;
    isFeasible: boolean;
    warnings: readonly string[];
  } | null | undefined,
  metrics: readonly { label: string; value: string }[],
): boolean {
  if (!proposal || proposal.type !== "AdaptacionSesion") return false;
  if (!proposal.isFeasible) return false;
  if (proposal.warnings.length > 0) return false;

  const changesMetric = metrics.find((m) => /^cambios$/i.test(m.label.trim()));
  if (!changesMetric || changesMetric.value.trim() !== "0") return false;

  const orig = metrics.find((m) => /original/i.test(m.label))?.value.trim();
  const adapt = metrics.find((m) => /adaptad/i.test(m.label))?.value.trim();
  if (!orig || !adapt) return false;

  return orig.toLowerCase() === adapt.toLowerCase();
}

/**
 * Maps routine proposal summary metric "Duración estimada" to "Promedio por sesión"
 * (verified in GlobalCoachProposalService.BuildRoutineSummary: Days.Average(...)).
 */
export function formatRoutineProposalMetricLabel(label: string): string {
  if (/^duraci[oó]n estimada$/i.test(label.trim())) {
    return "Promedio por sesión";
  }
  return label;
}

/**
 * Compacts the non-blocking backend planner diagnostic counter warning
 * ("Se registraron N observaciones del planificador para revisar antes de confirmar.")
 * into "N observaciones para revisar" while preserving all other/blocking warnings verbatim.
 */
export function formatCompactProposalWarning(warning: string): string {
  const match = /^Se registraron\s+(\d+)\s+observaciones del planificador para revisar antes de confirmar\.?$/i.exec(
    warning.trim(),
  );
  if (!match) return warning;
  const count = Number(match[1]);
  return count === 1
    ? "1 observación para revisar"
    : `${count} observaciones para revisar`;
}
