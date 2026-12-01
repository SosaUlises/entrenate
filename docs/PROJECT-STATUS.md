# Entrenate project status

## Visual system

- Acero Térmico V5 is the official visual system.
- Training is the visual source of truth.
- Coach uses Acero Térmico V5 and does not introduce a separate visual identity.

## Brand

- The official wordmark uses Blanco Técnico with a ThermalAccent copper detail.
- Master: `frontend/public/brand/entrenate-wordmark-master.png`.
- The previous violet and blue branding has been retired.

## V5 completed

- Training
- Foundations / Shared UI
- Home
- Bottom Nav
- Routines
- Exercise Catalog
- Progress
- History / Activity
- Profile
- Auth
- Onboarding

## Current work

- **Product roadmap priority order (updated):**
  1. **Longitudinal Training Intelligence** *(active — LTI 1.0, LTI 1.1, LTI 1.2, LTI 1.3 and LTI 1.4 closed locally; next: LTI 1.5)*
  2. **Training Reliability** *(pending)*
  3. **Mobile Experience** *(pending)*
  4. **Product Consolidation** *(pending)*
  5. **Production Readiness** *(postponed, not cancelled — all operational items preserved below)*
  6. **Beta Testing & TFI Validation** *(pending)*
  7. **Entrenate V1.0** *(pending)*

- **Longitudinal Training Intelligence — LTI 1.4 · History-Aware Adaptive Training — CLOSED (Local Validation).**
  - **Pre-checks verified.** Confirmed real DI constructor injection of
    `ITrainingSessionRepository` for both `RoutinePlannerProposalGenerator` and
    `SessionAdaptationProposalGenerator`, strict `Applied`-only reporting on
    actual decision changes, truncated-history guards, confirmation hash
    integrity, and Routine Planner RIR persistence into `EjercicioRutina`.
  - **History-aware Adaptive Training V3.** Added
    `Entrenate.Application.Coach.AdaptiveTraining.Personalization`
    (`AdaptiveTrainingHistoricalContext`, `AdaptiveTrainingPersonalizationPolicy`
    `lti-1.4.0`, and `AdaptiveTrainingPersonalizationEvaluator`) reusing LTI 1.1
    and LTI 1.2 from a single bounded grouped history call inside
    `SessionAdaptationProposalGenerator` (zero N+1 queries, zero migrations,
    zero public HTTP DTO changes). Integrated secondary historical ranking into
    `AdaptiveTrainingSubstitutionEngine` (historically improving valid
    substitutes break ties before alphabetical `Code`, without penalizing new
    exercises) and `AdaptiveTrainingTimeEngine` (only when today's session
    exceeds `AvailableMinutes`, without any extra 95% budget cut: High
    `RecurringExerciseOmission` prioritizes trimming optional accessories while
    protecting required exercises, and `Medium`/`High` progress preserves
    exercises over neutral peers). Preserved zero historical RIR accumulation
    (`RecurringExcessiveEffort` and `RecurringReportedFatigue` remain
    `ObservedOnly`), conflict cancellation (`ConflictingProgressAndOmission`),
    truncated-history limits, `Applied`-only secondary rationale in
    `SessionAdaptationExplanationGenerator`, primary audit reasons in
    `SesionAdaptacion`, idempotency, staleness on relevant history changes, and
    stability across observational-only changes.
  - **Validation.** Backend Release build (0 errors, 0 warnings), 961 backend
    tests (912 Application + 49 Infrastructure, including 19 new LTI 1.4
    behavioral, DI, and confirmation tests), EF Core pending-model check
    (0 changes), `git diff --check` and directed secret scanning passed locally.
  - **Pending for LTI 1.5.** Live PostgreSQL execution of LTI 1.0–1.4
    historical queries, truncated-history evidence quality review, RIR coverage
    in `PossiblePlateau`, comparison of current available time vs historical
    time data, public HTTP/frontend transparency, and full milestone E2E
    validation.
  - **Next step.** Review LTI 1.4 changes, commit on
    `feat/longitudinal-training-intelligence`, and proceed to **LTI 1.5 —
    Intelligence Transparency & Closure** when approved.

