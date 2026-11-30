# Entrenate Coach — Longitudinal Training Intelligence (LTI)

## 1. Vision

Longitudinal Training Intelligence (LTI) closes Entrenate's training feedback
loop using real, structured training history and deterministic rules:

```text
Plan
→ Train
→ Log
→ Analyze
→ Learn from history
→ Improve future decisions
```

All intelligence capabilities preserve Entrenate Coach's core principle:

```text
Real data
→ structured evidence
→ deterministic engines
→ structured decision
→ explanation / natural-language interaction
```

LTI does **not** introduce Machine Learning, embeddings, vector databases,
persistent conversational memory, external AI decision-making, or new
providers.

## 2. Roadmap

- **LTI 1.0 — Historical Training Evidence** *(implemented)*
- **LTI 1.1 — Longitudinal Performance Analysis** *(planned)*
- **LTI 1.2 — Training Pattern Detection** *(planned)*
- **LTI 1.3 — History-Aware Routine Planner** *(planned)*
- **LTI 1.4 — History-Aware Adaptive Training** *(planned)*
- **LTI 1.5 — Intelligence Transparency & Closure** *(planned)*

Only LTI 1.0 is implemented in the current scope. Future blocks remain
specification-level roadmap items.

## 3. LTI 1.0 Scope — Historical Training Evidence

LTI 1.0 establishes a single canonical, deterministic interpretation of
historical per-set training evidence inside `Entrenate.Application.Coach.Evidence`,
shared by **Progress Coach** and **Post-Session Coach**.

It resolves the semantic divergence where `Post-Session Coach` evaluated sets
against per-set historical snapshots persisted on `SerieEntrenamiento`, while
`Progress Coach` previously evaluated every set against the final
`EjercicioSesion` prescription (which could have been adapted mid-session by
Live Coach V1.2).

No database schema changes, no EF Core migrations, and no public HTTP contract
changes are introduced by LTI 1.0.

## 4. Canonical Evidence Semantics

Each completed set is evaluated through `HistoricalSetEvidenceEvaluator` into a
pure read model (`HistoricalSetEvidence`) that separates:

1. **Identity & real performance:** `ExerciseId`, `SessionId`,
   `ExerciseSessionId`, `SessionStartedAtUtc`, `SetId`, `SetNumber`, `Weight`,
   `Repetitions`, `Rir`, `IsPlannedSet`, and `IsValidSet`.
2. **Applicable historical target & provenance (`HistoricalSetTarget`):**
   `MinReps`, `MaxReps`, `MinRir`, `MaxRir`, and `HistoricalTargetProvenance`.
3. **Evaluation against the target:**
   - `HistoricalRepetitionEvaluation`: `NotEvaluable`, `BelowTarget`
     (`Reps < MinReps`), `WithinTarget` (`MinReps <= Reps <= MaxReps`),
     `AboveTarget` (`Reps > MaxReps`), plus `ReachedUpperRepetitionTarget`
     (`Reps >= MaxReps`) and `RepetitionShortfall`.
   - `HistoricalEffortEvaluation`: `NotEvaluable`, `HarderThanTarget`
     (`Rir < MinRir`), `OnTarget` (`MinRir <= Rir <= MaxRir`),
     `EasierThanTarget` (`Rir > MaxRir`), plus `RirShortfall`.

Key invariants:
- `Rir == null` always evaluates as `HistoricalEffortEvaluation.NotEvaluable`
  (`RirClassification.Unknown` in Progress Coach), never as `RIR 0`.
- Incomplete or invalid sets (failing `SerieEntrenamiento.EstaRealmenteCompletada()`
  invariants) are marked `IsValidSet = false` and `IsEvaluable = false`.
- Zero external load (`Weight == 0`) preserves bodyweight semantics and never
  drives external load recommendations.
- Exercise omissions are never interpreted as failed sets; real sets completed
  before omission remain in history.
- Active (`EnCurso`) and cancelled (`Cancelada`) sessions remain excluded as
  primary progression evidence.

## 5. Snapshot Precedence & Legacy Policy

Target resolution follows a strict, deterministic precedence:

1. **`PersistedSetSnapshot`**: When `SerieEntrenamiento` has persisted snapshot
   fields (`RepeticionesObjetivoMinimas`, `RepeticionesObjetivoMaximas`,
   `RirObjetivoMinimo`, `RirObjetivoMaximo`), those exact values are used.
   This applies to both planned sets and extra sets with recorded targets.
   Partial/incomplete snapshots are handled conservatively without fabricating
   missing components from `EjercicioSesion`.
2. **`ExerciseSessionFallback`**: When a **planned** set (`1 <= SetNumber <= SeriesObjetivo`)
   has no individual persisted snapshot (legacy data recorded before snapshot
   persistence existed), the historical `EjercicioSesion` target fields are
   used and explicitly tagged as `ExerciseSessionFallback`.
3. **`Unavailable`**: Extra sets (`SetNumber > SeriesObjetivo`) without a
   persisted snapshot receive `Unavailable` (`IsEvaluable = false`). No target
   is invented.

The current routine (`EjercicioRutina`) is **never** used as a source of
historical prescription. Subsequent routine edits cannot retroactively alter
historical training evidence.

## 6. Comparability & Insufficient Evidence

In **Progress Coach**:

- `TrainingSessionRepository.GetRecentCompletedExerciseExposuresByUserIdAsync`
  projects per-set snapshot columns in a single SQL query (no N+1) and applies
  the SQL-translatable validity invariants of `EstaRealmenteCompletada()`.
- `ProgressExposureAnalyzer` evaluates each planned set against its own
  resolved `HistoricalSetTarget` and computes:
  - `HasUniformPrescription`: every evaluated planned set has a complete target
    and identical `(MinReps, MaxReps, MinRir, MaxRir)`.
  - `HasMixedTargetProvenance`: evaluated planned sets mix
    `PersistedSetSnapshot` and `ExerciseSessionFallback`.
  - `HasReliableComparablePrescription`: `HasUniformPrescription && !HasMixedTargetProvenance`.
- Exposures with heterogeneous per-set targets (for example, mid-session rep or
  RIR adaptations by Live Coach) or mixed snapshot provenance:
  - Are **not** eligible for load progression comparison
    (`CanParticipateInLoadComparison` returns `false`).
  - Do **not** qualify as `IsTopMastery` or trigger `IncreaseLoad`,
    `ReduceLoad`, or `IncreaseRepetitions`.
  - Signal `PrescriptionChanged = true` when the latest exposure itself changed
    prescription mid-session.
- Pure legacy exposures where all planned sets uniformly use
  `ExerciseSessionFallback` preserve existing comparability and double
  progression behavior.

In **Post-Session Coach**:

- `PostSessionCoachSummaryEngine` delegates set target resolution and deviation
  evaluation to `HistoricalSetEvidenceEvaluator`, preserving all existing
  summary metrics, deviation grouping, omitted-exercise reporting, audited
  adaptations, best sets, and deterministic Q&A.

## 7. Known Limitations (LTI 1.0)

- Progress Coach's analysis window remains 3 recent completed sessions
  (widening the window belongs to LTI 1.1).
- Plateau detection, fatigue/adherence patterns, and history-aware planning
  belong to LTI 1.1–1.4.
- Existing HTTP response DTOs (`CoachProgressDto`, `PostSessionCoachSummaryDto`)
  were preserved without breaking changes.
- EF Core SQL translation was verified via Npgsql `ToQueryString()`; live
  execution against an isolated PostgreSQL instance was not repeated in this
  unit-validation cycle.
