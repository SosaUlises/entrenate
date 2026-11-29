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

- **Security Hardening — Security 1.3 · Privacy & Sensitive Data — CLOSED locally.**
  Progress prompts omit the internal exercise ID. API diagnostics omit raw
  exceptions and model-binding values. Reset pages prohibit referrers and
  caching. Browser onboarding frequency and Live Coach voice preferences are
  account-scoped, and expired Live Coach entries are swept periodically.
  Release build, 824 backend tests, EF model check, frontend `check:screen`
  and the directed secret scan passed. The next engineering milestone is
  Technology Upgrade. Provider retention, hosting settings and the beta data
  request procedure still need operational verification.
  See the [internal privacy reference](security/privacy-and-data-handling.md).
- **Security Hardening — Security 1.2 · AI Provider Protection — CLOSED.**
  Independent in-memory rate and concurrency limits protect conversation, STT
  and TTS. Conversation shares one budget across Coach modules and charges
  each outbound attempt, including retries. Live deterministic commands
  retain their existing Training workflow. STT enforces multipart and file
  limits plus provider-verified duration. Release build, 822 backend tests,
  EF model check and frontend `check:screen` passed. Before rollout, verify
  provider configuration and calibrate per-replica budgets in staging.
  See the [deployment notes](../backend/DEPLOYMENT.md#protección-de-proveedores-de-coach).
- **Security Hardening — Security 1.1 · Authentication Rate Limiting — CLOSED.**
  Five independent, configurable policies protect login, registration, password
  recovery, reset and change. The Release build, 817 backend tests, EF model
  check and frontend `check:screen` passed. Local HTTP tests cover quota recovery, trusted
  forwarding and generic recovery responses. Before rollout, validate
  the configured Render proxy chain and Vercel signing setup in staging.
  Counters remain in memory per replica. See the
  [deployment notes](../backend/DEPLOYMENT.md#límites-de-autenticación-y-proxies).
- **Security Hardening — Security 1.0 · Live Coach TTS ownership — CLOSED.**
  Only the authenticated owner can synthesize a cached Coach response, with
  replay available within the existing 60-second window. TTS diagnostics
  retain status and failure category without credential fragments or provider
  response bodies. Release build, all 811 backend tests and the EF Core model
  check passed. TTS tests use simulated providers.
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