- **Longitudinal Training Intelligence — LTI 1.3 · History-Aware Routine Planner — CLOSED (Local Validation).**
  - **Pre-check quality fixes in LTI 1.2.** Tightened `TrainingPatternDetector`
    so `SesionAdaptacion.AvailableMinutes` alone no longer flags an explicit
    time constraint without an actual time-reduction change
    (`SeriesReducidasPorTiempo`, `AccesorioEliminadoPorTiempo`, or Live Coach
    `Tiempo`), and required `>= 50%` of `PlannedSets` coverage for both rep and
    RIR pattern evaluability (`MinPlannedSetCoverageForRepPattern = 0.50m`).
  - **History-aware Routine Planner personalization.** Added
    `Entrenate.Application.Coach.RoutinePlanner.Personalization`
    (`RoutinePlannerHistoricalContext`, `RoutinePlannerPersonalizationPolicy`
    `lti-1.3.0`, and `RoutinePlannerPersonalizationEvaluator`) reusing LTI 1.1
    and LTI 1.2 from a single bounded grouped history fetch inside
    `RoutinePlannerProposalGenerator` (zero N+1 queries, zero new DB tables or
    migrations, zero HTTP contract changes). Integrated bounded deterministic
    influences into `RoutineExerciseSelector` (continuity preference and
    `High`-evidence optional-accessory omission deprioritization after all
    structural/equipment/variety rules and before `Code` tie-breaking, always
    protecting fundamental compounds), `RoutinePrescriptionEngine` (`+1` RIR
    capped at `5` for `High`-evidence recurring excessive effort; compact `95%`
    duration fitting trimming optional accessories for `High`-evidence
    recurring time constraints when current target duration has not increased
    `> 25%` over historical median), `RoutinePlannerProposalBuilder`, and
    `RoutinePlannerExplanationGenerator` (appending applied historical reasons
    only when influences actually changed the proposal). Preserves bit-for-bit
    identical baseline proposals without history or with `Low` evidence, plus
    existing confirmation, idempotency, staleness detection (`CanonicalHash`),
    and per-user isolation.
  - **Validation.** Backend Release build (0 errors, 0 warnings), 942 backend
    tests (893 Application + 49 Infrastructure, including 15 targeted LTI 1.3
    behavioral/integration tests and 2 LTI 1.2 pre-check regression tests),
    EF Core pending-model check (0 changes), `git diff --check` and directed
    secret scanning passed locally. Live PostgreSQL execution of LTI 1.0–1.3
    projections remains pending for LTI 1.5.
  - **Next step.** Review LTI 1.3 changes, commit on
    `feat/longitudinal-training-intelligence`, and proceed to **LTI 1.4 —
    History-Aware Adaptive Training** when approved.

- **Longitudinal Training Intelligence — LTI 1.2 · Training Pattern Detection — CLOSED (Local Validation).**
  - **Pattern engine & internal use case.** Added `TrainingPatternPolicy`
    (`lti-1.2.0`: 56-day window, max 24 distinct completed sessions, min 3
    evaluable opportunities, min 2 distinct-session occurrences, `>= 50%`
    recurrence), `TrainingPatternModels`, `TrainingWorkloadAnalyzer`,
    `TrainingPatternDetector`, bounded grouped repository query
    (`GetCompletedSessionsForPatternAnalysisAsync`) and internal MediatR use
    case (`AnalyzeTrainingPatternsQuery`). Detects recurring missed reps,
    recurring excessive effort, recurring explicit omissions (with unknown
    reason), recurring explicit time constraints, recurring explicitly reported
    fatigue, and recurring applied adaptations; computes prescribed-vs-actual
    workload, primary-muscle volume without secondary double-counting, and
    observable intra-session adherence; and integrates LTI 1.1 longitudinal
    trends per exercise without extra DB queries or rule duplication.
  - **Validation.** Backend Release build (0 errors, 0 warnings), 926 backend
    tests (877 Application + 49 Infrastructure, including 45 targeted LTI 1.2
    behavioral tests and an EF Core Npgsql SQL translation test for all
    bounded queries), EF Core pending-model check (0 changes), `git diff --check`
    and directed secret scanning passed locally. Live PostgreSQL execution of
    LTI 1.0–1.2 projections remains pending for LTI 1.5.
  - **Next step.** Review LTI 1.2 changes, commit on
    `feat/longitudinal-training-intelligence`, and proceed to **LTI 1.3 —
    History-Aware Routine Planner** when approved.

