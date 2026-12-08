# Entrenate — Frontend Architecture

## 1. Purpose

This document defines the frontend architecture for Entrenate.

The goal is to provide enough structure to keep the project consistent without overengineering it.

---

# 2. Stack

Use:

- Next.js;
- React;
- TypeScript;
- Tailwind CSS.

Use the Next.js App Router.

The application must be mobile-first.

---

# 3. Repository location

Frontend:

```text
entrenate/frontend/
```

Backend:

```text
entrenate/backend/
```

Do not mix frontend source files with backend projects.

---

# 4. Feature structure reference

Use the implemented structure under `frontend/src/` as the source of truth. The intended boundaries are:

```text
frontend/
├── public/
│   └── brand/
│       └── entrenate-wordmark-master.png
│
├── src/
│   ├── app/
│   │   ├── (auth)/
│   │   ├── (app)/
│   │   ├── layout.tsx
│   │   └── globals.css
│   │
│   ├── components/
│   │   ├── ui/
│   │   └── layout/
│   │
│   ├── features/
│   │   ├── auth/
│   │   ├── coach/
│   │   ├── exercises/
│   │   ├── history/
│   │   ├── home/
│   │   ├── progress/
│   │   ├── routines/
│   │   ├── training/
│   │   └── training-profile/
│   │
│   ├── lib/
│   ├── services/
│   ├── types/
│   └── styles/
│
├── .env.local
├── package.json
├── tsconfig.json
└── ...
```

Create folders only when needed.

---

# 5. App Router

Recommended routing:

```text
src/app/
├── (auth)/
│   ├── login/
│   │   └── page.tsx
│   ├── register/
│   │   └── page.tsx
│   ├── forgot-password/
│   │   └── page.tsx
│   └── reset-password/
│       └── page.tsx
│
├── (app)/
│   └── ...
│
├── layout.tsx
└── globals.css
```

Use route groups to separate auth and authenticated experiences without affecting public URLs.

---

# 6. Feature-based organization

Business-facing frontend behavior belongs under:

```text
src/features/
```

Example auth feature:

```text
src/features/auth/
├── components/
│   ├── login-form.tsx
│   ├── register-form.tsx
│   ├── forgot-password-form.tsx
│   └── reset-password-form.tsx
│
├── services/
│   └── auth.service.ts
│
├── schemas/
│   └── auth.schemas.ts
│
└── types/
    └── auth.types.ts
```

Only create subfolders that are actually needed.

---

# 7. Shared UI components

Reusable visual primitives belong in:

```text
src/components/ui/
```

Initial likely components:

```text
button.tsx
input.tsx
form-field.tsx
password-input.tsx
spinner.tsx
alert.tsx
```

Do not create dozens of primitives in advance.

---

# 8. Layout components

Application-level reusable layout pieces belong in:

```text
src/components/layout/
```

Examples:

```text
app-shell.tsx
auth-shell.tsx
onboarding-shell.tsx
brand-mark.tsx
main-page-header.tsx
```

The approved target navigation architecture (`DESIGN.md`, tracked in `docs/design-migration.md`) consolidates primary navigation into three destinations (`Entrenar · Coach · Mi actividad`), with mobile Bottom Nav Variante A and a desktop sidebar sharing the same three destinations, plus an Active Session Bar outside immersive Training. Immersive Global Coach routes (`/coach/c/[conversationId]`, `/coach/c/[conversationId]/proposals/[proposalId]`, `/coach/history`, `/coach/new`) hide the Bottom Nav under the `coach` section. Preserve existing routes and redirects safely during incremental migration.

---

# 9. Server and Client Components

Use Server Components by default.

Use Client Components when required for:

- form interaction;
- local state;
- effects;
- browser APIs;
- timers;
- interactive charts;
- client-side mutations.

Do not mark large page trees with `"use client"` without a real reason.

---

# 10. Forms

Recommended stack:

- React Hook Form;
- Zod;
- `@hookform/resolvers`.

Use schemas for frontend validation.

Keep frontend validation aligned with backend validation.

Frontend validation improves UX but does not replace backend validation.

---

# 11. API layer

Centralize API communication.

