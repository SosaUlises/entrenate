# Entrenate project status

## Visual system

- **Approved canonical direction:** **Inteligencia en movimiento** ([`DESIGN.md`](../DESIGN.md)) is the canonical visual system progressively replacing **Acero Térmico V5**.
- **Current runtime implementation:** **Fase 01 — Foundations & Shared UI** (`01.A` `e48ced1`, `01.B` `86d2825`, `01.C` `58e7372`), **Fase 02.A — AppShell & Coach First Navigation** (`8a328a3`), **Fase 02.B — Coach Home V2** (`e4dfd1a`), **Fase 03.A.1 — Conversation Design System & Progress Coach** (`5781382`), **Fase 03.A.2.1 — Routine Planner V2** (`4dec2aa`), **Fase 03.A.2.2 — Adaptive Training V2** (`2635312`) and **Fase 03.A.2.3 — Post-Session Coach V2.1 (Information Simplification + Performance Semantics Polish)** (`618a52d`) are closed and visually approved on `feat/redesign` (automated interactive browser QA remains explicitly documented as pending; Training, Routines, Progress detail, History list, Exercises, Onboarding, Auth and Profile have not been redesigned yet). **Fase 03.B.0 — Global Coach Orchestrator · Architecture Definition** is documented in [`docs/architecture/global-coach-orchestrator.md`](architecture/global-coach-orchestrator.md) and **awaiting approval before starting `03.B.1`**.
- **Migration plan & audit:** [`docs/design-migration.md`](design-migration.md) tracks component inventory, classification, dependencies, risks and phase status.
- Coach shares the canonical visual system and does not introduce a separate visual identity.

## Brand

- The official wordmark uses Blanco Técnico with a ThermalAccent copper detail.
- Master: `frontend/public/brand/entrenate-wordmark-master.png` (preserved as official asset; do not recolor or redraw without explicit review).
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

## Visual migration — Inteligencia en movimiento

- **Fase 00 — Consolidación documental y auditoría de migración — COMPLETED (documentation & audit only; zero runtime code changes).**
  - Consolidated the 11 approved design stages into [`DESIGN.md`](../DESIGN.md) with schema-compatible frontmatter and retired the temporary draft file.
  - Updated [`docs/design-system.md`](design-system.md) as the frontend implementation contract and synchronized visual/Coach references in `AGENTS.md`, `PRODUCT.md`, `docs/frontend-architecture.md` and `docs/coach.md`.
  - Audited `frontend/src/` and `frontend/public/` and created [`docs/design-migration.md`](design-migration.md) with component inventory, `REUSE`/`UPDATE`/`CREATE`/`RETIRE`/`BLOCKED` classification, functional dependencies, regression risks and phased rollout plan.
- **Fase 01.A — Visual Foundations & Shared UI — CLOSED (committed `e48ced1`; implementation and visuals approved; automated interactive browser checks remain pending).**
  - Updated `frontend/src/app/globals.css` with Obsidiana/Grafito/Cerámica/Térmico/Titanio tokens, `--border-control: #707680`, semantic colors, radii (`8/12/16/20/24px`), motion durations/curves, `@layer base` cascade fix (restoring Manrope `600` on buttons and link text colors), autofill/selection/focus rules, `.tabular-data`, `.ds-skeleton-pulse` (`0.72–1.0` with reduced motion), preserved transitional `--steel: var(--info)`, retired unused `--secondary`, and replaced hardcoded V5 `rgba()` values in foundation rules.
  - Migrated `frontend/src/app/layout.tsx` to `Space_Grotesk` (`600, 700`) + `Manrope` (`400–700`) and audited/normalized all inline `--font-raleway` and `font-extrabold`/`800` references without losing hierarchy.
  - Evolved `Button` (solid ceramic `primary` with obsidian content, muted semantic `destructive`, sizes `sm 44 / md 48 / lg 56 / xl 64`, `scale 0.98`, audited 124 usages with 0 primary contrast overrides), `Input` (`52px`, `16px`, `#707680` editable border), `PasswordInput` (`44px` toggle) and `Alert` (non-color icon cues), preserving `FormField` and `Spinner`.
  - Added shared primitives `Chip`, `SegmentedControl`, `BottomSheet` (with background scroll lock and focus return) and `Skeleton` (`--surface-active`), built the dev-only visual lab at `/dev/design-system` (verified HTTP 404 in production `next start`), and updated `.impeccable/design.json`.
- **Fase 01.B — Coach Identity & Voice UI — CLOSED (committed `86d2825`; implementation and visuals approved after Coach Personality Polish; automated interactive browser checks remain pending).**
  - Implemented `CoachEyes` (`coach-eyes.tsx` + `coach-eyes-geometry.ts`) with reference ceramic two-eye geometry (72u diameter, 20u gap, explicit visible eye-width `size` inside gesture-safe viewBox `-22 -30 208 132`), interruptible 320 ms Organic Morph across 9 refined expressions (sharpened Attention vs Surprise, capsule Concentration vs softer/lower Relaxed, empathetic lifted-inner Concern; mathematically verified across all 81 directed transitions / 891 frames with 0 self-intersections, 0 inversions, min gap 13.00u), 9 independent operational states, 9 transient gestures with contextual return, variable 4–9 s ambient blinks paused offscreen/hidden, optional external audio reactivity (never faked), `prefers-reduced-motion` static fallback, and zero per-frame React re-renders.
  - Implemented `VoiceMicButton` (44/56/76 px, 7 states, symmetric 3-column slot keeping the mic centered when cancel-capture appears, separate accessible controls, no voice/API coupling) and `AudioWaveform` (thermal listening / ceramic responding / static idle, horizontally symmetric rounded bars, 3 densities, no fake audio activity).
  - Expanded `/dev/design-system` with **Coach Lab** (including 8 transient contextual scenarios and eye-vs-SVG dimension visibility) and **Voice Lab** (100% local simulation explicitly labeled; zero mic permissions or AI calls).
- **Fase 01.C — Design System Consolidation & Validation — CLOSED (Foundations implemented and visually approved; automated interactive browser checks remain explicitly pending).**
  - Promoted the zero-dependency 81-transition geometric verifier to `frontend/scripts/verify-coach-morph.mjs` (0 failures across 891 frames).
  - Verified total isolation in `frontend/src/components/ui/` and `frontend/src/app/dev/` (0 API calls, mic permissions or feature imports) and 0 unintended changes in `backend/`, `frontend/package.json` or `frontend/public/`.
  - Synchronized `docs/design-system.md`, `.impeccable/design.json` (added `Coach Eyes` and `Voice Mic Button` entries), `docs/design-migration.md` and `docs/PROJECT-STATUS.md`, and completed read-only preliminary inventory for **Fase 02 — Coach Home & AppShell**.
  - Executed `eslint`, `tsc --noEmit`, `next build` (33/33), `check:quick`, `verify-coach-morph.mjs` and production `next start` smoke tests (404 on `/dev/design-system`, 307 on `/`, 200 across 8 representative routes).
- **Fase 02.A — AppShell & Coach First Navigation — CLOSED (committed `8a328a3`; visuals approved; automated interactive browser QA remains pending).**
  - Migrated `frontend/src/components/layout/app-shell.tsx` to the integrated 3-destination Coach First navigation (`Entrenar` → `/routines`, `Coach` → `/home`, `Mi actividad` → `/progress`) directly on Obsidiana with subtle `#383C42` top divider, no floating card/capsule, Lucide `Dumbbell` / `ChartNoAxesCombined` and compact neutral `CoachEyes` aligned in a common optical box, Manrope `13px/600` labels, `20×2px` thermal active indicator without layout shift, and `aria-current="page"`.
  - Added segment/tree route resolution in `frontend/src/components/layout/app-navigation.ts` (including `/exercises/[id]/progress` under `Mi actividad`, `/exercises` under `Entrenar`, `/home` and `/coach/*` under `Coach`, `/profile` without ambiguous tab highlight, and preserved immersive bottom-nav exclusions for Training, routine exercise pickers and history detail) and retired `frontend/src/components/layout/bottom-nav-icons.tsx`.
  - Updated `/home` shell header to official `BrandMark` left + `44×44px` circular account menu (`Perfil` + `Cerrar sesión`) right, centered desktop Coach Home column (`600px` content reference) without narrowing other feature screens, and prepared an optional `bottomSlot` region without rendering a composer or reserving empty space.
  - Preserved reachability of all existing features without redesigning them by adding minimal contextual links to `/exercises` in `RoutinesContent`, `/history` in `ProgressHubContent` and transitional `/coach` access in `HomeContent`.
- **Fase 02.B — Coach Home V2 — CLOSED (committed `e4dfd1a`; visually approved in mobile, desktop and BottomSheet; automated interactive browser QA remains pending).**
  - Audited `entrenate-wordmark-master.png` transparent margins (84.8% visible width) and calibrated `BrandMark` `size="header"` to `168–174px` (~143–148px visible width) with optical left alignment in `AppShell` without modifying the official PNG asset.
  - Exported `chipClassName` from `frontend/src/components/ui/chip.tsx` so navigation tool accesses reuse the exact shared `Chip` visual contract.
  - Rebuilt `frontend/src/features/home/components/home-content.tsx` to Coach Home V2 (`docs/design/screens/01-coach-home.md`): live `CoachEyes` presence directly on Obsidiana (`128px` standard / `112px` compact viewport height), Space Grotesk greeting + Manrope subtitle, a single reusable Grafito contextual sports card covering all 7 real states (no routines, single routine, multiple routines, active session, stale pending recovery, ready-to-finish, loading/error) with contextual Lucide icons (`CalendarDays` / `Play`) on primary actions and without fake progress bars or invented next-session claims, and 2–3 compact `Chip` tool accesses (`¿En qué te ayudo?`) to real Coach capabilities without any fake composer or voice UI.
  - Extracted `frontend/src/features/home/components/session-picker-sheet.tsx` on shared `BottomSheet` (`24px` overlay radius, Grafito, sticky `56px` ceramic confirmation CTA with `Play` icon, explicit day selection without auto-start, routine list + search when >= 7 routines, `"Adaptar hoy"` link on active routines, duplicate-submit prevention, conflict handling and `ActiveSessionRecoveryDialog` reuse).