- **Longitudinal Training Intelligence — LTI 1.1 · Longitudinal Performance Analysis — CLOSED (Local Validation).**
  - **Engine & internal use case.** Added `Entrenate.Application.Coach.Longitudinal`
    with versioned policy (`LongitudinalAnalysisPolicy` `lti-1.1.0`: 56-day
    window, max 8 distinct completed sessions, min 3 comparable sessions for
    trends, min 4 comparable sessions over `>= 21` days for `PossiblePlateau`),
    exposure metrics builder reusing LTI 1.0 `HistoricalSetEvidenceEvaluator`,
    conservative comparability filter, median-based trend classifier across the
    7 approved classifications (`InsufficientEvidence`, `ImprovingRepetitions`,
    `ImprovingLoad`, `ImprovingEfficiency`, `StablePerformance`,
    `PossiblePlateau`, `DecliningPerformance`), simultaneous signal and
    contradiction resolution, `EvidenceLevel` determination, bounded single-SQL
    repository query (`GetLongitudinalExerciseExposuresByUserIdAsync`), and
    internal MediatR use case (`AnalyzeExerciseLongitudinalPerformanceQuery`).
    No public HTTP endpoints, no schema/migration changes, and no modifications
    to Progress Coach V1, Post-Session Coach, Routine Planner, Adaptive
    Training, Live Coach or frontend.
  - **Validation.** Backend Release build (0 errors, 0 warnings), 880 backend
    tests (832 Application + 48 Infrastructure, including 38 targeted LTI 1.1
    behavioral/edge-case fixtures and an EF Core Npgsql SQL translation test),
    EF Core pending-model check (0 changes), `git diff --check` and directed
    secret scanning passed locally. Live PostgreSQL execution of the LTI 1.0
    and LTI 1.1 projections remains pending for LTI 1.5.
  - **Next step.** Review LTI 1.1 changes, commit on
    `feat/longitudinal-training-intelligence`, and proceed to **LTI 1.2 —
    Training Pattern Detection** when approved.

- **Longitudinal Training Intelligence — LTI 1.0 · Historical Training Evidence — CLOSED (Local Validation).**
  - **Canonical historical evidence.** Added `Entrenate.Application.Coach.Evidence`
    (`HistoricalSetEvidenceEvaluator` and read models) as the shared
    deterministic source for per-set historical target resolution and
    performance evaluation across Progress Coach and Post-Session Coach.
    Preserves strict precedence: `PersistedSetSnapshot` (individual
    `SerieEntrenamiento` snapshot) → `ExerciseSessionFallback` (legacy planned
    sets only) → `Unavailable` (extra sets without recorded target). Never
    reads the current routine as historical truth and never treats `Rir == null`
    as `RIR 0`.
  - **Progress Coach & Post-Session Coach alignment.** Updated
    `TrainingSessionRepository.GetRecentCompletedExerciseExposuresByUserIdAsync`
    to project per-set prescription snapshots and SQL-translatable set validity
    invariants in a single query without schema changes or migrations.
    `ProgressExposureAnalyzer`, `ProgressAnalyzer` and
    `ProgressRecommendationEngine` now evaluate each set against its own
    historical target and exclude heterogeneous or mixed-provenance exposures
    from load-progression comparisons. `PostSessionCoachSummaryEngine` reuses
    the same canonical evaluator while preserving existing metrics, grouping,
    omitted-exercise semantics, audited adaptations, best sets and Q&A.
  - **Specification.** Documented in
    [longitudinal-training-intelligence.md](coach/longitudinal-training-intelligence.md)
    and reconciled in [v1-progress-coach.md](coach/v1-progress-coach.md).
  - **Validation.** Backend Release build (0 errors, 0 warnings), 841 backend
    tests (794 Application + 47 Infrastructure, including 16 targeted LTI 1.0
    regression scenarios and an EF Core Npgsql SQL translation test), EF Core
    pending-model check (0 changes), `git diff --check` and directed secret
    scanning passed locally. Live execution against an isolated PostgreSQL
    instance was not repeated in this unit-validation cycle.
  - **Next step.** Review LTI 1.0 changes, commit on
    `feat/longitudinal-training-intelligence`, and proceed to **LTI 1.1 —
    Longitudinal Performance Analysis** when approved.

- **Production Readiness — POSTPONED (not cancelled; Entrenate is not yet ready for production or beta).**
  - **Pending operational items.** Verify Node.js 24 configuration in Vercel;
    verify Render service configuration; audit Neon migration state; provision
    isolated staging; establish general CI/CD; implement PostgreSQL and schema
    readiness checks; define release gates; verify backups and restoration;
    document and test rollback; configure observability; configure trusted
    reverse proxies in Render; configure the Vercel–Render shared IP-signing
    secret; verify effective client IP resolution; calibrate Auth and AI
    rate/concurrency limits; verify provider privacy and retention policies
    (Groq, ElevenLabs, Brevo); operationalize user data export and deletion
    procedures; run E2E validation against real services; complete pending
    mobile validation.