Generic infrastructure:

```text
src/services/api-client.ts
```

Feature-specific API logic:

```text
src/features/auth/services/auth.service.ts
```

Responsibilities:

```text
api-client.ts
→ base URL
→ JSON handling
→ shared headers
→ shared response/error handling

auth.service.ts
→ login
→ register
→ forgot password
→ reset password
```

Do not place raw API calls directly inside low-level visual components.

---

# 12. API base URL

Configure through environment variables.

Example:

```env
NEXT_PUBLIC_API_URL=https://localhost:xxxx
```

Do not hardcode development API URLs in components.

---

# 13. API contracts

Before implementing an API call:

1. inspect the real backend endpoint;
2. inspect request DTO;
3. inspect response DTO;
4. inspect expected validation errors;
5. model frontend types accordingly.

Do not infer implemented contracts from the product spec when real backend code exists.

---

# 14. Current implementation

The frontend is initialized and contains authenticated product features in addition to authentication. Treat the implementation under `frontend/src/` as the source for current structure. Use this document for architectural boundaries, not as a delivery roadmap.

---

# 15. Authentication state

Do not decide token/session storage without inspecting the current ASP.NET Core authentication implementation.

Determine whether the API uses:

- secure cookies;
- bearer tokens;
- Identity API endpoints;
- custom JWT;
- another mechanism.

Do not store authentication tokens in `localStorage` by default.

---

# 16. Validation

Frontend validation:

- immediate feedback;
- better UX;
- prevention of obviously invalid requests.

Backend validation:

- authoritative validation;
- security;
- domain integrity.

Never assume frontend validation is enough.

---

# 17. Error handling

The frontend should distinguish at least:

- validation;
- unauthorized;
- not found;
- conflict;
- server error;
- network error.

Do not expose raw internal backend exception messages.

---

# 18. Loading behavior

For mutations:

- disable relevant submit action;
- show loading state;
- prevent duplicate requests;
- preserve entered values unless success requires reset.

Avoid blocking the whole page for a local form submission.

---

# 19. Tailwind strategy

Use Tailwind as the primary styling system.

Keep brand values in CSS variables.

Use Tailwind utilities for:

- layout;
- spacing;
- typography;
- responsive behavior;
- interaction states.

Keep `globals.css` focused on:

- Tailwind/base imports;
- CSS variables;
- fonts;
- global body rules.

---

# 20. Design tokens

Canonical semantic tokens (colors, typography, radii, spacing and motion) are defined in [`DESIGN.md`](../DESIGN.md) and contracted for CSS/Tailwind implementation in [`docs/design-system.md`](design-system.md).

Core token groups:

```text
background / surface / surface-elevated / surface-interactive / surface-active
technical-white / primary / primary-foreground / primary-pressed
thermal-accent / focus
text-primary / text-secondary / text-muted
border / border-strong
success / warning / error / info
```

Exact Tailwind configuration should follow the installed Tailwind version (`@theme inline` in `globals.css`) and maintain transitional aliases only as documented in `docs/design-system.md` during migration.

---

# 21. Class composition

If repeated class composition becomes annoying, use a small utility such as:

- `clsx`;
- `tailwind-merge`.

If both are needed, create a small `cn()` helper.

Do not add a heavy styling abstraction.

---

# 22. Icons

Use one icon family for functional iconography:

**Lucide React**

Reason:

- line-based;
- consistent;
- compatible with the selected visual direction.

Do not mix unrelated icon packs. The **two ceramic eyes** symbol is reserved exclusively for **Entrenate Coach** identity and navigation (never robots, brains, AI sparkles or legacy cropped wordmarks).

---

# 23. Fonts

Approved typography under **Inteligencia en movimiento** (`DESIGN.md`, implemented starting in Phase 01):

- **Space Grotesk** (`600`, `700`) → identity, primary headings, metrics, timers (`--font-brand`);
- **Manrope** (`400`, `500`, `600`, `700`) → conversation, body, forms, labels, navigation, metadata (`--font-sans`).

`Raleway` (Acero Térmico V5) is deprecated and retired progressively starting in Phase 01. Do not use weights above `700` with Space Grotesk.