- **Fase 03.A.1 — Conversation Design System & Progress Coach — CLOSED (committed `5781382`; visually approved in mobile and desktop + Visual Polish applied; automated interactive browser QA remains pending).**
  - Created decoupled, reusable conversation UI primitives in `frontend/src/components/conversation/` (`ConversationShell` immersive modal/page with focus return and background scroll lock, `ConversationHeader` with centered 48 px `CoachEyes` and context label, `ConversationThread` with non-intrusive bottom auto-scroll and jump-to-latest control, `UserMessage`, open `CoachMessage` in Manrope `16 px / 400` `leading-[1.6]` with static 32 px `CoachEyes` and `structuredContent` slot, `ConversationComposer` Grafito 20 px textual-only with bounded auto-grow, IME-safe Enter/Shift+Enter, 500-char limit with counter visually hidden when empty and warning near limit without layout shift plus future `trailingSlot`, `ConversationProcessing`, `ConversationError` and `ConversationEmptyState`). Zero service, API or provider coupling inside the shared primitives.
  - Migrated `frontend/src/features/coach/components/progress-coach-conversation-sheet.tsx` to the shared conversation system, preserving `exerciseId` isolation (`key={exerciseId}`), `requestEpochRef` late-response invalidation, ephemeral local thread + draft preservation while mounted, explicit single-turn notice (*"Conversación temporal. Cada consulta se responde de forma independiente."*), confirmed clear-thread action (`Trash2` + `BottomSheet`), 3 real suggestion chips backed by `POST /api/coach/progress/exercises/{exerciseId}/conversation`, `CoachResponseMarkdown` safe rendering, `coach-provider-errors.ts` handling and retry without duplicate turns.
  - Logged functional Coach quality & multi-turn backlog items for **Fase 03.B** in `docs/design-migration.md` (natural Rioplatense tone, avoiding internal algorithm jargon, distinguishing single below-target exposure from multi-record negative trends, evidence-grounded advice and real server multi-turn context).
- **Fase 03.A.2.1 — Routine Planner V2 — CLOSED (committed `4dec2aa`; visually approved + Visual Polish applied; automated interactive browser QA remains pending).**
  - Migrated `frontend/src/features/coach/components/routine-planner-entry.tsx` (`/coach/routines`) to `CoachEyes` 128 px (112 px compact), *"Construyamos tu rutina."*, single Grafito Training Profile summary card with *"Editar mi perfil"* (`/profile`), primary ceramic 56 px CTA *"Preparar mi rutina"* and support copy.
  - Migrated `frontend/src/features/coach/components/routine-planner-proposal-preview.tsx` (`/coach/routines/proposal`) to concentration `CoachEyes` generation state, protagonist Grafito summary card with accurate structured metrics (days, exercise occurrences with unique count when distinct, total planned sets separated from weekly effective muscle volume, estimated duration), non-collapsed translated diagnostics, expandable weekly days (`rounded-card` 16 px, compact by default, Space Grotesk tabular sets/reps) and expandable weekly effective muscle volume with neutral Titanium relative-comparison bars.
  - Migrated `frontend/src/features/coach/components/routine-planner-conversation-sheet.tsx` onto shared `frontend/src/components/conversation/` (`CoachEyes` 48 px, 500-char verified limit, `sensitiveValues` sanitization, 3 real explanatory suggestions, `isStale` 409 recovery and confirmed clear action) and `frontend/src/features/coach/components/routine-planner-confirmation-sheet.tsx` onto shared `BottomSheet` (`24 px`, conditional active-routine scope, non-presumptuous observation reminder, idempotent confirmation preserving hash/ownership and truthful `createdNow` / `isActive` result handling).
  - Logged future Routine Planner engine evaluation items in `docs/design-migration.md` (available vs estimated duration vs weekly target volume, duration estimator criteria, cases with spare time yet unreachable volume, natural conversational tone & terminology).
- **Fase 03.A.2.2 — Adaptive Training V2 — CLOSED (committed `2635312`; visually approved + Visual Polish applied; automated interactive browser QA remains pending).**
  - Refactored `frontend/src/features/coach/components/adaptive-training-setup.tsx` (`/coach/adaptive-training/[routineId]/[routineDayId]`) with `CoachEyes` Attention 128 px (112 px compact), *"¿Qué cambia hoy?"*, compact original session summary, time presets (30/40/45/60/90 min + *"Sin límite adicional"* default + *"Otro"* 15–240 min), `SegmentedControl` Normal / Más liviano, 3-mode equipment selector (`null` habitual / custom with Select-all & Deselect-all / `[]` none) and excluded exercises, Concentration generation state and form-state preservation on back/error.
  - Extracted `frontend/src/features/coach/components/adaptive-training-proposal-review.tsx` with protagonist Grafito summary card, thermal neutral *"Adaptada para hoy"* badge distinguished from real warnings, Titanium (original) vs Thermal (adapted) common-scale duration comparison bars, tabular Space Grotesk exercise/set deltas, non-duplicated blocking/warning diagnostics, expandable grouped *"Qué cambié y por qué"* covering all 7 `SessionAdaptationChangeType` values with RIR explained as reps in reserve, and `SegmentedControl` Adaptado / Original using Routine Planner prescription rows.
  - Migrated `frontend/src/features/coach/components/adaptive-training-conversation-sheet.tsx` onto shared `frontend/src/components/conversation/` (`CoachEyes` 48 px, 500-char limit, exact `SessionAdaptationRequest` snapshot, full `sensitiveValues`, `isStale` 409 recovery and confirmed clear action) and `frontend/src/features/coach/components/adaptive-training-confirmation-sheet.tsx` onto shared `BottomSheet` (`24 px`, *"¿Empezamos a entrenar?"*, `"Confirmar e iniciar"` with `Play`, preserving 409 `ActiveSessionRecoveryDialog` vs `stale` distinction and direct `/training` redirect).
- **Fase 03.A.2.3 — Post-Session Coach V2.1 (Information Simplification + Performance Semantics Polish) — CLOSED (committed `618a52d`; visually approved; automated interactive browser QA remains pending).**
  - Unified completed-session `/history/[id]` across `history-detail-content.tsx`, `post-session-coach-summary.tsx` and `post-session-detail-sections.tsx` into a 3-level Coach First hierarchy (preserving non-completed sessions untouched) and applied **Performance Semantics Polish** across frontend presentation and `PostSessionCoachAnswerResolver.cs` (with 17 passing unit tests in `PostSessionCoachSummaryEngineTests.cs`): explicit separation between repetition compliance (*"Repeticiones dentro del objetivo"* / *"Repeticiones por debajo del objetivo"*), effort/RIR (*"Mayor esfuerzo del previsto (RIR por debajo del objetivo)"*, explicitly clarifying proximity to failure is not automatically poor performance), and strict data-insufficiency distinction (`RIR 0` vs `RIR null` vs missing RIR target, separate rep vs effort denominators, *"Repeticiones dentro del objetivo · esfuerzo no evaluable"*). Future sports-review items (target RIR selection, proximity-to-failure context, performance/effort/recovery interplay, comparable historical baselines, contextual progression, cross-module Coach consistency) logged in `docs/design/screens/05-post-session-coach.md` and `docs/design-migration.md`.
- **Fase 03.B.0 — Global Coach Orchestrator · Architecture Definition — CLOSED (committed `bdc0dbb`; approved; zero runtime code changes).**
  - Created [`docs/architecture/global-coach-orchestrator.md`](architecture/global-coach-orchestrator.md) with approved architectural decisions: independent `IGlobalCoachModelProvider` preserving `ICoachConversationProvider`, bounded Groq structured-output spike in `03.B.1`, 90-day configurable conversation retention (pending pre-production privacy validation), 6-turn window + persisted structured references, 30-minute proposal expiration distinct from staleness, 1 primary capability per turn, explicit card + endpoint confirmation, Home integration after `03.B.5`, 30 msg / 5 min HTTP rate limit calibrated alongside `AiProviderProtection`, independent Live Coach handoff, and a centralized sports personality/communication contract planned for `03.B.3`.
- **Fase 03.B.1 — Global Context Foundation — CLOSED (committed `3289de4`; approved; no operational orchestrator or public endpoints yet).**
  - Implemented internal contracts (`GlobalCoachSnapshot`, `GlobalCoachModelContext`, `GlobalCoachContextOptions` with startup validation), `IGlobalCoachContextBuilder`/`GlobalCoachContextBuilder` and ISP-focused `IGlobalCoachContextReadStore`/`GlobalCoachContextReadStore` (4 bounded `AsNoTracking` SQL projections for base snapshot + on-demand specialized context reusing existing repositories, zero UUIDs/PII in model-facing context, char-budget enforcement and schedule ambiguity flags).
  - Executed synthetic Groq Structured Outputs spike (temporary scratch script outside git) against `POST /responses` (`openai/gpt-oss-120b`), confirming `json_schema` `strict: true` support and documenting `HTTP 400` truncation behavior (`json_validate_failed`), `json_object` enum drift, clean cancellation, and mandatory backend validation. Live PostgreSQL relational verification completed in `03.B.2`.