- **Technology Upgrade — CLOSED (Technology 2.0, 2.1, 2.2 and 2.3 validated).**
  - **Technology 2.3 · Final Validation & Closure — CLOSED.**
    - **GitHub Actions Node.js 24 verification.** Replaced deprecated Node.js
      20 action tags in `.github/workflows/backend-container-validation.yml`
      with verified Node.js 24 commit SHAs (`actions/checkout` `v7.0.1` and
      `actions/setup-dotnet` `v6.0.0`). Verified remotely on GitHub Actions
      (`Backend Container Validation #2`, run `46304863123`, job
      `141477780693`, commit `1dbfa82`, `SUCCESS` in `1m 28s`, all steps
      passed, `0` annotations — Node.js 20 deprecation warning eliminated;
      isolated Linux runner, not Render or production Neon).
    - **Integral local validation.** Backend Release build (0 errors, 0
      warnings), all 824 backend tests (778 Application + 46 Infrastructure,
      preserving all Security Hardening guarantees), Release publish, EF Core
      pending-model check (0 changes) and transitive NuGet audit (0
      vulnerabilities) passed on .NET SDK `10.0.404` / `dotnet-ef` `10.0.15`.
      Frontend `npm ci`, `check:full` (33/33 routes compiled), `npm ls`,
      `npm audit` (0 findings) and `npm audit --omit=dev` (0 findings) passed
      on Node.js `24.14.1` (ESLint 9 deprecation remains documented for plugin
      peer compatibility). Directed secret scanning across all commits on
      `chore/technology-upgrade` and the working diff reported 0 new findings
      (separate from the previously documented historical GitGuardian
      incident).
