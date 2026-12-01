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
- **LTI 1.2 — Training Pattern Detection** *(implemented)*
- **LTI 1.3 — History-Aware Routine Planner** *(implemented)*
- **LTI 1.4 — History-Aware Adaptive Training** *(implemented)*
- **LTI 1.5 — Intelligence Transparency & Closure** *(planned)*

LTI 1.0 through LTI 1.4 are implemented in the current scope. LTI 1.5 remains
the final transparency, live PostgreSQL validation, and closure block.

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

## 8. LTI 1.2 Scope — Training Pattern Detection

LTI 1.2 adds deterministic historical pattern detection inside
`Entrenate.Application.Coach.Longitudinal` (`TrainingPatternPolicy`,
`TrainingPatternModels`, `TrainingWorkloadAnalyzer`, `TrainingPatternDetector`,
and internal MediatR use case `AnalyzeTrainingPatternsQuery`), backed by a
bounded, grouped 3-query repository method
(`ITrainingSessionRepository.GetCompletedSessionsForPatternAnalysisAsync`) that
avoids N+1 queries and Cartesian multi-collection joins.

### 8.1 Pattern Types, Temporal Policy & Recurrence Rules (`lti-1.2.0`)

- **Pattern types (`TrainingPatternType`):**
  1. `RecurringMissedRepetitions` (exercise scope)
  2. `RecurringExcessiveEffort` (exercise scope)
  3. `RecurringExerciseOmission` (exercise scope)
  4. `RecurringTimeConstraints` (session scope)
  5. `RecurringReportedFatigue` (session scope)
  6. `RecurringTrainingAdaptations` (session scope)
- **Temporal & recurrence policy:**
  - Historical window: `56` days (8 weeks), capped at `24` distinct completed
    sessions (`IsHistoryTruncated` explicitly flagged if more sessions exist).
  - Minimum evaluable opportunities: `3` distinct sessions.
  - Minimum distinct-session occurrences: `2`.
  - Recurrence proportion threshold: `>= 50%`.
  - Per-exposure affected threshold (reps or effort): `>= 50%` of evaluable
    planned sets (with `>= 50%` RIR coverage required for effort).
  - `EvidenceLevel.High` requires `>= 4` evaluable opportunities, `>= 3`
    occurrences, `>= 14` days span, no legacy fallback ambiguity, and
    non-truncated history.

### 8.2 Denominators, Omissions & Adaptations

- **Omissions:** denominator = distinct sessions where the exercise was present
  (never sessions where the exercise was absent); numerator = distinct sessions
  with persisted `Omitido = true`. Multiple appearances in one session collapse
  to 1 opportunity. Reason is always `OmissionReasonUnknown` because omission
  reasons are not persisted.
- **Time constraints:** attributed ONLY to applied adaptations with explicit
  time-reduction evidence (`SeriesReducidasPorTiempo`,
  `AccesorioEliminadoPorTiempo`, or `TipoAdaptacionLiveCoach.Tiempo`).
  `SesionAdaptacion.AvailableMinutes` alone is **not** sufficient when no
  time-reduction change occurred (e.g., an adaptation driven solely by effort
  preference), and time constraints are never inferred from short elapsed
  duration, current profile duration, or unbroken-down `Combinada` adaptations.
- **Set coverage for rep and effort patterns:** per-exposure evaluability for
  both `RecurringMissedRepetitions` and `RecurringExcessiveEffort` requires
  `>= 50%` coverage against `PlannedSets`
  (`MinPlannedSetCoverageForRepPattern = 0.50m`,
  `MinRirCoverageForEffortPattern = 0.50m`), preventing sparse 1-of-4-set
  exposures from counting as full pattern occurrences.
- **Reported fatigue:** attributed ONLY to `TipoAdaptacionLiveCoach.Fatiga`.
  Never inferred from low RIR, `Rendimiento`, `Combinada`, or pre-session
  `PreferenciaEsfuerzoSesion.Liviana`.
- **Session-level adaptations** are deduplicated per session and by adaptation
  ID, never attributed to individual exercises, and never framed as failures.