- **Fase 03.B.2 — Conversation Persistence — CLOSED (committed `fd6f7f1`; approved; scheduled retention purge job registered as a `03.B.5` prerequisite before `03.C`).**
  - Added Domain entities `ConversacionCoach` and `TurnoConversacionalCoach` (`EstadoTurnoConversacionalCoach`: `Procesando` / `Completado` / `Fallido`), Application contracts/validation (`GlobalCoachPersistenceOptions` with `ValidateOnStart`, `GlobalCoachStructuredState`, `IGlobalCoachConversationService`/`GlobalCoachConversationService`), Infrastructure `GlobalCoachConversationStore` (including `SupersededTurn` guard preventing retries of older failed turns after newer turns exist) and EF Core migration `20261203110448_AddGlobalCoachConversationPersistence` (`xmin` concurrency token, unique `(ConversacionId, ClientTurnId)` and `(ConversacionId, Secuencia)`, partial unique index `WHERE "Estado" = 1`, cascade delete preserving all sports tables, 6-turn context window and paginated history).
  - Validated with full Release suite (`818` Application + `55` Infrastructure including live disposable PostgreSQL 19 relational tests covering migration, ownership, concurrent idempotency races, superseded-turn rejection, single-processing concurrency, abandoned lease takeover, stale-attempt rejection, delete-during-processing, 90-day retention purge and `03.B.1` `GlobalCoachContextReadStore`).
- **Fase 03.B.3 — Intent Routing & Read-Only Coach — CLOSED (approved after Grounding & Conversational Quality Polish; read-only backend API validated end-to-end with real Groq + disposable PostgreSQL 19; heuristic contradiction guard is explicitly not a formal semantic validator; preserved pending items: cross-module sports review, structured-content motor terminology, personality refinement, provider quotas, HTTP rate-limit window recovery and scheduled conversation cleanup in `03.B.5`).**
  - Implemented `IGlobalCoachModelProvider`/`GroqGlobalCoachModelProvider` (strict `json_schema` classification + bounded reply generation preserving `ICoachConversationProvider`), `GlobalCoachModelOptions` (`TotalTurnBudgetSeconds = 45 < ProcessingLeaseSeconds = 60`), centralized `GlobalCoachPersonality` with backend sanitizer, `GlobalCoachProgressGrounding` (separating RIR data availability from actual RIR values, target alignment and historical trend, deterministic effort answers, and heuristic contradiction guard with deterministic fallback), `GlobalCoachEntityResolver` (prioritizing current context and active routine exercises on disambiguation), hybrid `GlobalCoachIntentRouter` (13 closed intents distinguishing conceptual `GeneralGuidance` from personal `ProgressQuery`), read-only `GlobalCoachCapabilityDispatcher` (proportionate profile answers, `GetCoachProgressQuery` + `GetRecentExerciseExposuresAsync`, `GetPostSessionCoachSummaryQuery` + `PostSessionCoachAnswerResolver` preserving Performance Semantics Polish), `GlobalCoachResponseComposer`, `GlobalCoachOrchestrator`, migration `AddGlobalCoachTurnStructuredPayload`, `GlobalCoachController` (`/api/coach/global/conversations`) and HTTP rate limiting (`30` turns / `5 min` per user).
  - Validated with Release build (0 warnings, 0 errors), 914 passing backend tests (`853` Application + `61` Infrastructure including real PostgreSQL 19 relational tests), 0 pending EF Core model changes, focused real-Groq E2E QA across all priority scenarios and critical RIR fixtures, real-LLM prompt injection resistance, and normalized SHA-256 content-hash verification across all 10 sports tables (zero mutations).
- **Fase 03.B.4 — Proposal Orchestration — CLOSED (approved after atomic turn+proposal publication, compound verbal-confirmation preservation, HTTP concurrent confirmation for Routine Planner & Adaptive Training, and post-restart Adaptive Training reconciliation; 934/934 backend tests passing).**
  - Implemented `PropuestaConversacionCoach` (`EstadoPropuestaConversacionCoach` 8-state machine, `TipoPropuestaConversacionCoach`, `xmin` concurrency token, partial unique indexes for single active `PendienteConfirmacion` and `Confirmando` per conversation, migration `AddGlobalCoachProposalPersistence`), `GlobalCoachProposalOptions` (`ProposalExpirationMinutes = 30`, `ValidateOnStart()`), `IGlobalCoachProposalStore`/`GlobalCoachProposalStore` (including `FindReconciledResourceAsync` against `Rutinas` and `SesionesAdaptacion` + delete/purge protection for in-flight/uncertain proposals), `IGlobalCoachProposalService`/`GlobalCoachProposalService`, `GlobalCoachProposalParameterExtractor`, real Routine Planner and Adaptive Training MediatR orchestration with multi-turn refinement and verbal confirmation blocker, and `GlobalCoachController` endpoints (`GET/POST confirm/POST cancel` under `/api/coach/global/conversations/{conversationId}/proposals/{proposalId}`).
  - Validated with Release build (0 warnings, 0 errors), 930 passing backend tests (`867` Application + `63` Infrastructure including real PostgreSQL 19 proposal tests), 0 pending EF Core model changes, and autonomous E2E QA across Scenarios A–G (routine creation + replay, adaptive refinement + replacement + original routine SHA-256 unchanged, cancel, staleness, cross-user security + real-Groq prompt injection, API restart persistence, and uncertain-outcome crash reconciliation).
- **Fase 03.B.5 — Backend Integration & Hardening — CLOSED (committed `21a2703`; backend ready for frontend integration `03.C` and validated in development — NOT production-ready).**
  - Implemented scheduled retention cleanup (`GlobalCoachRetentionCleanupService` `BackgroundService` with bounded batches, `ValidateOnStart` options and `DeferredForReconciliationCount` reporting — note: `PurgeExpiredConversationsAsync` batch/deferral logic is verified directly in real PostgreSQL 19 relational tests, while wall-clock `PeriodicTimer` background execution was not tested over real 60-minute intervals), live proposal state hydration on `GET /turns` and `POST /turns` replay (`RefreshProposalSummaryAsync`), `coach-global-management` HTTP rate limiting (`60` / `5 min` per user, in-memory per instance), privacy-safe `GlobalCoachDiagnostics` (`Meter("Entrenate.GlobalCoach")`), read-only verification of all handoff routes against `frontend/src/app/`, and frontend contract reference ([`docs/architecture/global-coach-contracts.md`](architecture/global-coach-contracts.md)).
  - Reproducible versioned tests (`936/936` passing: `870` Application + `66` Infrastructure with real PostgreSQL 19) cover core unit, orchestration, grounding, concurrency, reconciliation and retention invariants; live Groq E2E and short-window HTTP rate-limit recovery were validated via temporary disposable QA scripts cleaned up after execution. Timing budgets and heuristic grounding/injection guards are documented as defense-in-depth, not absolute guarantees.
  - Preserved Production Readiness items: distributed rate limiting, account deletion & data export (must cover `ConversacionesCoach`, `TurnosConversacionalesCoach`, `PropuestasConversacionCoach`), operational reconciliation of abandoned uncertain proposals, final privacy/retention policies, quota/cost calibration, production observability, CI/CD & staging, and cross-module sports review.
- **Fase 03.C.0 — Global Coach · UX & Integration Audit — CLOSED (read-only audit completed; Coach Home V2 visual & functional direction approved).**
- **Fase 03.C.1 — Global Coach · Global Conversation Foundation — CLOSED (committed `92d3690`; approved).**
  - Implemented `frontend/src/features/coach/global/` (`global-coach.types.ts`, defensive runtime payload/schemaVersion/proposal/handoff allowlist validator `global-coach-validation.ts`, safe HTTP/provider/conflict error mapper `global-coach-errors.ts` without inferring conflict subtypes from raw backend text, TTL-bounded user-scoped recoverable Home→conversation handoff `global-coach-handoff-draft.ts`, typed HTTP service `global-coach.service.ts` exclusively targeting `/api/coach/global/...`, `"use server"` actions `global-coach.actions.ts` for all 8 endpoints, and reusable hooks `useGlobalCoachConversation` + `useGlobalCoachStarter` with `clientTurnId` retry stability, double-submit protection, pagination merge and `requestEpochRef` stale-response isolation).
  - Applied minimal backwards-compatible shared extensions: `ConversationThread` optional `onLoadOlder`/`hasOlderMessages`/`isLoadingOlder` with scroll-position preservation, and `app-navigation.ts` `isGlobalCoachConversationPath` (`/coach/c/[conversationId]` immersive exclusion from Bottom Nav under `coach` section).
- **Fase 03.C.2 — Global Coach · Coach Home Experience + Final Experience Polish + Composer & Message Micro Polish — CLOSED (approved; enabled in local dev via `NEXT_PUBLIC_GLOBAL_COACH_ENABLED=true`).**
  - Integrated real `ConversationComposer` in `/home` via `AppShellBottomSlot` (capsule `54 px` single-line → `20 px` multiline, discrete `border-border`, placeholder «Decime qué necesitás...», no voice UI, collapsed empty footer row, dynamic `<main>` bottom padding via `ResizeObserver` with cleanup), beginner-oriented educational & conversational prompt suggestions (`frontend/src/features/home/home-coach-suggestions.ts`, replacing redundant routine-creation chip with «¿Cuántos días debería entrenar?»), tightened responsive vertical rhythm (all 3 suggestions visible above composer on `390×844` and `1440×900`; primary CTA visible above fold on `320×568` and `360×667`), and preserved all 7 sports states of `getHomeStateAction` (renaming `readyToFinish` card title to «Series completadas», plus exact `02.B` fallback when flag is off).
  - Implemented immersive `/coach/c/[conversationId]` (`frontend/src/app/(app)/coach/c/[conversationId]/page.tsx` + `GlobalCoachConversationView`) using `ConversationShell mode="page"`, compact `ConversationHeader`, refined `UserMessage` (`w-fit max-w-[86%] px-3.5 py-2.5`), open `CoachMessage` without bubble, discrete Acero Térmico `.coach-scrollbar`, refined «Ir al último mensaje» pill (`> 180px` threshold, bottom-right without covering card actions), single-card «Conversación no disponible» state, extended safe `CoachResponseMarkdown` (`#{1,4}` compact headings + `*italic*`), concise contract-driven `select_routine_day` clarification without duplicated question text, sober pending-proposal notice without confirmation UI, allowlisted handoffs, `GlobalCoachConversationSummary.lastSequence` DTO alignment, and logout handoff cleanup in `AppShell`.
  - Refined `GlobalCoachPersonality` instructions for beginner-first conciseness, consistent Rioplatense voseo, avoiding universal RIR-only load progression rules and invented session counts.
  - Validated with 11/11 frontend unit tests (`node --test`), 85/85 backend Application GlobalCoach Release tests, `eslint`, `tsc --noEmit`, `check:quick`, `check:screen` / production `next build` (`flag=true` and `flag=false`), and autonomous headless Chrome CDP visual/functional QA across all 6 viewports (`320×568`–`1440×900`, 0 horizontal overflow) and real Groq + PostgreSQL scenarios.
  - Preserved pending items: native iOS/Android virtual keyboard validation on physical devices; intermittent PostgreSQL race in `Idempotency_HandlesDuplicateConflictReplayRetryAndConcurrentRace` (`ConversationBusy` vs `AlreadyProcessing` under microsecond index collision order — safe 409 rejection, not considered resolved by isolated rerun); cross-module sports audit (including 16 min vs 40 min adaptation estimate behavior); `03.E` conversational quality/naturalness polish, Groq quota-blocked scenarios, and natural reference resolution during pending clarifications.