Prefer Next.js font loading mechanisms (`next/font/google` in `src/app/layout.tsx`).

---

# 24. Brand assets

Place assets under:

```text
frontend/public/brand/
```

Do not use generated brand-sheet collages in the UI.
Use individual asset files.

---

# 25. State management

Do not introduce Redux, Zustand or another global state library during initialization without a real need.

Prefer:

- Server Components;
- URL state;
- local state;
- feature hooks;
- framework capabilities.

Introduce global state only when actual product behavior requires it.

---

# 26. Data fetching

Do not add a client caching library by default.

For initial auth flows, ordinary request/mutation logic is enough.

Re-evaluate when authenticated screens require repeated server-state caching and invalidation.

---

# 27. Accessibility

Forms must include:

- visible labels;
- accessible descriptions;
- keyboard navigation;
- focus states;
- understandable errors.

Recommended minimum touch target:

```text
44px
```

Entrenate generally targets:

```text
48px+
```

---

# 28. Mobile-first

Base styles represent phone layouts.

Add responsive behavior as available space increases.

Conceptual strategy:

```text
base → phone
sm/md → larger phone/tablet
lg → desktop
```

Do not design desktop first and undo it for mobile.

---

# 29. Authentication layout

Conceptual structure:

```text
AuthShell
├── Brand
├── Heading
├── SupportingText
├── Form
└── SecondaryAction
```

Desktop can center the same experience in a constrained column.

Do not add a large illustration panel unless the design system is intentionally changed.

---

# 30. Security

Frontend must not contain:

- backend secrets;
- private API keys;
- connection strings;
- email-provider secrets.

Only browser-safe public configuration may use `NEXT_PUBLIC_*`.

---

# 31. Environment files

Do not commit secrets.

Use:

```text
.env.local
```

Optionally add:

```text
.env.example
```

with placeholders only.

---

# 32. Code style

Prefer:

- descriptive names;
- focused components;
- explicit types;
- readable control flow;
- composition.

Avoid:

- huge page components;
- vague utility dumping grounds;
- duplicate API parsing;
- premature generic abstractions.

---

# 33. Dependency policy

Current foundational choices include:

```text
react-hook-form
zod
@hookform/resolvers
lucide-react
```

Optional only if needed:

```text
clsx
tailwind-merge
```

Avoid large UI libraries initially.

The Entrenate visual system is custom.

---

# 34. Evolution rule

Evolve the existing frontend from real product needs. Preserve feature boundaries, typed service access, shared primitives and strict TypeScript. Do not use this architecture document to infer current screen scope; inspect the actual route and feature code.

---

# 35. Extension policy

Keep product behavior grouped by feature:

```text
features/
├── auth/
├── coach/
├── exercises/
├── history/
├── home/
├── progress/
├── routines/
├── training/
└── training-profile/
```

The architecture should evolve from real complexity.

Do not create unimplemented nutrition, social or subscription modules until their product specification and backend contracts are approved.

---

# 36. Global Coach Frontend Foundation (`features/coach/global/`)

Global Coach frontend access is centralized under `frontend/src/features/coach/global/`:

- `types/global-coach.types.ts`: strict TypeScript contracts matching `docs/architecture/global-coach-contracts.md`.
- `utils/global-coach-validation.ts`: defensive runtime payload normalization (`schemaVersion === 1`), strict internal route allowlist for `handoff.route` and `executionResult.route`, and turn pagination merging.
- `utils/global-coach-errors.ts`: safe HTTP/provider/conflict error mapping without inferring conflict subtypes from raw backend text.
- `utils/global-coach-handoff-draft.ts`: transient, TTL-bounded (5 min), user-scoped handoff for Home → `/coach/c/[conversationId]` initial messages (never in URL params, never stored in `localStorage`, cleared only after backend confirmation or logout/user switch).
- `services/global-coach.service.ts`: typed `apiRequest` wrappers exclusively targeting `/api/coach/global/...`.
- `actions/global-coach.actions.ts`: `"use server"` actions using `getAuthToken()` / `clearAuthSession()`.
- `hooks/use-global-coach-conversation.ts`: `useGlobalCoachConversation` and `useGlobalCoachStarter` with `clientTurnId` retry stability, double-submit guards, pagination merge, and `requestEpochRef` stale-response isolation.