### 8.3 Workload, Primary Muscle Volume, Observable Adherence & LTI 1.1 Reuse

- **Workload (`TrainingWorkloadSummary`):** separates `ObservablePlannedSets`,
  `CompletedPlannedSets` (including real sets completed before omission),
  `ExtraSetsCompleted`, `TotalCompletedSets`, and `UncompletedPlannedSets`.
  `PlannedSetComplianceRatio` uses strictly `CompletedPlannedSets / ObservablePlannedSets`.
- **Muscle volume:** aggregated by `PrimaryMuscleGroup` from the current
  `Ejercicio` catalog (explicitly flagged via
  `MuscleClassificationFromCurrentCatalog`); secondary muscles are listed
  contextually without double-counting or arbitrary weights.
- **Observable adherence:** reports completed session frequency in window and
  intra-session planned-set compliance; never invents a scheduled-attendance
  percentage because unstarted planned days are not persisted historically.
- **LTI 1.1 integration:** each exercise in `ExerciseEvidence` carries its
  `LongitudinalPerformanceAnalysis` computed by reusing
  `LongitudinalPerformanceAnalyzer.Analyze` from the already-loaded sessions
  (zero extra DB queries, zero rule duplication).

### 8.4 Historical Data Not Available in Current Schema

- Historical target session duration (only `SesionAdaptacion.AvailableMinutes`
  when Adaptive Training was used; `HoraFin - HoraInicio` is elapsed wall time).
- Individual omission reason or omit-then-reactivate audit trail.
- Component breakdown of `TipoAdaptacionLiveCoach.Combinada`.
- Individual exercise linkage for session-level Live Coach adaptations.
- Complete unadapted original routine snapshot for all sessions.
- Historical record of planned training days that were never started.
- Historical snapshot of muscle-group catalog assignments.

## 9. LTI 1.3 Scope — History-Aware Routine Planner

LTI 1.3 integrates LTI 1.0–1.2 historical training evidence, longitudinal
performance trends, and recurring training patterns into **Routine Planner V2**
through `Entrenate.Application.Coach.RoutinePlanner.Personalization`
(`RoutinePlannerHistoricalContext`, `RoutinePlannerPersonalizationPolicy`, and
`RoutinePlannerPersonalizationEvaluator`), reusing `TrainingPatternDetector`
(LTI 1.2) and `LongitudinalPerformanceAnalyzer` (LTI 1.1) from a single bounded
grouped repository fetch inside `RoutinePlannerProposalGenerator`.

No database schema changes, no EF Core migrations, no new HTTP endpoints, and
no changes to `RoutinePlannerProposalDto`, Adaptive Training, Live Coach,
Progress Coach V1, Post-Session Coach, or frontend are introduced.

### 9.1 Personalization Policy (`lti-1.3.0`) & Rule Precedence

Current hard constraints **always** take precedence over historical signals:

1. Authenticated user profile, weekly frequency, target session duration, and
   explicit preferred days.
2. Active exercise catalog metadata and strict `AND` equipment eligibility.
3. Essential movement-pattern coverage, session ordering, and A/B/C variety
   rules.
4. Domain invariants (reps, RIR `0..5`, rest bounds, weekly volume minimums).
5. **LTI 1.3 bounded historical personalization** (applied only where eligible
   and only with sufficient evidence).
6. Deterministic `Code` and `ExerciseId` tie-breakers.

When there is no history or all signals are `Low` / insufficient, Routine
Planner V2 produces a bit-for-bit identical baseline proposal (including
`CanonicalHash` and `ProposalId`).

### 9.2 Permitted Influences, Bounds & Excluded Signals