- **Technology Upgrade — Technology 2.2 · Persistence & Docker Compatibility — VALIDATED (isolated PostgreSQL 18.1 local + Linux Docker on GitHub Actions, commit `06aec25`).**
  PostgreSQL 18.1 persistence passed on two isolated local databases. EF Core
  10 applied all 14 migrations to an empty database. EF Core 9 applied the
  same history to the database used for the forward-compatibility trial.
  - **Persistence evidence (Technology 2.2a).** Both databases had 26 tables,
    67 indexes and 29 foreign keys. Their schema dumps matched, EF Core 10
    reported no pending model changes or migrations, and the idempotent script
    ran against both. On restart, the seeder preserved 37 exercises, 24
    equipment items, 45 exercise-equipment links and 28 secondary muscle
    links. The .NET 10 API read EF 9 data and wrote new data without changing
    existing rows across Training history, set snapshots, nullable RIR, skips
    and reactivation, Live Coach adaptation audit, user isolation and
    idempotent confirmations in Adaptive Training and Routine Planner.
  - **Docker runtime evidence (Technology 2.2b).** Executed in an isolated
    GitHub Actions Linux runner (`Backend Container Validation #1`, run
    `46300967868`, job `141465546243`, commit `06aec25`, `SUCCESS` in `1m 31s`;
    not Render or production Neon). Built `backend/Dockerfile` (`97.8 MiB`,
    `Ubuntu 24.04.5 LTS`, `linux/amd64`, `Microsoft.AspNetCore.App 10.0.15`,
    0 SDKs, non-privileged user `app` `uid=1654`), enforced `hostssl` on
    PostgreSQL `18.1` (`TLSv1.3` / `TLS_AES_256_GCM_SHA384`), applied 14 EF
    Core migrations explicitly (0 pending, 26 tables), verified `200 Healthy`
    on `PORT=18080`, Swagger disabled (`404`), Production CORS, synthetic
    register/login, training-profile write/read, clean container restart with
    data persistence, seeder idempotency (37/24/45/28), zero leaked secrets,
    zero unhandled exceptions and full resource cleanup. See the
    [GitHub Actions container validation procedure](../backend/DEPLOYMENT.md#validación-automatizada-del-contenedor-en-github-actions).
- **Technology Upgrade — Technology 2.1 · .NET 10 LTS — CLOSED locally.**
  All six backend projects target `net10.0`. The repository pins SDK
  10.0.404 and `dotnet-ef` 10.0.15. The Dockerfile uses ASP.NET Core Runtime
  10.0.15. JWT Bearer, Identity and EF Core resolve to 10.0.15, with the
  Npgsql provider and driver at 10.0.4.
  - **Validation.** Restore, Release build and API publish passed. All 824
    tests passed, including the Security Hardening HTTP tests. EF Core found
    no pending model changes. The direct and transitive NuGet audit found no
    vulnerable packages.
- **Technology Upgrade — Technology 2.0 · Frontend Dependency Security — CLOSED locally.**
  Next.js and its ESLint config moved from 16.3.4 to 16.4.6. Zod moved from
  4.5.4 to 4.6.7. Targeted lockfile updates cover Sharp, source-map-js and
  the TypeScript ESLint dependency chain. The frontend declares Node.js
  24 LTS and uses matching Node types.
  - **Validation.** `npm ci`, `check:full` and dependency inspection passed.
    npm audit went from 12 affected packages to zero across the full tree
    and from four to zero with development dependencies omitted. A local
    Chrome smoke with a simulated API covered login, signed client IP,
    rate limiting, onboarding navigation, password reset headers and the
    speech proxy.
  - **Remaining.** Test the training and Coach flows end to end on staging
    and verify Vercel uses Node.js 24.x. ESLint 9 is out of support and
    remains for compatibility with the peer ranges of the current plugins.
    Security Hardening's pre-beta operational checklist still applies.
- **Security Hardening — CLOSED (Local Validation).**
  - **1.0 · Live Coach TTS ownership.** Only the authenticated owner can
    synthesize a cached response within its 60-second window. Provider
    diagnostics retain technical metadata with sensitive values redacted.
  - **1.1 · Authentication Rate Limiting.** Five independent policies protect
    Auth. Signed client IP and explicit proxy trust control partitioning.
    Throttled requests return HTTP 429 before reaching the handler.
  - **1.2 · AI Provider Protection.** Conversation, STT and TTS have separate
    rate and concurrency budgets by user and replica. Conversation shares
    quota across modules and counts retries. Deterministic Training actions
    and text fallbacks remain available. STT limits upload size and checks
    duration with provider metadata.
  - **1.3 · Privacy & Sensitive Data.** Progress prompts omit internal exercise
    IDs, API diagnostics redact raw failures and parse values, reset
    responses apply no-referrer and no-store, browser preferences are scoped
    by account, and expired Live Coach entries are periodically removed.
  - **Final validation.** Backend Release build, 824 backend tests, EF Core
    pending-model check, frontend `check:full`, `git diff --check` and the
    directed scan of the four branch commits passed locally.
  - **Limits and beta requirements.** Counters reset per replica, issued JWTs
    expire on their original schedule, and compressed audio duration is
    checked after the STT attempt. The
    [pre-beta checklist](security/privacy-and-data-handling.md#requisitos-antes-de-beta)
    tracks proxy trust and Vercel–Render signing, distributed abuse, quota
    calibration, provider retention, hosting logs and backups, user-data
    requests and shared-browser behavior. Deployment settings are in the
    [runbook](../backend/DEPLOYMENT.md#verificación-operativa-de-seguridad).
- **Live Coach V1 — CLOSED.** The user completed the final manual E2E and
  reported that the fixes found during testing were implemented and verified.
  See the [final E2E checklist](coach/live-coach-v1-e2e-checklist.md).
- E2E fixes covered EF Core migration alignment, persistence of applied
  adaptation audit records, visibility of omitted exercises in Guided,
  invalidation of obsolete proactive suggestions, and representative
  post-session analysis with separate planned, completed and omitted counts.
- Final automated validation: backend Release build, all 808 backend tests,
  EF Core model check (no pending changes), and frontend `check:screen` passed.
- Known limits: live memory is session-scoped and ephemeral, and historical
  adaptations without audit records cannot be attributed retroactively.
  The Impeccable sidecar refresh is non-blocking maintenance.
- Live Coach V0 is technically and functionally closed. The completed vertical
  includes authenticated STT, TTS and text fallback; grounded deterministic
  queries; current-set registration with editing and explicit confirmation;
  shared rest-timer control; performance and prescription queries; exercise
  skip/reactivation; visual and semantic navigation; typed clarifications; and
  confirmed Time, Fatigue, Performance and Combined live adaptations.
- Deterministic Live Coach flows bypass the conversation provider, mutations use
  server-side ephemeral single-use pending actions with ownership, expiry and
  stale validation, and authoritative Training updates synchronize through
  `updatedSession` without conflating visual navigation with session state.

- Live Coach V0 — STT vertical slice is closed: in-browser audio capture
  (`getUserMedia`, `MediaRecorder`, codec selection hierarchy, 15s limit), authenticated
  endpoint `POST /api/coach/live/transcriptions`, `ILiveCoachSpeechToText` abstraction,
  `GroqLiveCoachSpeechToTextAdapter` (`whisper-large-v3-turbo`), in-memory transient audio
  processing without persistence, typed error handling, and real transcript display in
  the Training Live Coach sheet.

- Live Coach V0 — TTS vertical slice is closed: authenticated endpoint
  `POST /api/coach/live/speech`, `ILiveCoachTextToSpeech` abstraction,
  `ElevenLabsLiveCoachTextToSpeechAdapter`, strict `responseId` validation against
  ephemeral cache (TTL 60s), zero arbitrary text acceptance from client,
  `audio/mpeg` stream response, voice preference toggle, speaking state animation
  in Acero Térmico V5, audio playback lifecycle management with URL cleanup,
  and robust error recovery where text remains visible if TTS fails.

- Live Coach V0 — contextual text response vertical slice is closed:
  authenticated endpoint `POST /api/coach/live/respond`, authoritative active-session
  projection, `ILiveCoachContextBuilder`, deterministic read-only tools in
  `LiveCoachToolRegistry`, intent routing for queries/mutations/out-of-scope,
  grounded LLM response via shared `ICoachConversationProvider` (Groq),
  ephemeral response cache (`ILiveCoachResponseCache`), non-authoritative
  `clientSnapshot` for drift detection, and full frontend integration in Training
  with live voice-to-text-to-coach response and text fallback.

- Live Coach V0 — visual/UX polish is closed in Training: the shared animated face,
  concise state hierarchy, compact text fallback, playback-synchronized speaking state,
  long-response scrolling, reduced motion and accessible sheet controls are aligned
  with Acero Térmico V5.

- Live Coach V0 — Register Current Set mutation vertical slice is closed:
  deterministic intent/extraction, server-side ephemeral pending actions,
  authoritative current-set revalidation, reuse of Training's real set command,
  single-use protection, cancellation and immediate Training session synchronization.

- Live Coach V0 — voice confirmation of pending actions is closed:
  explicit conservative `sí` / `no` routing resolves only the active server-side
  pending action for the authenticated user and session, shares the tactile
  confirm/cancel executor, rejects ambiguous/stale/expired input without mutation,
  preserves single-use concurrency and synchronizes the authoritative Training
  session after success.

- Live Coach V0 — pending set proposal editing is closed:
  active `RegisterCurrentSet` pending actions can be corrected by voice before
  confirmation, updating only weight, repetitions and RIR in the server-side
  ephemeral payload while preserving `actionId`, TTL, ownership, stale checks
  and single-use semantics.

- Live Coach V0 — rest timer control is closed:
  deterministic `StartRestTimer`, `StopRestTimer` and read-only rest queries operate
  over the existing shared `guidedRest` state, use the prescribed rest duration,
  bypass the conversation provider and never create a second timer.

- Live Coach V0 — auto-rest after set confirmation is closed:
  after a successful `RegisterCurrentSet` confirmation, Training synchronizes the
  authoritative updated session and starts the prescribed rest on the same shared
  timer when applicable, without restarting an already active timer or blocking
  the set mutation.

- Live Coach V0 — Performance Queries V1 is closed:
  deterministic read-only queries expose previous-set performance, previous RIR,
  remaining sets, previous exercise performance, next exercise, remaining exercises
  and structural session progress without provider calls or invented metrics.
  Ambiguous requests such as “best set” or comparisons ask for an explicit criterion
  instead of inventing one.

  - Live Coach V0 — Current Prescription Queries V1 is closed: deterministic voice queries expose the authoritative current set prescription through `CurrentPendingTrainingSetResolver` and `GetCurrentPrescription`, including repetitions, RIR, prescribed rest and a compact full-series summary. The current model does not define a target weight, so Coach reports that explicitly instead of inventing one. Prescription queries remain read-only, bypass the provider and stay isolated from rest-timer state and visual exercise navigation.

- Live Coach V1.0 — Session Conversational Context is closed: Live Coach maintains a small, typed and renewable in-memory context scoped to the authenticated user and active training session, enabling conservative multi-turn follow-ups for performance, progress, navigation and recent adaptations. Stored references are always revalidated against authoritative Training state, explicit intents override contextual memory, deterministic follow-ups use zero provider calls, and the context expires or invalidates safely when the session or referenced state changes.

- Live Coach V1.1 — Proactive Coach is closed: Training can surface one silent,
  contextual suggestion at a time for two consecutive missed-repetition sets,
  two consecutive higher-effort sets, a rest exceeding prescription by 60 seconds,
  or renewed time drift after a recent explicit time constraint. Detection is
  deterministic, provider-free, cooldown/deduplication is session-scoped, pending
  actions and clarifications suppress suggestions, and no suggestion mutates Training
  or starts TTS automatically. Suggestions are invalidated when the relevant
  Training state changes and cleared when no eligible work remains.

- Live Coach V1.2 — Safe Prescription Adaptation is closed: repeated structured
  underperformance can conservatively reduce the pending repetition range by two
  reps with a floor of four, and repeated excessive effort can increase the pending
  RIR margin by one up to RIR 5. Changes begin at the first pending set, require an
  explicit single-use confirmation, never set a target weight or alter the base
  routine, and preserve completed-set prescription snapshots for History.

- Live Coach V1.3 — Post-Session Coach is closed: completed sessions expose a
  deterministic summary derived from authoritative exercises, really completed
  sets, historical reps/RIR snapshots, omitted exercises and applied adaptation
  audit. History presents compact metrics and grounded observations, plus
  provider-free structured questions about positive work, deviations, adaptations,
  best sets and what to observe next time. No summary text or cross-session
  conclusions are persisted. Deviations are grouped across exercises and the
  summary highlights up to three. History distinguishes planned, completed
  and omitted exercises.

- Live Coach V1.4 — UX & Interaction Polish is closed: pending mutations,
  clarifications, proactive suggestions and normal responses now follow one explicit
  visual priority; microphone and speech lifecycles are cancellation-safe; errors
  preserve text and provide retry/text fallback; stale and expired actions use
  specific copy; and the animated face keeps its base eye geometry without glow or
  strong deformation. Training remains authoritative and no capability was added.

- Live Coach V1.5 — Adaptation Transparency is closed: previews show proposed
  changes and resulting work before explicit confirmation. After persistence,
  deterministic confirmation describes the applied changes and remaining work
  from authoritative Training state. Training still finishes manually.

- Training / Live Coach — Exercise Skip V0 is closed:
  `EjercicioSesion` supports an explicit persisted `Omitido` state, omitted exercises
  are ignored by `CurrentPendingTrainingSetResolver`, completed series are preserved,
  Progress continues to consume only real completed sets, History exposes omitted
  exercises, and Live Coach can propose skipping the current exercise through a
  confirmed server-side pending action.
  
  - Live Coach V0 — voice exercise reactivation is closed: omitted exercises can be resolved by name and reactivated through the existing server-side pending-action flow, with tactile/voice confirmation, ownership, stale, TTL and single-use protections. Reactivation reuses Training's authoritative command and lets `CurrentPendingTrainingSetResolver` naturally return to the earliest real pending set.

- Live Coach V0 — interactive clarification follow-ups are closed: Coach responses can expose typed, short-lived clarification metadata that allows the Training UI to continue multi-turn flows without treating every response as final. Best-set criteria can be answered through voice, text or structured quick actions for weight, repetitions and volume, while the backend remains the source of truth and pending mutations preserve their separate confirmation UX.

- Live Coach V0 — Live Adaptation Fatigue Signal V0.2 is closed: explicit current-session fatigue signals are classified deterministically as moderate or high and converted into ephemeral volume-reduction proposals over the authoritative active session. The engine preserves the current exercise and completed performance, prioritizes already-started work, omits only future exercises through the existing `Omitido` semantics, requires explicit confirmation, reuses shared Live Adaptation stale/fingerprint infrastructure and never invokes the conversation provider for adaptation decisions.
- Live Coach V0 — Live Adaptation Performance Signal V0.3 remains the conservative
  future-volume fallback used by combined adaptations. Live Coach V1.2 adds the
  explicit, confirmed reps/RIR prescription operation for repeated structured
  performance evidence without changing recorded performance.

- Live Coach V0 — Live Adaptation Combined Signals V0.4 is closed: time, fatigue and performance signals can be detected together and coordinated through a deterministic `LiveAdaptationOrchestrator` that reuses the existing adaptation engines, produces a single deduplicated proposal, preserves the authoritative current exercise, treats time as the hard constraint when present, incorporates fatigue conservatively, uses performance only with valid evidence, replaces stale adaptation proposals safely and never invokes the conversation provider for adaptation decisions.
- Training — omitted exercises can be reactivated while the session remains
  `EnCurso`; reactivation restores the exercise to the authoritative pending resolver
  without altering previously completed sets.

- Frontend Adaptive Training V3 is closed. It configures today's conditions,
  generates and reviews the adapted proposal, presents structured before/after
  changes, supports temporary conversation and explicitly confirms the proposal
  to create the backend-owned active training session.

- Adaptive Training confirmation handles idempotent success, stale proposals,
  existing active-session recovery and direct navigation into Training.

- Coach Hub exposes Adaptive Training through the existing routine/day selection flow;
  Home and routine detail retain their contextual entries.

- Frontend Routine Planner V2 is closed with proposal generation, review,
  temporary conversation and explicit confirmation/persistence.

- The shared Groq conversation provider retries once with a larger output budget
  when the provider reports `incomplete` due to `max_output_tokens`;
  partial answers are never returned as completed responses.

## Entrenate Coach

Entrenate Coach is the premium intelligent layer of Entrenate.

### Product placement

- Coach is a standalone premium product area inside Entrenate.
- Coach has its own entry point in the primary navigation.
- Coach Hub is the root surface for Coach capabilities.
- Coach follows the existing Acero Térmico V5 visual system.
- Planned capabilities must not expose functional flows before implementation.
- Unavailable capabilities may appear only as clearly disabled / coming-soon entries.

### Coach capabilities

Available:

- Progress Coach
- Routine Planner proposal generation
- Routine Planner confirmation
- Adaptive Training
- Live Coach V1 in Training and History

Planned:

- Nutrition Coach
- Proactive Coach

### Progress Coach backend

Progress V1.0 / V1.1:

- deterministic progress analysis;
- deterministic recommendation engine;
- authenticated endpoint:
  `GET /api/coach/progress/exercises/{exerciseId}`.

Progress V1.2:

- deterministic explanation added to the progress response.

Progress V1.3:

- structured Application conversation context;
- controlled prompt builder;
- provider-agnostic conversation contract;
- Groq provider implementation;
- authenticated stateless conversation endpoint:
  `POST /api/coach/progress/exercises/{exerciseId}/conversation`;
- real E2E flow validated against PostgreSQL + Groq.

### Routine Planner backend

Routine Planner V2.0–V2.4:

- deterministic weekly structure, exercise selection and prescription;
- complete in-memory proposal with canonical hash and content-derived ID.

Routine Planner V2.5a:

- authenticated, stateless proposal endpoint:
  `POST /api/coach/routine-planner/proposals`;
- no draft persistence.

Routine Planner V2.5b:

- authenticated confirmation endpoint:
  `POST /api/coach/routine-planner/proposals/{proposalId}/confirm`;
- backend regeneration and stale-proposal detection;
- transactional activation and idempotent persistence scoped by user.

Routine Planner V2.6:

- authenticated stateless conversation endpoint:
  `POST /api/coach/routine-planner/proposals/{proposalId}/conversation`;
- shared provider output-limit handling applies equally to Routine Planner and
  Progress Coach without changing their API contracts.

### Live Coach backend / Training integration

Live Coach V1 builds on the V0 Training foundation:

- authenticated STT through Groq Speech-to-Text;
- authenticated TTS through ElevenLabs;
- deterministic and grounded contextual session queries;
- server-side ephemeral pending actions;
- voice and tactile confirmation/cancellation;
- voice correction of pending `RegisterCurrentSet` proposals;
- authoritative set registration through Training commands;
- deterministic rest timer start/stop/query flows;
- automatic prescribed rest after successful set confirmation;
- deterministic performance/session queries;
- explicit exercise omission through Training domain state;
- Training synchronization after Coach mutations;
- stale, expiry, ownership, concurrency and single-use protections.

Current Live Coach mutations must always operate through controlled backend-owned
contracts and authoritative Training state.

- Live Coach V0 — semantic exercise navigation is closed: deterministic voice commands can navigate visually to the first or last exercise, to exercises by structured muscle group, and to the next matching exercise using the visible exercise as cursor. Navigation remains visual-only, omitted exercises remain viewable without reactivation, and authoritative Training state continues to be owned by `CurrentPendingTrainingSetResolver`.
### Coach principles

- Deterministic engines and product rules are the source of truth.
- The LLM explains and converses but does not decide progression.
- LLM output cannot contradict the structured Coach decision.
- Coach must not invent training data.
- Provider-specific infrastructure must remain replaceable.
- Mutations must respect Domain/Application rules.
- Live Coach mutations must use explicit deterministic routing and authoritative
  Training state.
- Pending mutations remain server-side, ephemeral and single-use.
- Mutations that can discard or materially alter training state require explicit
  confirmation.
- Client snapshots are advisory for transient state and must not override
  authoritative Training data.
- Future Coach capabilities must not be implemented prematurely.

### Frontend Progress Coach V1

Closed:

- Coach is available as the fifth primary navigation destination.
- Coach Hub exposes Progress as its active entry.
- Progress Coach exercise selection and deterministic analysis are available.
- Temporary, non-persistent Progress Coach conversation is available.
- Loading, empty, error, retry, insufficient-data and disabled states are covered.
- Nutrition Coach remains disabled as a coming-soon capability.

Coming-soon entries:

- Nutrition Coach

### Frontend Routine Planner V2

Completed:

- Coach Hub exposes Routine Planner as an available capability.
- The entry screen presents the user's current training-profile context.
- `Generar propuesta` opens a real preview generated through
  `POST /api/coach/routine-planner/proposals`.
- The preview presents feasibility, structure, availability, weekly calendar
  and collapsible sessions with complete exercise prescription.
- Planner warnings and feasibility restrictions are presented in natural
  language without exposing diagnostic codes or internal identifiers.
- Temporary, non-persistent conversation about the current proposal is
  available and handles stale proposals through explicit regeneration.
- Valid proposals can be explicitly confirmed and persisted through the
  backend-owned confirmation contract.
- Confirmation handles idempotent success, stale proposals and navigation to
  the real routine detail; `NotFeasible` proposals remain reviewable but cannot
  be confirmed.

Next:

- Frontend Routine Planner V2 is closed.

## Onboarding

- Welcome completed.
- Primary objective completed.
- Experience completed.
- Weekly training days completed.
- Preferred training days completed.
- Training duration completed.
- Training environment completed.
- Equipment completed.
- Age completed.
- Weight completed.
- Sex completed.
- Onboarding V5 closed.

## Exercise Demo

- The neutral Exercise Demo V2 system is canonical.
- GymBro and legacy demos have been removed.