### Idempotency boundaries

- `POST /api/coach/global/conversations` is **not** idempotent: if the network response is lost after server creation, an empty conversation may remain on the backend (covered by scheduled 90-day retention).
- `POST /api/coach/global/conversations/{id}/turns` **is** idempotent via `clientTurnId` (same `(conversationId, clientTurnId, message)` replays; different message with same `clientTurnId` returns `409 Conflict`).
- Discarding a stale client response on route change or unmount does **not** cancel an in-flight backend turn.

*(Browser + live backend validation for Global Coach is executed starting in Fase `03.C.2`.)*

### Availability gate & Home/Conversation integration (`03.C.2`)

- `env.globalCoachEnabled` (`NEXT_PUBLIC_GLOBAL_COACH_ENABLED === "true"`) controls availability of Coach Home V2 and `/coach/c/[conversationId]` so incomplete stages are not exposed by default in production.
- `AppShellBottomSlot` (`frontend/src/components/layout/app-shell.tsx`) mounts the Home `ConversationComposer` directly above the integrated navigation bar and adjusts `<main>` bottom padding without prop-drilling through App Router layouts.
- `/coach/c/[conversationId]` renders through `AppShell` in immersive passthrough mode (no bottom nav, no duplicate AppShell header) inside `ConversationShell mode="page"`.
- `AppShell` clears all transient handoff drafts (`clearAllInitialTurnHandoffs()`) on logout to prevent cross-user recovery.

### Global Voice Engine (`03.D.2` — `features/coach/global/voice/`)

- Feature flag: `env.globalCoachVoiceEnabled` (`NEXT_PUBLIC_GLOBAL_COACH_ENABLED === "true" && NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED === "true"`, default `false`; never an authorization boundary).
- App Router Route Handlers (JWT stays server-side; zero Groq/ElevenLabs secrets in browser):
  - `POST /api/coach/global/voice/transcriptions`: streams bounded raw multipart bytes up to `3 211 264` B (protecting chunked uploads without `Content-Length` and preserving exact multipart boundary) to backend STT.
  - `POST /api/coach/global/conversations/[conversationId]/turns/[turnId]/speech`: validates UUIDs, ignores any client body, and returns bounded buffered `audio/mpeg` (`<= 2 MB`, `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`).
- Modular engine under `frontend/src/features/coach/global/voice/`:
  - `types/global-coach-voice.types.ts`, `utils/global-coach-voice-errors.ts` (all 19 `03.D.1` codes + client errors), `utils/global-coach-voice-formats.ts`, pure 16-state reducer `utils/global-coach-voice-state-machine.ts` with epoch fencing and monotonic timings, typed `services/global-coach-voice.service.ts`.
  - `hooks/use-global-voice-capture.ts`: explicit-action `getUserMedia`, real `AnalyserNode` metering, 30 s auto-cutoff forcing `transcript_review`, `> 3 MB` early abort, late-permission track cleanup, and `visibilitychange`/`pagehide`/unmount teardown.
  - `hooks/use-global-voice-playback.ts`: `HTMLAudioElement` + `ObjectURL` lifecycle, `speaking` gated on real `playing` event, `NotAllowedError` → `audio_blocked` ephemeral single-Blob replay without re-calling TTS, and full revocation on stop/switch/unmount.
  - `hooks/use-global-coach-voice.ts`: composes `useGlobalCoachConversation`, `useGlobalCoachStarter`, `stageInitialTurnHandoff`, composer draft isolation, `422 SpeechTextTooLong` text-only fallback, `paused_for_proposal` (zero voice confirmation), and explicit barge-in.
  - `03.D.3` immersive UI & entry points: `/coach/voice` and `/coach/c/[conversationId]/voice` (`GlobalVoiceView`, `global-coach-voice-ui.ts`), plus `GlobalVoiceComposerLink` inside `ConversationComposer.trailingSlot` on Home, Conversation, and New Conversation (strictly gated by `env.globalCoachVoiceEnabled`).