| Signal | Minimum Evidence | Permitted Influence | Hard Bound / Guardrail |
| --- | --- | --- | --- |
| `ImprovingRepetitions`, `ImprovingLoad`, `ImprovingEfficiency` | `Medium` or `High` (non-truncated history) | Soft continuity preference (`-1` rank) within the same movement-pattern slot | Only among currently eligible active exercises; never overrides equipment, required coverage, or variety rules |
| `RecurringExerciseOmission` | `High` | Soft deprioritization (`+1` rank) for non-required accessories only | Only when an eligible alternative exists; fundamental compounds are strictly protected (`FundamentalExerciseProtected`) |
| `RecurringExcessiveEffort` | `High` (non-truncated history) | `+1` to `MinRir` and `MaxRir` for the affected exercise only | Capped at domain ceiling (`MaxRir = 5`); discarded if contradictory `ImprovingEfficiency` is present |
| `RecurringTimeConstraints` | `High` (non-truncated history) | Compact duration budget (`CompactDurationRatio = 0.95m` of `TargetSessionDurationMinutes`) | Trims optional non-required accessories only; never reduces rest seconds, removes required exercises, or mutates user profile; discarded if current target duration exceeds historical median by `> 25%` (`MaxDurationIncreaseRatioForHistoricalTimeConstraint = 1.25m`) |
| `PossiblePlateau`, `DecliningPerformance`, `RecurringMissedRepetitions`, `RecurringReportedFatigue` | Any | `ObservedOnly` (recorded for traceability, zero automatic mutation) | Never triggers automatic deloads, exercise swaps, or volume cuts |

### 9.3 Truncated History & Conflict Resolution

- If the 24-session cap in LTI 1.2 was reached (`IsHistoryTruncated = true`),
  historical patterns cannot reach `High` evidence and longitudinal trends are
  capped below `High` for personalization eligibility, preventing partial
  windows from driving automatic RIR, omission, or time-budget adjustments.
- Conflicts between signals (e.g., `RecurringExcessiveEffort` alongside
  `ImprovingEfficiency`) or between history and current profile (unavailable
  equipment, increased session duration) are resolved deterministically and
  recorded with explicit `RoutinePlannerInfluenceDisposition.Discarded` and
  reason codes.

### 9.4 Explanation Transparency & Confirmation Stability

- `RoutinePlannerExplanationGenerator` appends a concise, data-backed summary
  of applied historical influences to `Rationale` **only** when at least one
  influence has `Disposition == Applied`.
- Because `RoutinePlannerProposalCanonicalizer` hashes all days, selected
  exercises, sets, reps, RIR ranges, rest seconds, and estimated duration, any
  applied personalization deterministically updates `CanonicalHash` and
  `ProposalId`. `ConfirmRoutineProposalCommandHandler` preserves explicit
  confirmation, idempotency by `(UsuarioId, PlannerProposalId)`, and staleness
  rejection (`ConflictException`) if training history changes between preview
  and confirmation.

## 10. LTI 1.4 Scope — History-Aware Adaptive Training

LTI 1.4 integrates LTI 1.0–1.2 historical training evidence, longitudinal
performance trends, and recurring training patterns into **Adaptive Training V3**
through `Entrenate.Application.Coach.AdaptiveTraining.Personalization`
(`AdaptiveTrainingHistoricalContext`, `AdaptiveTrainingPersonalizationPolicy`,
and `AdaptiveTrainingPersonalizationEvaluator`), reusing `TrainingPatternDetector`
(LTI 1.2) and `LongitudinalPerformanceAnalyzer` (LTI 1.1) via a single bounded
grouped repository call inside `SessionAdaptationProposalGenerator`.

No database schema changes, no EF Core migrations, no new public HTTP endpoints,
and no modifications to `SessionAdaptationProposalDto`, Live Coach, Progress
Coach V1, Post-Session Coach, Routine Planner, or frontend are introduced.

### 10.1 Precedence of Current Conditions & Policy (`lti-1.4.0`)

Current session conditions **always** outrank historical signals:

1. Domain and security invariants.
2. Current user conditions (available minutes, unavailable equipment, explicit
   excluded exercises, effort preference).
3. Planned routine session and required-exercise protections.
4. Active catalog metadata and `AND` equipment compatibility.
5. Existing deterministic Adaptive Training V3 rules (substitution, time,
   lighter mode).
6. **LTI 1.4 bounded historical personalization** (only when an adaptation is
   already required today and multiple valid alternatives exist).