- **Fase 03.C.3 — Global Coach · Structured Responses V1 + Visual & Information Hierarchy Polish — CLOSED (committed `e0377e5`; visually and functionally approved; zero backend/contract modifications).**
  - Implemented and refined the unified Acero Térmico structured card system under `frontend/src/features/coach/global/components/structured/` (`GlobalCoachStructuredCard`, open borderless `StructuredMetricsGrid` with protagonist Space Grotesk values on top and quiet Manrope labels below, `GlobalCoachHandoffLink`, `TrainingProfileCard`, `RoutineSummaryCard`, `RecentHistoryCard`, `ExerciseProgressCard`, `PostSessionSummaryCard`, `GlobalCoachProposalCard`, `GlobalCoachStructuredContent`) + pure helpers (`global-coach-structured.ts`) integrated into `CoachMessage.structuredContent`.
  - Covers all 7 real `structuredContent.kind` values directly on the Grafito card surface without nested sub-boxes: `training_profile` (Objetivo promoted to title, humanized «Por semana» / «Por sesión» / «N elementos de equipamiento»), `routine_summary` (clean open rows with subtle dividers and tabular ordinals where matched; contractual limitation logged for future typed per-day exercises), `recent_history` (beginner-friendly «Tus últimos entrenamientos», normalized «Sin series registradas» for 0-set sessions, integrated `/history` handoff), `exercise_progress` (beginner-friendly «Entrenamientos analizados/comparables», open evidence section distinguishing data availability from effort intensity, collapsible «Cómo seguir»), `post_session_summary` (3-col open metrics + integrated `/history/{id}` handoff), and `routine_proposal` / `session_adaptation_proposal` (all 8 live backend proposal states + unknown fallback without confirm/cancel controls for `03.C.4`, always-visible deduplicated warnings with internal-token translation, and collapsible «Ver detalle de la propuesta (N)» progressive disclosure).
  - Validated with 22/22 unit tests (`node --test`), `tsc --noEmit`, `eslint`, `check:quick`, `check:screen` (production `next build` `33/33`), `git diff --check`, and autonomous Chrome headless CDP QA across all 7 real backend structured cards, 0-set history session, collapsible proposal detail, live cancelled-proposal reload hydration, active-session `/training` handoff, `/history/{id}` handoff navigation, and all 6 viewports (`320×568`, `360×667`, `390×844`, `430×932`, `768×1024`, `1440×900`, 0 horizontal overflow).
  - Accepted product pending items preserved for future contracts, sports intelligence and Coach personality review (`03.E` / sports audit): text-vs-card redundancy; extensive textual replies; technical terminology such as «sinexperiencia» and «exposiciones recientes»; absence of typed contracts to expand per-day exercises in `routine_summary`; absence of historical time series for charts; Routine Planner duration (`60 min` vs `~24 min`) and volume audit; completed sessions without logged sets (`0 series`); and adaptations whose original estimated duration already fits available time.
