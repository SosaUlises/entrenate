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
- **LTI 1.1 — Longitudinal Performance Analysis** *(implemented)*
- **LTI 1.2 — Training Pattern Detection** *(planned)*
- **LTI 1.3 — History-Aware Routine Planner** *(planned)*
- **LTI 1.4 — History-Aware Adaptive Training** *(planned)*
- **LTI 1.5 — Intelligence Transparency & Closure** *(planned)*

LTI 1.0 and LTI 1.1 are implemented in the current scope. Future blocks remain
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

## 7. LTI 1.1 Scope — Longitudinal Performance Analysis

LTI 1.1 adds a pure, deterministic longitudinal performance engine inside
`Entrenate.Application.Coach.Longitudinal` plus a bounded historical repository
query (`ITrainingSessionRepository.GetLongitudinalExerciseExposuresByUserIdAsync`)
and an internal MediatR use case (`AnalyzeExerciseLongitudinalPerformanceQuery`).

LTI 1.1 is complementary to Progress Coach V1:
- **Progress Coach V1** remains unchanged (3-session window, immediate next-exposure
  double progression recommendation).
- **Longitudinal Performance Analysis** interprets how an exercise's performance
  is evolving across recent weeks without generating automatic progression
  decisions, modifying routines/sessions, or exposing new public HTTP endpoints.

### 7.1 Temporal Policy (`LongitudinalAnalysisPolicy`, version `lti-1.1.0`)

- **Historical window:** last 8 weeks (`56` days) ending at an explicit
  `evaluatedAtUtc` (or injected `TimeProvider`; never direct `DateTime.UtcNow`
  in the pure engine).
- **Maximum sessions:** up to `8` distinct completed sessions per exercise
  (never backfilled from outside the window).
- **Minimum for trend classification:** `3` comparable distinct sessions.
- **Minimum for `PossiblePlateau`:** `4` comparable distinct sessions spanning
  at least `21` days.
- **Scope:** authenticated user only, completed sessions only (`EnCurso` and
  `Cancelada` excluded as primary evidence).

### 7.2 Approved Classifications (`LongitudinalPerformanceClassification`)

1. `InsufficientEvidence`
2. `ImprovingRepetitions`
3. `ImprovingLoad`
4. `ImprovingEfficiency`
5. `StablePerformance`
6. `PossiblePlateau`
7. `DecliningPerformance`

### 7.3 Metric-Specific Comparability & Split-Session Policy

All reliability guarantees from LTI 1.0 are reused via
`LongitudinalExposureMetricsBuilder` and `LongitudinalComparabilityFilter`:

- Excluded per exposure: `OutsideWindow`, `NotCompletedSession`,
  `OmittedExercise`, `NoValidPlannedSets`, `IncompleteExposure`, `MixedLoad`,
  `HeterogeneousPrescription`, `MixedSnapshotProvenance`.
- **Multiple exposures in the same session:** deterministically excluded as
  `MultipleExposuresInSameSession` (never picks the "best" occurrence and never
  counts one session twice).
- **Contiguous prescription context:** anchored on the most recent reliable
  exposure; older exposures before a prescription or load-family break are
  excluded (`IncompatiblePrescription` / `IncompatibleLoadContext`) and flagged
  in `ReasonCodes`.
- **Metric comparability:**
  - *Repetitions:* same exercise, constant load (or consistent `ZeroLoad`),
    equal planned sets, compatible complete prescription, full exposures.
  - *Load:* same exercise, external `StableLoad`, equal planned sets,
    compatible prescription, full exposures, contextualized by reps and RIR.
  - *Efficiency:* constant load, equivalent/non-declining reps, `>= 75%` RIR
    coverage per exposure on common planned-set positions, no imputation.

### 7.4 Exposure Metrics, Trend Methodology & Initial Thresholds

- **Per-exposure metrics:** planned sets, completed planned sets, contextual
  extra set count (never mixed into planned totals), total evaluable reps,
  average reps per set, reference load, RIR coverage, representative RIR
  (median of known planned-set RIRs), per-position RIR vector, target/deviation
  counts, overload flags, and top-range mastery flag. Tonnage and e1RM are not
  used as primary classification criteria.
- **Block comparison (never first-vs-last only):**
  - `3` comparable sessions: `[0]` as baseline, `[1..2]` as recent (consistency
    required across both recent sessions).
  - `4+` comparable sessions: first `N/2` sessions as baseline block vs
    remaining sessions as recent block, compared using **medians**, requiring
    at least 2 recent sessions supporting a trend so isolated outliers do not
    fabricate trends and minor non-monotonic dips do not hide real progress.
- **Initial thresholds (`lti-1.1.0`):**
  - *Repetitions:* `max(2 total reps, 5% of baseline median reps)`.
  - *Effort (RIR):* representative median delta `>= 1.0 RIR` with `>= 75%`
    position-comparable coverage per exposure.
  - *Load:* real recorded load delta backed by `>= 2` recent sessions without
    sharp rep drop (`> 15%` below baseline or rep overload) and without
    excessive RIR overload.

### 7.5 Simultaneous Signals, Contradictions & `PossiblePlateau`

- **Simultaneous positive signals** (e.g., `ImprovingRepetitions` +
  `ImprovingEfficiency`): resolved with explicit deterministic priority
  (`ImprovingLoad` → `ImprovingRepetitions` → `ImprovingEfficiency`), preserving
  all additional compatible signals in `ComplementarySignals`.
- **Contradictions** (e.g., load increase with sharp rep drop or RIR overload;
  rep increase with RIR overload; rep drop with `>= 1 RIR` easier effort):
  recorded with objective reason codes + `ContradictorySignalsDetected` and
  classified conservatively as `InsufficientEvidence` (`EvidenceLevel.Low`).
- **`PossiblePlateau`:** requires `>= 4` comparable sessions, `>= 21` days span,
  stable external load, no improvement or decline, `>= 50%` RIR coverage with
  relevant effort (`RepresentativeRir <= MaxTargetRir`), no efficiency gain, and
  NOT consistently mastering the upper rep range (top-range mastery without
  load progression yields `StablePerformance` + `TopRangeMasteredWithoutLoadProgression`).

### 7.6 Observation vs Interpretation vs Insufficient Evidence

- **Objective observation:** raw real performance metrics, medians, deltas,
  RIR coverage, excluded exposures, and exclusion reasons.
- **Interpretation:** deterministic `PrimaryClassification`,
  `ComplementarySignals`, `ReasonCodes`, and `EvidenceLevel` (`Low`/`Medium`/`High`,
  reusing `Entrenate.Application.Coach.Progress.Recommendations.EvidenceLevel`
  as a qualitative confidence indicator, never a calibrated probability).
- **Insufficient evidence:** explicit `InsufficientEvidence` (`EvidenceLevel.Low`)
  whenever comparability, sample size, or signal coherence cannot defend a
  trend, accompanied by structured `ReasonCodes` and `InterpretationLimitations`.

## 8. Known Limitations (LTI 1.0–1.1)

- Progress Coach's immediate recommendation window remains 3 recent completed
  sessions.
- Training pattern detection (recurrent omissions, adherence, time constraints,
  muscle-group volume) belongs to LTI 1.2; history-aware planning belongs to
  LTI 1.3–1.4; public API/UI transparency belongs to LTI 1.5.
- Both LTI 1.0 and LTI 1.1 EF Core projections were validated via Npgsql
  `ToQueryString()` SQL translation; live execution against an isolated
  PostgreSQL instance remains pending for LTI 1.5 (or when an isolated local
  PostgreSQL instance is available).