7. Deterministic tie-breakers (`Code`, `Order`, `ExerciseId`).

When there is no history, only `Low` evidence, or no adaptation is required
today (e.g., a normal session that already fits available time), Adaptive
Training produces a bit-for-bit identical baseline proposal (`ProposalHash`,
`AdaptationProposalId`, exercises, changes, and explanation).

### 10.2 Permitted Influences, Non-Accumulation of RIR & Exclusions

- **Substitutions (`AdaptiveTrainingSubstitutionEngine`):** When equipment
  unavailability or user exclusion forces a substitution and valid candidates
  tie on movement pattern, primary muscle, exercise type, shared secondary
  muscles, and session conflict, a candidate with `ImprovingLoad`,
  `ImprovingRepetitions`, or `ImprovingEfficiency` (`Medium` or `High`
  evidence) receives secondary priority (`-1` rank) before alphabetical `Code`.
  Brand-new exercises without history are never penalized.
- **Time-constrained trimming (`AdaptiveTrainingTimeEngine`):** Only when
  `originalDurationSeconds > availableMinutes * 60` (never applying an extra
  95% budget reduction and never trimming a session that already fits):
  - `RecurringExerciseOmission` (`High` evidence, non-truncated history)
    prioritizes trimming an **optional accessory** ahead of neutral optional
    accessories. Fundamental compounds and required isolations are strictly
    protected (`FundamentalExerciseProtected`).
  - `ImprovingLoad`, `ImprovingRepetitions`, or `ImprovingEfficiency`
    (`Medium` or `High` evidence) preserves an exercise longer than neutral
    peers within the same priority tier while preserving all minimum set floors.
- **No RIR accumulation:** LTI 1.4 **never** applies a second historical RIR
  increment (Routine Planner LTI 1.3 may already have adjusted RIR, Adaptive
  Training has explicit `Lighter` mode, and Live Coach adapts mid-session).
  `RecurringExcessiveEffort` is strictly `ObservedOnly`.
- **Excluded / observational signals:** `RecurringReportedFatigue` never
  activates `Lighter` mode or cuts volume; `RecurringTimeConstraints` never
  assumes less time today; `PossiblePlateau`, `DecliningPerformance`,
  `RecurringMissedRepetitions`, and `RecurringTrainingAdaptations` remain
  strictly `ObservedOnly`.
- **Conflict resolution & truncated history:** Simultaneous progress and High
  omission on the same exercise cancel out (`ConflictingProgressAndOmission`),
  preserving the baseline decision. When `IsHistoryTruncated == true`, High
  pattern priority is blocked and trends are capped below `High`.

### 10.3 Confirmation, Audit & Transparency

- `Applied` is recorded **only** when the adapted session actually differs from
  a baseline run without history.
- `SessionAdaptationProposalCanonicalizer` hashes the adapted session, changes,
  and diagnostics (not observational metadata), so relevant history changes
  invalidate stale proposals (`ConflictException`), while irrelevant
  observational changes do not break pending confirmations.
- `SesionAdaptacion` and `SesionAdaptacionCambio` continue recording the real
  primary adaptation reason (time, equipment, exclusion, lighter mode).
  `SessionAdaptationExplanationGenerator` appends applied historical criteria
  only as a secondary rationale sentence when at least one influence is
  `Applied`.

## 11. Known Limitations & Pending Items for LTI 1.5

- Progress Coach's immediate recommendation window remains 3 recent completed
  sessions.
- **Live PostgreSQL validation** of LTI 1.0–1.4 EF Core historical projections
  against an isolated PostgreSQL instance remains pending for LTI 1.5 (currently
  validated via Npgsql `ToQueryString()` SQL translation and unit tests).
- **Truncated-history evidence quality**, **RIR coverage semantics in
  `PossiblePlateau`**, and **comparison of current available time against
  historical time data** remain documented review points for LTI 1.5.
- **Public HTTP / frontend transparency** (exposing structured historical
  influences and audit traceability in DTOs and UI) and **full milestone E2E
  validation** belong to LTI 1.5.