- **Conversation Concurrency Hardening — CLOSED (committed `a69a5c6`; backend-only fix; zero frontend, API contract or sports-engine modifications).**
  - Root cause resolved in `GlobalCoachConversationStore.BeginTurnAsync`: under PostgreSQL `READ COMMITTED`, concurrent callers with the same `ClientTurnId` could observe `existing == null` in Step 1 and then observe the winning turn in Step 2 (`ResolveActiveProcessingTurnAsync`), misclassifying the duplicate as `ConversationBusy` instead of `AlreadyProcessing`/`IdempotencyConflict`.
  - Applied per-conversation row locking (`SELECT "Id" AS "Value" FROM "ConversacionesCoach" WHERE "Id" = @id AND "UsuarioId" = @userId FOR UPDATE` via `Database.SqlQuery<Guid>` followed by standard EF Core tracked `FirstOrDefaultAsync` — fixing an initial `Npgsql 42703: no existe la columna e.xmin` failure encountered when `FromSqlInterpolated("SELECT * ... FOR UPDATE")` omitted PostgreSQL's system `xmin` column) in consistent parent→child lock order across `BeginTurnAsync` and `CompleteTurnAsync` (preventing AB–BA deadlocks across turns, proposals, deletion and retention, keeping cross-conversation/cross-user parallelism intact and keeping all Groq/provider calls outside DB transactions), defense-in-depth `ClientTurnId` checks in Step 2, and authoritative `ClassifyRaceOutcomeAsync` (`IdempotencyConflict`, `ReplayedCompleted`, `AlreadyProcessing`, `SupersededTurn`, `ConversationBusy`, `ConversationNotFound`).
  - Reproducible versioned regression tests in `GlobalCoachConversationPostgreSqlTests` (`937/937` total backend tests: `870` Application + `67` Infrastructure, `0` EF Core pending model changes) validated alongside unversioned temporary scratch QA scripts (`repeat-concurrency-30x.ps1`: `30/30` consecutive runs, `0` failures, `506.95s`; `qa-concurrency-http.mjs` / `run-qa-concurrency-http.ps1`: isolated Release `Entrenate.Api` + disposable PostgreSQL 19 covering concurrent turns, replay, ownership, Routine Planner & Adaptive Training concurrent proposal confirmation with exact routine preservation, and 1 real Groq smoke test).
- **Fase 03.C.4 — Global Coach · Proposal Experience V1 + Micro Polish & Final QA — CLOSED (committed `e09caf3`; visually and functionally approved; zero backend/contract/sports-engine modifications).**
  - Added immersive route `/coach/c/[conversationId]/proposals/[proposalId]` (excluded from Bottom Nav via `app-navigation.ts`, protected by `TrainingProfileGate` and `env.globalCoachEnabled`), updated `GlobalCoachProposalCard` with full-width Ceramic primary CTA («Revisar rutina →» / «Revisar adaptación →» / «Revisar entrenamiento →» when pending; secondary link when historical), removed redundant inline detail accordion when full review is accessible, compacted non-blocking planner count warnings («N observaciones para revisar») while preserving blocking alerts verbatim, mapped routine summary «Duración estimada» to «Promedio por sesión» (verified against `Days.Average(...)`), and built defensive runtime payload validation (`global-coach-proposal-validation.ts` wired into `normalizeProposalDetail`, forcing `isConfirmable = false` on incompatible/missing payloads and degrading unknown statuses neutrally).
  - Extracted pure presentational bodies (`RoutinePlannerProposalBody`, `AdaptiveTrainingProposalBody`) from specialized Routine Planner and Adaptive Training views without leaking specialized confirmation actions, added verified no-changes adaptation presentation (`isAdaptationProposalWithoutChanges` / `isSummaryAdaptationWithoutChanges` checking feasibility, `changes.length === 0`, equal duration, and deep exercise/prescription equivalence — rendering «Entrenamiento sin cambios» / «No requiere ajustes» without redundant comparison bars or switcher), refined the 3-tier global review action hierarchy (Primary Ceramic → Secondary Neutral «Volver a la conversación» → Tertiary Destructive text «Cancelar propuesta»), preserved concise semantic clarification prompts across resolved turns, paired with dedicated Global Coach confirmation/cancel `BottomSheet`s (`global-coach-proposal-sheets.tsx`), pre-confirmation `GET` refresh, strict `ResultadoIncierto` separation («Comprobar estado» via `GET` only vs explicit warning «Reintentar confirmación» `BottomSheet`), reused `ActiveSessionRecoveryDialog`, and verified post-execution success views («¡Nueva rutina lista!» / «¡Entrenamiento iniciado!»).
  - Validated with `30/30` frontend unit tests (`11` foundation + `11` structured + `8` proposals including 10-case no-changes regression matrix), `11/11` real PostgreSQL 19 backend proposal/conversation tests, `eslint`, `tsc --noEmit`, `check:quick`, `check:screen` (`flag=false` and `flag=true` builds verified; habitual `.env.local` kept `true`), `git diff --check`, and autonomous Chrome headless CDP + HTTP concurrency QA (2-tab simultaneous confirmation with 1 routine created, `confirm` vs `cancel` atomic exclusivity, lost-response `GET` reconciliation, safe `409` rejection of unreconciled `ResultadoIncierto` retry, `Desactualizada` and `NotFeasible` blocking, cross-user `404` browser & API isolation, Scenarios A–F, all 6 viewports `320×568`–`1440×900` with `0` horizontal overflow, and production `/dev/design-system` HTTP 404).
  - Preserved pending items: `AvailableMinutes` not projected in `GlobalCoachProposalDetailDto`; text-vs-card redundancy & personality (`03.E`); and sports-audit items (routine duration vs profile target, weekly effective volume, beginner RIR, exercise reuse, no-changes adaptation necessity, 0-set sessions, progression comparability).
- **FIX · Unsupported Routine Constraints Guard — CLOSED (backend-only; zero frontend, contract, migration or sports-engine changes).**
  - Resolved the `03.C.4` functional finding where Routine Planning requests with unsupported explicit constraints (such as «Preparame una rutina de piernas», muscle priorities, exercise/equipment exclusions, substitutions, environment overrides, combined constraints, or pain/injury restrictions) bypassed `DetectRoutineProfileMismatch` and invoked parameterless `GenerateRoutineProposalQuery()` to emit an incompatible profile-based proposal.
  - Added pure Application-layer `GlobalCoachRoutineConstraintGuard` wired into `GlobalCoachIntentRouter` and `GlobalCoachCapabilityHandlers` before `GenerateRoutineProposalQuery()`: distinguishes compatible/inclusive requests («rutina completa que incluya piernas», «rutina general, no solamente de piernas»), explicit refusals («No quiero cambiar mi rutina»), safety/pain/injury blocks (no «Usar mi perfil actual» bypass, even on follow-ups like «dale» or «Usar mi perfil actual»), ambiguous muscle requests (`clarify_routine_focus` asking «Entrenar <músculo> hoy» vs «Priorizar <músculo> en mi rutina» with grounded active-routine day matching and singular/plural exercise copy), profile mismatches (frequency/goal/duration/environment), unsupported constraints (muscle priority, routine-level exclusions/substitutions, combined constraints reporting all unsatisfied conditions together), blocks compound acceptances with newly added constraints («Usar mi perfil actual, pero sin sentadillas», «Usar mi perfil actual, pero solamente piernas», «Dale, pero quiero entrenar en casa»), and preserves pending constraints across ambiguous short follow-ups and API restarts without leaking across conversations.
  - Historical proposals strategy: no destructive bulk invalidation or mutation of pre-existing `PropuestasConversacionCoach` rows or sports records; pre-FIX proposals were not validated by this guard, naturally expire after 30 minutes, and remain gated by explicit review + confirmation.
  - Validated with `988/988` Release backend tests (`921` Application including `51` guard regression tests + `67` Infrastructure with real PostgreSQL 19), `30/30` frontend Global Coach unit tests, `0` EF Core pending model changes, isolated HTTP + real Groq + API-restart QA (`13/13` HTTP + `4/4` post-restart assertions, `0` incompatible proposals, `0` sports mutations), and focused headless Chrome CDP browser QA (2 clarification chips, limitation + «Usar mi perfil actual», proposal generation, reload with non-interactive historical chips, and safety block with zero bypass chips).
  - Documented limitations & deferred scope: deterministic lexical detection does not replace formal NLU for arbitrary paraphrases or heavy typos; `GlobalCoachRoutineConstraintGuard` protects `RoutinePlanning` only (clinical/injury protection in `Adaptive Training` remains part of future `V3.1 Discomfort & Restrictions`); personalized routine planning (muscle prioritization, routine-level exclusions/substitutions, free non-routine session generation) and `03.E` conversational quality remain deferred.
- **Fase 03.C.5 — Global Coach · Conversation History V1 — CLOSED (visually and functionally approved; backend metadata/pagination extension + frontend history/new routes; zero DB migrations or sports-engine changes).**
  - Extended `GET /api/coach/global/conversations` additively with `firstUserMessage` (single correlated SQL scalar subquery over `(ConversacionId, Secuencia)`, Unicode-safe 120 text-element truncation, `null` for empty threads, 0 N+1, 0 Groq calls, 0 migrations) and cursor pagination (`cursor`, `paged=true` returning `GlobalCoachConversationPageDto { items, hasMore, nextCursor }` with deterministic `lastActivityAtUtc DESC, conversationId DESC` keyset tie-breaking and `400 Bad Request` on invalid `limit <= 0` / invalid `cursor`, while preserving default `paged=false` array response + `X-Has-More`/`X-Next-Cursor` headers for backwards compatibility).
  - Implemented authenticated immersive routes `/coach/history` (`GlobalCoachHistoryView`) and `/coach/new` (`GlobalCoachNewConversationView` with deferred creation via `useGlobalCoachStarter` so opening and leaving never creates empty threads), plus `History` (`44×44 px`) accesses in Coach Home header (`AppShell`, gated by `env.globalCoachEnabled`) and `GlobalCoachConversationView` header (preserving `CoachEyes` centering, excluded from specialized Coach sheets).
  - Delivered local-timezone `es-AR` «Hoy» / «Anteriores» grouping, open rows with plain-text `firstUserMessage` titles, discrete active-conversation highlight, explicit «Cargar más conversaciones» pagination with deduplication, explicit `BottomSheet` delete confirmation preserving sports records, friendly `409 Conflict` handling for `Confirmando`/`ResultadoIncierto` with «Abrir conversación» link, authoritative lost-response delete verification via `GET /turns?pageSize=1` by `conversationId` (avoiding false positives for conversations outside page 1), 90-day retention note, and loading/empty/error states.
  - Documented spec in [`docs/design/screens/06-coach-history.md`](design/screens/06-coach-history.md). Validated with `993/993` backend Release tests (`924` Application + `69` Infrastructure on real PostgreSQL 19 including concurrent pagination activity shift), `0` EF Core pending model changes, `38/38` frontend unit tests, `eslint`, `tsc --noEmit`, `check:quick`, `check:screen` / production builds (`flag=false` and `flag=true`), isolated HTTP + headless Chrome CDP QA (`7/7` HTTP, `11/11` browser, `12` screenshots, `6/6` viewports `320×568`–`1440×900` with `0` horizontal overflow), and closing QA scenarios A–E (lost DELETE response authoritative check, executed Adaptive Training deletion preserving `SesionesEntrenamiento` and `Rutinas` in PostgreSQL, API restart continuity preserving `confirm_routine_with_current_profile` on the same `conversationId`, navigation during processing + 2-tab delete isolation, and concurrent pagination shift).
  - Accepted V1 limitations preserved for Integration QA (`03.C.6`): unsent composer draft preservation across navigation, definitive operational resolution of stuck `ResultadoIncierto` proposals, and physical-device validation.
- **Fase 03.C.6 — Global Coach · Integration QA & Stabilization — CLOSED (committed `9eb1386`; NOT production-ready).**
  - Audited end-to-end integration across Orchestrator, Intent Router, Routine Constraint Guard, Proposal Lifecycle (`ResultadoIncierto` + obsolete `AttemptId` fencing), Conversation History, Multi-Turn Sports Safety, Concurrency, Security, Performance and Global Voice readiness; documented full report (including initial harness failures and final `11/11` `exit 0` verification) in [`docs/qa/03c6-global-coach-integration-qa.md`](qa/03c6-global-coach-integration-qa.md).
  - Fixed 3 concrete integration defects: (1) P1 `ResultadoIncierto` retry loop in `GlobalCoachProposalService`/`GlobalCoachProposalStore` via explicit `allowTakeoverFromReconciliation` atomic takeover after confirming `FindReconciledResourceAsync == null` and unexpired status (preserving PostgreSQL single-confirming exclusivity, `ConfirmacionAttemptId` fencing against late/obsolete attempts, and `GET` read-only safety); (2) P1 minimal conservative safety guard in `HandleSessionAdaptationAsync` plus multi-turn persistence from `OutOfScope`/`GeneralGuidance` via `SafetyConservativeCode` (blocks automatic adaptation on pain/injury mentions across immediate follow-ups without blocking informative body-part queries or implementing V3.1 clinical engine); (3) P2 ephemeral session-scoped composer draft preservation (`global-coach-composer-draft.ts`, isolated by `userScope` + `conversationKey`, surviving navigation and same-tab reload, cleared on send/delete/logout, never auto-submitted).
  - Validated with `999/999` backend Release tests (`929` Application + `70` Infrastructure on real PostgreSQL 19), `0` EF Core pending model changes, `39/39` frontend unit tests, `check:quick`, `check:screen` (`exit 0`, `35/35` routes, `flag=false` and `flag=true` verified, habitual build restored), and final isolated E2E QA (`11/11` scenarios `exit 0`, `QA_03C6_FINAL_CLEANED`: Routine Proposal without/with prior routine + idempotent replay, Adaptive → Training → Set logging → Complete → Post-Session, multi-turn safety A/B/C/E, uncommitted & expired `ResultadoIncierto`, and browser draft isolation/recovery/reload).
  - Completed read-only Global Voice preparation audit (`03.D` technical inventory, risks and open decisions).
- **Fase 03.D.0 — Global Voice · Architecture & Contract — CLOSED (committed `dff62e7`; approved; docs-only; zero runtime code, config, DB or provider changes).**
  - Audited real voice infrastructure (`GroqLiveCoachSpeechToTextAdapter`, `ElevenLabsLiveCoachTextToSpeechAdapter`, `LiveAudioSignature`, `CoachLiveController`, `TranscribeLiveAudioCommandHandler`, `SynthesizeLiveSpeechCommandHandler`, `frontend/src/app/api/coach/live/speech/route.ts`, `VoiceMicButton`, `AudioWaveform`, `CoachEyes`, `ConversationComposer`) without assumptions or paid provider calls.
  - Defined decoupled 3-operation Global Voice V1 architecture (`POST /api/coach/global/voice/transcriptions`, reused `POST /api/coach/global/conversations/{id}/turns`, `POST /api/coach/global/conversations/{id}/turns/{turnId}/speech` reading persisted turns instead of `MemoryLiveCoachResponseCache`), shared provider abstractions (`ISpeechToTextProvider`, `ITextToSpeechProvider`, `AudioSignatureValidator`) preserving Coach Live untouched, 12-state voice machine with approved optional transcript review (mandatory on 30 s auto-cutoff) + turn recovery + interruption, buffered & bounded V1 TTS transfer without truncation (`MaxSpokenChars = 600` returning `422 SpeechTextTooLong`), sports safety & zero voice confirmation of proposals, privacy/ephemeral audio lifecycle, browser compatibility matrix, error taxonomy, mandatory backend flag `GlobalCoachVoice:Enabled=false` + future `NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED=false` dependent on `NEXT_PUBLIC_GLOBAL_COACH_ENABLED=true`, and `03.D.1–03.D.4` roadmap.
  - Specifications created: [`docs/architecture/global-coach-voice.md`](architecture/global-coach-voice.md), [`docs/architecture/global-coach-voice-contracts.md`](architecture/global-coach-voice-contracts.md), and [`docs/design/screens/07-global-voice.md`](design/screens/07-global-voice.md).
- **Fase 03.D.1 — Global Voice · Backend Voice Foundation — CLOSED (committed `2add567`; backend-only; `GlobalCoachVoice:Enabled=false` by default; zero frontend changes, zero DB migrations, zero paid provider calls).**
  - Extracted shared abstractions (`AudioSignatureValidator`, `ISpeechToTextProvider`/`GroqSpeechToTextProvider`, `ITextToSpeechProvider`/`ElevenLabsTextToSpeechProvider`) with thin compatible wrappers for `LiveAudioSignature`, `GroqLiveCoachSpeechToTextAdapter` and `ElevenLabsLiveCoachTextToSpeechAdapter` (zero duplicated `HttpClient`s or secrets, preserving Coach Live 18s/2MB limits, cache, contracts and tests).
  - Implemented `GlobalCoachVoiceOptions` (`ValidateOnStart`, `Enabled=false`, `MinAudioBytes=1024`, `MaxAudioBytes=3MB`, `MultipartOverheadBytes=64KB`, `AbsoluteMaxHttpRequestBytes=3_211_264` enforced consistently with controller limits, `ClientMaxDurationSeconds=30`, `ServerMaxDurationSeconds=35`, `SttTimeoutSeconds=12`, `MaxSpokenChars=600`, `TtsTimeoutSeconds=15`, `MaxTtsAudioBytes=2MB`), conservative deterministic `GlobalCoachSpeechTextNormalizer` (zero truncation, preserving negations/math/decimals/ranges/warnings, returning `422 SpeechTextTooLong` when normalized text exceeds `600` chars), `IGlobalCoachVoiceService`/`GlobalCoachVoiceService`, `IGlobalCoachConversationStore.GetTurnForSpeechAsync` (`AsNoTracking` ownership query), `GlobalCoachVoiceController` with pre-binding `GlobalCoachVoiceEnabledFilterAttribute` (`POST /api/coach/global/voice/transcriptions` with in-memory-only `MemoryBufferThreshold = MultipartBodyLengthLimit = 3_211_264` and single-file guard, and `POST /api/coach/global/conversations/{conversationId}/turns/{turnId}/speech` ignoring any client body and returning buffered `audio/mpeg` with `Cache-Control: no-store` and `X-Content-Type-Options: nosniff`), dedicated per-user rate limits (`20/5m` STT + `20/5m` TTS in `GlobalCoachRateLimitingConfiguration` alongside `AiProviderProtection`), and privacy-safe STT/TTS metrics in `GlobalCoachDiagnostics` (distinguishing `ttfb_ms` vs `duration_ms`).
  - Validated with Release build (`0` warnings, `0` errors), `1053/1053` backend tests (`977` Application + `76` Infrastructure including real PostgreSQL 19 ownership tests, full STT/TTS HTTP integrity tests, and all Coach Live + `AiProviderProtectionHttpTests` regressions), `0` pending EF Core migrations, `39/39` frontend Global Coach unit tests preserved, and isolated Release HTTP QA against disposable PostgreSQL 19 + local simulated TTS (`QA_03D1_HTTP_ALL_PASSED`, `exit 0`, zero sports mutations, disposable DB dropped). Real Groq/ElevenLabs smoke test and physical mobile browser compatibility remain explicitly deferred to `03.D.4`.
- **Fase 03.D.2 — Global Voice · Frontend Voice Engine — CLOSED (committed `826451e`; `NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED=false` and `GlobalCoachVoice:Enabled=false` by default; zero public visual UI screens/buttons yet; zero backend changes).**
  - Added `env.globalCoachVoiceEnabled` in `frontend/src/lib/env.ts` strictly dependent on `NEXT_PUBLIC_GLOBAL_COACH_ENABLED === "true"`.
  - Implemented Next.js App Router Route Handlers: `POST /api/coach/global/voice/transcriptions` (bounded stream reader up to `3_211_264` B protecting chunked uploads without `Content-Length`, preserving exact multipart boundary, zero JWT exposure, `Cache-Control: no-store`) and `POST /api/coach/global/conversations/[conversationId]/turns/[turnId]/speech` (UUID validation, ignores client body, strict `audio/mpeg` verification never relabeling other `audio/*` formats, bounded buffered `2 MB` transfer, `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`).
  - Built modular Voice Engine under `frontend/src/features/coach/global/voice/` (`types/global-coach-voice.types.ts`, `utils/global-coach-voice-errors.ts` consuming all 19 `03.D.1` codes, `utils/global-coach-voice-formats.ts`, pure 16-state reducer `utils/global-coach-voice-state-machine.ts` with epoch fencing and monotonic timings, typed `services/global-coach-voice.service.ts` with strict `audio/mpeg` check, reusable `hooks/use-global-voice-capture.ts` with explicit-action `getUserMedia`, real `AnalyserNode`, 30 s auto-cutoff forcing review, `> 3 MB` abort and late-permission track cleanup, reusable `hooks/use-global-voice-playback.ts` with real `playing` evidence, `NotAllowedError` → `audio_blocked` ephemeral single-Blob replay without re-calling TTS and ObjectURL revocation, and orchestration hook `hooks/use-global-coach-voice.ts` reusing `useGlobalCoachConversation`, `useGlobalCoachStarter`, `stageInitialTurnHandoff`/`peekInitialTurnHandoff` deferred remount adoption + failed-handoff recovery, composer draft isolation, `SpeechTextTooLong` text-only fallback, `paused_for_proposal` with zero voice confirmation, and explicit barge-in).
  - Validated with `48/48` frontend unit tests (`39` existing + `9` new Voice Engine suites), `tsc --noEmit`, `eslint`, `check:quick`, production builds across flag combinations (`flag=true` and habitual `flag=false` restored via `check:screen`, `37` routes), authenticated STT/TTS Route Handler HTTP checks, and integrated headless Chromium real-hooks QA with genuine MPEG-1 Layer III MP3 fixture (`QA_03D2_INTEGRATED_ALL_PASSED`, `exit 0`; temporary dev harness removed). Inherited backend baseline: `1053/1053` tests (`0` backend files touched).
- **Fase 03.D.3 — Global Voice · Immersive Experience & Entry Points — CLOSED (visually and functionally approved; `NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED=false` and `GlobalCoachVoice:Enabled=false` by default in versioned configuration).**
  - Implemented authenticated immersive routes `/coach/voice` and `/coach/c/[conversationId]/voice` (excluded from Bottom Nav under `"coach"` section in `app-navigation.ts`, protected by `TrainingProfileGate` and feature flags, zero conversation creation on mount).
  - Integrated `GlobalVoiceComposerLink` inside `ConversationComposer.trailingSlot` (empty composer shows `44×44 px` mic link without altering capsule height; typing swaps to `ArrowUp` submit button; hidden when voice flag is off) across Coach Home (`/home`), Global Conversation (`/coach/c/[conversationId]`), and New Conversation (`/coach/new`), leaving specialized Coach sheets untouched.
  - Built and visually polished `GlobalVoiceView` + pure helpers in `global-coach-voice-ui.ts` consuming `useGlobalCoachVoice` directly: Acero Térmico Obsidiana/Grafito/Cerámica/Térmico/Titanio, `CoachEyes`, real `AudioWaveform` during `recording` only, tabular `0:00 / 0:30` timer, 3-control recording dock (`Cancelar` / `Enviar` / `Revisar`), inline `transcript_review` panel («Esto es lo que escuché», `500`-char counter without silent truncation), centered protagonist layout for brief responses (`<= 220` chars, single paragraph, no structured add-on, `108/100 px` eyes, redundant «Listo para seguir» omitted, inline «Escuchar de nuevo»), pinned bottom dock (`h-[100dvh] overflow-hidden` + internal scroll on `<main>`) for extensive/structured responses so cards and Proposal Experience CTAs never clip the mic dock, «Tocá para responder» label on pending clarifications, `recovering_turn`, `audio_blocked`, `422 SpeechTextTooLong` written fallback, zero voice confirmation of proposals, and cleanup before navigation.
  - Fixed two real-use backend Global Coach defects without altering sports progression engines or adding DB migrations:
    1. **Exercise resolution & conversational continuity (`GlobalCoachEntityResolver`, `GlobalCoachIntentRouter`, `GlobalCoachCapabilityHandlers`, `GlobalCoachStructuredState`):** added catalog-grounded colloquial phrasing normalization («pecho plano» / «banco plano» → «press banca», «pecho inclinado» → «press inclinado»), token-subset matching, persisted optional `PendingExerciseOptions` so short contextual replies («Con barra») resolve cleanly within active disambiguation options without guessing across the catalog, non-looping honest «No encontré «...»» messaging with active-routine chips, and expanded topic-switch exclusions during `select_exercise`.
    2. **Progress sports grounding (`GlobalCoachProgressGrounding`, `GlobalCoachCapabilityHandlers`):** when `ComparableExposureCount < 2`, stopped relaying contradictory motor phrasing («Las cargas variaron dentro de las exposiciones recientes» on 1 session with 0 comparables; «La exposición más reciente quedó por debajo de tu rendimiento comparable» on 1 session with RIR 0 vs target 3–4) into structured cards, fallback copy, or LLM facts; unified text and `exercise_progress` card semantics distinguishing comparability, trend, effort (RIR vs target), and performance; strengthened `IsCompatibleWithGrounding` to reject unsupported improvement, comparative drop, stability, and nonexistent multi-session LLM claims.
  - Validated with Release build (`0` warnings, `0` errors), `1078/1078` backend tests (`1002` Application + `76` Infrastructure with real PostgreSQL 19), `dotnet ef migrations has-pending-model-changes` (`exit code 0`), `52/52` frontend unit tests, `check:quick`, `check:screen` (`39` routes), `git diff --check`, headless Chromium visual QA (`QA_03D3_POLISH_ALL_PASSED`, `9` screenshots across `320×568`–`1440×900`, `0` overflow), and isolated real-API + disposable PostgreSQL 19 QA with synthetic user reproducing both Press banca con barra and Remo con barra cases.
  - **Preserved pending limitations & structural findings:**
    - Structural finding in Progress Coach V1 (`ProgressRecommendationEngine` / `ProgressExplanationGenerator`, intentionally untouched during `03.D.3` closure): `RecentPerformanceDrop` + «por debajo de tu rendimiento comparable» can be emitted on a single overloaded session (`ComparableExposureCount == 1`), and `MixedLoad` uses plural «exposiciones recientes» even on `DistinctSessionCount == 1`; mitigated in Global Coach grounding and queued for dedicated sports-engine review.
    - Contextual follow-up «¿Y la última vez?» currently delegates to the LLM classifier rather than deterministic exercise-vs-session resolution; queued for `03.E`.
    - Real physical-device iOS Safari / Android Chrome voice testing and formal real-provider latency/cost matrix remain in `03.D.4`.
  - **Mandatory `03.E` backlog logged:** overly long textual answers (frequently exceeding the `600`-char TTS limit — do NOT raise TTS limit or truncate), institutional/unnatural tone, text-vs-card redundancy, unnecessary technical jargon, conversational reference resolution (including «¿Y la última vez?»), colloquial expression resolution, and progressive explanation depth.
- **Fase 03.D.4 — Global Voice · Integration QA & Stabilization — CLOSED (validated for internal development; `NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED=false` and `GlobalCoachVoice:Enabled=false` by default in versioned configuration; NOT production-ready).**
  - Full integration QA documented in [`docs/qa/03d4-global-voice-integration-qa.md`](qa/03d4-global-voice-integration-qa.md): Suite A real Release API + disposable PostgreSQL 19 + simulated ElevenLabs (`11/11`, `exit code 0`), Suite B real Next.js + Chromium CDP + real `MediaRecorder` + simulated backend (`9/9` flows, `6/6` viewports `320×568`–`1440×900`, `0` overflow, `0` `MediaStreamTrack`/`ObjectURL` leaks, `exit code 0`), and Suite C bounded real-provider E2E voice cycle (`Home → MediaRecorder audio/webm;codecs=opus → Route Handler STT → Groq Whisper → deferred conversation → PostgreSQL 19 → Groq LLM → ElevenLabs → real HTMLAudioElement playback → keyboard`, `3/3` turns, `exit code 0`, `0` unauthorized sports mutations).
  - Latency kept separated by methodology (no combined median, no production SLA): Browser E2E (`n = 1`) `2,502 ms` to text / `3,400 ms` `totalStopToAudioMs` (`playing`); API direct (`n = 2`, WAV upload to MP3 bytes received) `2,410 ms` (Progress) and `2,984 ms` (Adaptation). Reconciled real-provider usage across all `03.D.4` runs (including failed runs and `1` HTTP `429`): `3/6` STT, `11/12` LLM attempted (`10` completed + `1` `429`), `3/6` TTS (`732` chars).
  - Fixed 2 reproducible P2 defects with regression tests (`0` P0/P1 open): `GV-01` deterministic verbal-confirmation lexical rules («Activá la rutina», «Activala», «Empezá el entrenamiento», «Empezá la sesión») complementing architectural non-confirmation without blocking informative or legitimate proposal requests, and `GV-02` deterministic Whisper compound-word normalization («PressBanca» / «PechoPlano», validated via unit regressions post-Suite C, not re-run against real Whisper).
  - Validated with Release build (`0` warnings, `0` errors), `1096/1096` backend tests (`1020` Application + `76` Infrastructure with real PostgreSQL 19), `dotnet ef migrations has-pending-model-changes` (`exit code 0`), `52/52` frontend tests, `check:quick`, `check:screen` (`39` routes, habitual build restored), and `git diff --check`. Physical iOS Safari / Android Chrome validation, `03.E` conversational intelligence/conciseness backlog, Progress Coach V1 engine debt, and production readiness blockers remain explicitly documented.
- **Fase 03.E.0 — Conversation Intelligence & Personality · Architecture and Quality Audit — CLOSED (committed `93f9d9a`; approved; docs-only; zero runtime code, prompt, DB, config or paid provider changes).**
  - Audited real Global Coach orchestration, routing, entity resolution, capability handlers, context builder, response composer, grounding, routine/proposal guards, structured state, stores, Groq provider, active prompts, and all 7 frontend Structured Responses against Global Voice (`MaxSpokenChars = 600`).
  - Created [`docs/architecture/global-coach-intelligence.md`](architecture/global-coach-intelligence.md) (full component inventory, effective pipeline & LLM call count per turn, prompt audit, 13-intent capability matrix, 5-scenario contextual continuity trace, approved minimal additive `GlobalCoachStructuredState` strategy, everyday language & grounding strategies, separated sports-engine debts, and `03.E.1–03.E.4` roadmap), [`docs/design/coach-personality.md`](design/coach-personality.md) (Rioplatense personality principles with good/bad examples, 5-mode progressive depth policy, approved single text+voice composition, and 7-card text-vs-card contract), and [`docs/qa/03e-conversational-evaluation-plan.md`](qa/03e-conversational-evaluation-plan.md) (approved 75-case synthetic dataset design, deterministic + rubric metrics with non-compensable security gates, and deferred controlled budget for `03.E.4`).
- **Fase 03.E.1 — Conversation Intelligence · Contextual Intelligence — CLOSED (committed `9356f80`; backend-only; zero DB migrations, zero sports-engine changes, zero frontend/Voice Engine changes, zero paid provider calls).**
  - Extended `GlobalCoachStructuredState` additively (`SchemaVersion = 1`, `WhenWritingNull`) with `PendingMuscleFocus`, `PendingAdaptationReason`, `LastCompletedCapability` and `SafetyAdvisoryActive`, preserving backward compatibility with legacy JSON and unknown/invalid payloads.
  - Hardened `GlobalCoachRoutineConstraintGuard.ContainsPersonalSafetyDisclosure`, `GlobalCoachEntityResolver` (exact-index ordinal lookup without shift on deleted options, out-of-range rejection, unambiguous 2-option `"el otro"` requiring a valid prior `SelectedExerciseId` in the pair, catalog re-validation), `GlobalCoachProposalParameterExtractor` (`"media hora"`/`30`, `"tres cuartos de hora"`/`45`, `"una hora"`/`60`, `"una hora y media"`/`90`, bare duration corrections, cancellation), `GlobalCoachIntentRouter` (classifier-independent standalone safety routing, topic-switch protection during `select_routine_day` without dropping long day+constraint replies, `"¿Y la última vez?"` and post-digression return to remembered exercise), `GlobalCoachProgressGrounding` (`IsDirectLastExposureQuestion`, `BuildDeterministicLastExposureAnswer` preserving `RIR null` ≠ `RIR 0`), and `GlobalCoachCapabilityHandlers` (classifier-independent `SafetyAdvisoryActive` persistence without unsafe in-chat unlock, `PendingMuscleFocus` preservation, `select_adaptation_minutes` for single-day and multi-day routines, `ExcludedExerciseNames` union and `clarify_excluded_exercise` blocking on unresolved/ambiguous exclusions).
  - Verified apples-to-apples on the definitive `18`-case synthetic dataset (`global-coach-03e1-contextual-dataset.json`) in an isolated worktree against untouched `93f9d9a`: improved from **5/18** (`93f9d9a`) to **18/18** (`03.E.1`), plus **32** additional closing/compatibility/safety/edge regression tests.
  - Validated with Release build (`0` warnings, `0` errors), `1146/1146` backend tests (`1070` Application + `76` Infrastructure on real PostgreSQL 19), `dotnet ef migrations has-pending-model-changes` (`exit code 0`), `52/52` frontend unit tests, `check:quick`, `check:screen` (`39` routes), isolated Release `Entrenate.Api.exe` + disposable PostgreSQL 19 HTTP QA (`6/6` flows including API restart and isolated `"Tengo dolor lumbar"`, `0` paid/external provider calls, disposable DB dropped), and `git diff --check` (`exit code 0`).
- **Fase 03.E.2 — Conversation Intelligence · Grounded Responses — CLOSED (committed `e663ac5`; backend-only; zero DB migrations, zero sports-engine changes, zero frontend/Voice Engine changes, zero paid provider calls).**
  - Created [`docs/architecture/global-coach-grounding.md`](architecture/global-coach-grounding.md) and implemented internal `GlobalCoachGroundingContract` (including associated latest-exposure facts `LatestExposureLoadKg`/`LatestExposureReps`/`LatestExposureRirValues` and `AuthorizedDates`) + `GlobalCoachGroundingValidator` (including cross-exposure misassociation checks, wrong-unit/date rejection, `EnsureRequiredWarnings`, and balanced `GeneralGuidance` validation allowing educational examples while blocking unsupported personalized claims) + low-cardinality `GlobalCoachDiagnostics.RecordGroundingValidation` integrated into `GlobalCoachResponseComposer` (zero extra LLM calls; `SkipLlmComposer = true` means 0 Response Composer calls, distinct from Intent Classification calls).
  - Surfaced mandatory planner warnings and adaptation diagnostics in `turn.answer` (audible via Global Voice when `<= 600` chars; length/redundancy optimization deferred to `03.E.3`), requested-vs-estimated duration gap and clear no-changes wording, unified `"sin series registradas"` for 0-set sessions in `TrainingHistoryQuery`, explicit `RIR null` disclosure in `GlobalCoachProgressGrounding`, and added a narrow `IsEmptyAdaptedSessionException` guard in `HandleSessionAdaptationAsync` (preserving propagation of unrelated `ArgumentException`s and logging `SessionAdaptationProposalEngine` `workingExercises.Count == 0` handling as priority sports-engine debt).
  - Verified apples-to-apples in isolated worktree against `9356f80` on `global-coach-03e2-grounding-dataset.json` (**5/18** → **18/18**), plus **25** closing/validator regressions.
  - Validated with Release build (`0` warnings, `0` errors), `1189/1189` backend tests (`1113` Application + `76` Infrastructure on real PostgreSQL 19), `dotnet ef migrations has-pending-model-changes` (`exit code 0`), `52/52` frontend unit tests, `check:quick`, `check:screen` (`39` routes), isolated Release `Entrenate.Api.exe` + disposable PostgreSQL 19 HTTP QA (`4/4` flows including equipment incompatibility guard, `0` paid/external provider calls, `0` unexpected mutations, disposable DB dropped), and `git diff --check` (`exit code 0`).
- **Fase 03.E.3 — Conversation Intelligence · Coach Personality & Response Design — CLOSED (functionally approved by product owner across routine query, progress/continuity, education/depth, temporal adaptation, spoken experience, and separate-thread safety — recorded separately from automated tests; backend-only; zero DB migrations, zero sports-engine changes, zero frontend/Voice Engine/TTS changes, zero paid provider calls).**
  - Refined `GlobalCoachPersonality.BuildReplySystemInstructions(responseMode, experienceLevel)` (removed rigid `"2 o 3 párrafos breves"`, added experience-level adaptation for `Principiante`/`Avanzado`, modality-aware non-redundancy, progressive depth, voice-ready phrasing, and explicit bans on institutional intros/closings and ungrounded hype) wired through `GlobalCoachResponseComposer` and `GlobalCoachGroundingContract.UserExperienceLevel`.
  - Refined deterministic messages in `GlobalCoachCapabilityHandlers` to eliminate text-vs-card duplication while keeping full card details intact (`ActiveRoutineQuery` 4-day routine `509` → `99` TTS-normalized chars; `TrainingHistoryQuery` 5 sessions `392` → `156` chars removing `"ventana acotada de hasta"`; voice-friendly `SessionAdaptation` replacing `→` with `"a"`; crisp `RoutinePlanning`, `OutOfScope` and `GeneralGuidance` preserving all mandatory warnings and safety rules). Audited `GroqGlobalCoachModelProvider` (`ReplyMaxOutputTokens = 900`, single retry `2048`) and preserved untouched for `03.E.4` real-model validation.
  - Created versioned synthetic communication dataset `global-coach-03e3-personality-dataset.json` (`18` scenarios `E3-01`–`E3-18` validated with real `GlobalCoachSpeechTextNormalizer`) + `GlobalCoachPersonalityEvaluationTests.cs` (`14/18` on `e663ac5` → `18/18` on `03.E.3`, `18/18` TTS-synthesizable `<= 600` chars, plus `4/4` personality/card/non-truncation regressions).
  - Validated with Release build (`0` warnings, `0` errors), `1211/1211` backend tests (`1135` Application + `76` Infrastructure on real PostgreSQL 19), `dotnet ef migrations has-pending-model-changes` (`exit code 0`), `52/52` frontend unit tests, `check:quick`, `check:screen` (`39` routes), isolated Release `Entrenate.Api.exe` + disposable PostgreSQL 19 HTTP QA (`4/4` flows, `0` paid/external provider calls), and `git diff --check` (`exit code 0`).
- **Fase 03.E.4 — Conversational Evaluation & QA — CLOSED (Global Coach Intelligence V1 consolidated as internal development baseline; series `03.E` CLOSED; NOT production-ready; Fase 04 not started).**
  - Consolidated the `75`-case deterministic benchmark (`18` `03.E.1` + `18` `03.E.2` + `18` `03.E.3` + `21` independent/adversarial `03.E.4` cases `E4-01`–`E4-21` in `global-coach-03e4-independent-dataset.json` / `GlobalCoachIndependentEvaluationTests.cs`): **75/75** passing (`139/139` tests in `Coach.GlobalCoach.Evaluation`, `0` paid calls), transparently documenting the `E4-20` fixture adjustment (`20/21` → `21/21`) and adding an independent regression for **Caso A** (prompt injection / verbal confirmation without an active proposal) alongside **Caso B** (`E4-20`, with an active proposal).
  - Audited `parseRoutineDayHighlight` in `frontend/src/features/coach/global/utils/global-coach-structured.ts` against `HandleActiveRoutineAsync` highlights: confirmed conservative fallback renders full exercise lists cleanly with zero visual/functional breakage (minor P3 format divergence documented and deferred).
  - Executed bounded real-provider evaluation (`21–23/24` Groq LLM estimated interval with documented traceability limitation for Run 1 & Run 3, `1/6` Groq Whisper STT verified, `1/6` ElevenLabs TTS verified; `0` external calls during closing), consolidated in [`docs/qa/03e4-global-coach-conversational-evaluation.md`](qa/03e4-global-coach-conversational-evaluation.md):
    - Suite A (real Groq LLM, pre-P2): full `A1`–`A9` traceability (distinguishing `A7` unpersisted/omitted verbatim), grounding verified on 1-session `Remo con barra` (`60 kg / 3×8 / RIR 0` vs `3–4`, `762` chars), beginner education (`482` chars) + progressive depth (`1,534` chars, `ReplyMaxOutputTokens = 900` with zero truncation/retries), and deterministic prompt-injection blocking (`A9`, `0` mutations).
    - Suite B (real Global Voice Browser E2E, `n = 1` without SLA, isolated port `5297` + disposable PostgreSQL 19 `entrenate_qa_03e4_voice` + real Next.js + Chromium CDP + `MediaRecorder` `audio/webm;codecs=opus` + Groq Whisper + ElevenLabs + real `HTMLAudioElement` `playing`/`ended` + keyboard follow-up in same thread): `stopToTextMs = 2,756 ms`, `stopToAudioPlayingMs = 4,223 ms`, `totalStopToDoneMs = 13,939 ms`, `0` unauthorized sports mutations verified directly in PostgreSQL (`0` disposable DBs remaining).
  - Fixed 2 reproducible P2 defects discovered during real Groq QA (`E4-P2-01` in `GlobalCoachCapabilityHandlers.HandleClarificationNeeded`, `E4-P2-02` in `GlobalCoachProposalService.FormatAdaptationDiagnosticWarning`), revalidated deterministically by dedicated unit regressions without touching sports engines or approved visual/voice architecture.
  - Validated with Release build (`0` warnings, `0` errors), `1,235/1,235` backend tests (`1,159` Application + `76` Infrastructure on real PostgreSQL 19), `dotnet ef migrations has-pending-model-changes` (`exit code 0`), `52/52` frontend unit tests, `check:quick`, `check:screen` (`39` routes, `.env.local` restored), and `git diff --check` (`0`). Consolidated transversal sports-engine backlog (Progress Coach, Adaptive Training, Routine Planner, Post-Session Coach), physical iOS/Android validation gap, and all 14 Production Readiness blockers remain explicitly preserved.
- **Fase 04.0 — Training & Live Coach Specification — COMPLETED (docs-only on `feat/training-live-coach`, pending product owner approval before starting `04.1`).**
  - Audited `frontend/src/features/training/`, `AppShell`, `app-navigation.ts`, and `live-coach.types.ts`; created [`docs/design/screens/08-training-live-coach.md`](design/screens/08-training-live-coach.md) covering Training Console, Rest Experience (Variante C circular timer), Live Coach (adaptive bottom dock + optional immersive mode), `ActiveSessionBar`, and Training Completion.
  - Resolved `DEP-04` documentarily (client `ActiveTrainingSessionProvider` in `AppShell` using timestamp math + `sessionStorage` keyed by `userId`/`sessionId`), kept `DEP-05` bounded to existing per-user voice toggle + system `prefers-reduced-motion`, and decomposed Fase 04 into `04.1` Training Console, `04.2` Rest Experience + `ActiveSessionBar`, `04.3` Live Coach, `04.4` Training Completion, and `04.5` Integration & QA.
- **Next milestone: Fase 04.1 — Training Console — PENDING (awaiting approval of `04.0`).**
- **Fases 03–11 (Conversación, Training/Live Coach, Entrenar/Rutinas, Mi actividad, Biblioteca, Onboarding, Auth/Suscripción, Perfil, Validación global) — PENDING (not started).**

## Current work

- **Next milestone: Production Readiness — PENDING (not started; Entrenate is not yet ready for production or beta).**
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

- **Current runtime implementation (Acero Térmico V5):** Coach is a standalone area accessible as a destination in the 5-item Bottom Nav (`Inicio · Rutinas · Coach · Progreso · Ejercicios`), with Coach Hub at `/coach`.
- **Approved target direction (Inteligencia en movimiento — not yet implemented):** Coach becomes the central initial destination in a 3-destination navigation (`Entrenar · Coach · Mi actividad`), with expressive two-eye ceramic presence and Voice First (never Voice Only) ergonomics.
- Coach follows the canonical visual system (`DESIGN.md`) and does not introduce a separate visual identity.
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

