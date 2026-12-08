# Entrenate — Design System (Frontend Implementation Contract)

## Source of truth

The canonical visual specification of Entrenate is [`DESIGN.md`](../DESIGN.md) under the approved creative direction **Inteligencia en movimiento**, which progressively replaces **Acero Térmico V5**.

This file is the **frontend implementation contract** for tokens, shared primitives, typography, geometry, motion and transitional compatibility during migration. It does not redefine the visual language.

The inventory, migration plan, phase status and functional dependencies live in [`docs/design-migration.md`](design-migration.md). Real runtime status lives in [`docs/PROJECT-STATUS.md`](PROJECT-STATUS.md).

> **Migration notice (Phase 01 consolidated):** Foundations and shared UI primitives (`Fase 01.A`, `Fase 01.B`, `Fase 01.C`) are implemented and visually approved on `feat/redesign` (with `/dev/design-system` as dev-only internal lab). Screens, the 5-item navigation shell, Home, Coach and Training compositions remain pending migration in Phases 02–11.

## Foundation token contract

`frontend/src/app/globals.css` implements the canonical CSS custom properties and Tailwind v4 `@theme inline` bindings:

### Color tokens (target — Phase 01)

- Surfaces:
  - `--background: #101113` (Obsidiana)
  - `--surface: #191B1E`
  - `--surface-elevated: #202226` (Grafito)
  - `--surface-interactive: #26292D`
  - `--surface-active: #30343A`
- Brand, actions and text:
  - `--technical-white: #F3F1EB` (Cerámica)
  - `--primary: #F3F1EB`
  - `--primary-foreground: #101113`
  - `--primary-pressed: #CBC9C3`
  - `--thermal-accent: #FF8055`
  - `--text-primary: #F3F1EB`
  - `--text-secondary: #B4BBC3`
  - `--text-muted: #929DA8` (Titanium)
- Borders and focus:
  - `--border: #383C42`
  - `--border-strong: #555B63`
  - `--border-control: #707680` (editable form fields only; does not alter passive cards/surfaces)
  - `--focus: #FF8055`
- Semantic status:
  - `--success: #62C98A`
  - `--warning: #E8B95B`
  - `--error: #F07178`
  - `--info: #82AFC5`

### Transitional token compatibility

- **`--steel`:** Currently referenced 60 times across 21 files in `frontend/src/`. Retain `--steel: var(--info);` as a **transitional alias** from Phase 01 until all legacy usages are migrated to `--info`, `--text-muted` or `--thermal-accent` according to semantics, then retire it after verifying zero references.
- **`--secondary`:** Audited with **0 usages** outside `globals.css`. Safe to retire during Phase 01 after final verification.
- **Hardcoded V5 colors:** Replace hardcoded `rgba(225, 115, 78, ...)` and `rgba(34, 37, 31, ...)` in `globals.css`, fallback hexes in `live-coach-face.module.css`, and inline `rgba(225,115,78,0.18)` shadows in onboarding steps as each phase runs.

### Color usage rules

- **Cerámica (`primary`)** is the solid primary CTA color, with `primary-foreground` (`#101113`) for text and icons.
- **Thermal Accent (`thermal-accent`)** is a functional brand, focus, listening and protagonist-data signal; it never fills large surfaces, with the single approved exception of the **active circular audio-capture microphone button**.
- **Coach eyes** remain Cerámica (`#F3F1EB`).
- **Semantic colors** (`success`, `warning`, `error`, `info`) retain exclusive meanings and never rely on color alone.
- No gradients, glow, halos, glassmorphism or inherited violet/blue branding.

## Typography and data contract

Loaded in `frontend/src/app/layout.tsx` via `next/font/google`:

- **`Space_Grotesk`** (`--font-space-grotesk`, mapped to `--font-brand`): weights `["600", "700"]` (replaces `Raleway`). Used for timers (`64–80px / 700`), hero/protagonist metrics (`40–56px / 700`), operational metrics (`28–36px / 600–700`), hero headings (`32px / 700`), page titles (`28px / 600`) and section titles (`22px / 600`).
  - *Important constraint:* Space Grotesk max weight is `700`. Audit and replace the 20 existing `font-extrabold` / `fontWeight: 800` declarations during Phase 01 / screen migrations so browsers never synthesize faux-bold.
- **`Manrope`** (`--font-manrope`, mapped to `--font-sans`): weights `["400", "500", "600", "700"]`. Used for component titles (`18px / 700`), conversation (`16px / 400` with `600–700` for emphasis, `leading-[1.6]`), body (`15px / 400–500`), buttons (`14–16px / 600`), labels (`14px / 600`), metadata (`13px / 500`) and navigation (`13px / 600`).
- Minimum functional text size: `13px`.
- Tabular numerals (`tabular-nums`) for timers, weights, reps, positions and comparable metrics. Local `es-AR` numeric formatting (`102,5 kg`, `8.450 kg`). Secondary visible units.

## Geometry, spacing and elevation contract

- **Radii** (`@theme inline` in `globals.css`):
  - `--radius-control-sm: 0.5rem` (`8px`) — compact controls;
  - `--radius-control: 0.75rem` (`12px`) — buttons, inputs, standard controls;
  - `--radius-card: 1rem` (`16px`) — functional groups and cards;
  - `--radius-container: 1.25rem` (`20px`) — featured containers, composer, floating nav;
  - `--radius-overlay: 1.5rem` (`24px`) — sheets, dialogs, modals;
  - `rounded-full` (`9999px`) — Coach eyes, circular microphone, avatar, chips.
- **Touch targets:** minimum `44 × 44px`, standard `48px`, high-priority operational actions `56–64px`, immersive microphone `76px`.
- **Spacing scale:** `4, 8, 12, 16, 20, 24, 32, 40, 48, 64px`. Mobile horizontal padding target `20px` (`350px` usable width at `390px`).
- **Elevation:** Flat and tonal by default. Preserve `--shadow-elevated: 0 12px 28px rgba(0, 0, 0, 0.28)` exclusively for real overlapping layers (bottom nav, menus, dialogs, sheets, popovers). No ornamental blur or nested cards.
- **Focus:** `:focus-visible` with `2px solid var(--focus)` and visible offset (`2–3px`), no diffuse halo.

## Motion contract

Define CSS custom properties in `globals.css` (Phase 01):

- Durations: `--motion-instant: 80ms`, `--motion-fast: 120ms`, `--motion-standard: 180ms`, `--motion-transition: 240ms`, `--motion-expressive: 320ms`, `--motion-gesture: 650ms`, `--motion-celebration: 1000ms`.
- Easings:
  - `--ease-precise: cubic-bezier(0.2, 0, 0, 1)`;
  - `--ease-organic: cubic-bezier(0.4, 0, 0.2, 1)`;
  - `--ease-expressive: cubic-bezier(0.34, 1.22, 0.64, 1)` (minimum overshoot reserved strictly for Coach gestures; never global).
- Strict `prefers-reduced-motion: reduce` compliance with static visual equivalents; pause ambient Coach motion offscreen / in background tabs; every animation must be interruptible.

## Shared UI primitives contract

Shared components under `frontend/src/components/ui/` and Coach/layout primitives:

- **Button (`components/ui/button.tsx`):**
  - `primary`: solid Cerámica (`bg-primary text-primary-foreground`), pressed `bg-primary-pressed`, icons inherit `primary-foreground`.
  - `secondary`: Grafito (`bg-surface-elevated`), subtle border, Cerámica text, optional compact thermal accent where semantically justified.
  - `outline`: transparent, `border-border-strong`, Cerámica text.
  - `ghost`: neutral until interaction.
  - `destructive`: semantic `error` text/border on muted error surface (never `thermal-accent`).
  - Sizes: `sm` (`44px`), `md` (`48px`), `lg` (`56px`), `xl` (`64px`); radius `12px`; Manrope `600`; icons `18–22px`; gap `8px`; pressed `scale-[0.98]` (`120–180ms`, disabled under reduced motion).
  - Preserve `isLoading`, duplicate-submission protection, accessible names and error recovery.
- **Input (`components/ui/input.tsx`) & PasswordInput (`password-input.tsx`):**
  - Height `52px`, radius `12px`, `px-4`, Manrope `16px` (`text-base`), `bg-surface-interactive` (`#26292D`), `border-border-control` (`#707680`), hover `#929DA8`, thermal focus `#FF8055` without halo or layout shift.
  - Ensure `PasswordInput` visibility toggle meets the `>= 44px` touch target minimum (`size-11`).
- **FormField (`form-field.tsx`), Alert (`alert.tsx`), Spinner (`spinner.tsx`):**
  - Visible labels (`14/600`), helper/error (`13px`), semantic `Alert` with non-color cues, accessible `Spinner` with `motion-reduce:animate-none`.
- **Additional shared UI primitives (Fase 01.A + Fase 01.B — implemented and visually approved):**
  - **Selection, overlay and loading (Fase 01.A):** `Chip` (ceramic filter with check + outlined suggestion), `SegmentedControl` (radiogroup with keyboard arrows and bottom thermal marker), `BottomSheet` (`24px` Grafito `<dialog>` with focus management/return, Escape/backdrop close, internal scroll, safe areas and background scroll lock), `Skeleton` (`bg-surface-active` `#30343A` with discreet `0.72–1.0` opacity pulse and static reduced-motion state, zero shimmer).
  - **Coach Identity & Voice UI (Fase 01.B):** `CoachEyes` (`coach-eyes.tsx` + `coach-eyes-geometry.ts`: two ceramic circles, 72u diameter / 20u gap, explicit visible eye-width `size` inside gesture-safe `viewBox="-22 -30 208 132"`, interruptible 320 ms Organic Morph across 9 expressions via normalized 12-segment clockwise cubic Bezier loops, 9 independent operational states, 9 transient gestures, variable 4–9 s ambient blinks paused offscreen/hidden, optional external audio reactivity never faked, static reduced-motion fallback, zero per-frame React re-renders; reproducible geometric verifier at `frontend/scripts/verify-coach-morph.mjs`), `VoiceMicButton` (`44/56/76px`, 7 states, symmetric 3-column center-locked layout with auxiliary `44px` cancel-capture button, no voice/API coupling) and `AudioWaveform` (thermal listening / ceramic responding / static idle, horizontally symmetric rounded bars, 3 densities, no fabricated signal).
- **Navigation (`components/layout/app-shell.tsx`):**
  - Target 3-destination navigation (`Entrenar · Coach · Mi actividad`), Coach as initial destination, mobile Bottom Nav Variante A (`64px` + safe area, radius `20px`, Lucide `24px` icons + Coach Eyes, `13/600` labels, `20×2px` thermal active indicator) and desktop sidebar with adapted workspace.
  - Account/profile menu accessible from header, not a bottom tab.
  - Active Session Bar above navigation outside Training (subject to authoritative session/rest state verification).

## Brand and media assets

- Official wordmark master: `frontend/public/brand/entrenate-wordmark-master.png` via `BrandMark`. Preserve as-is; never redraw or recolor without explicit product review.
- Exercise Demo V2 (`frontend/public/exercises/v2/`), Equipment (`frontend/public/equipment/`), Muscle Maps (`frontend/public/muscle-maps/`) and Onboarding visuals (`frontend/public/onboarding/`): preserve official assets without modification.
- Functional icons: **Lucide React** exclusively. Custom inline SVG navigation icons (`bottom-nav-icons.tsx`, including the clipped wordmark `A`) will be retired when the 3-destination shell migrates.

## Implementation and validation rules

- Use semantic Tailwind utilities backed by CSS variables; avoid raw colors in feature components.
- Keep business rules, domain validation and API orchestration out of visual primitives.
- Update `.impeccable/design.json` sidecar in Phase 01 when foundations are implemented in code so Impeccable tooling matches `DESIGN.md`.
- Before shipping any primitive or migrated screen, validate contrast, focus visibility, loading/empty/error/retry/disabled states, `390×667`, `390×844`, small mobile, desktop, open keyboard, safe areas, `prefers-reduced-motion`, horizontal overflow and non-color state cues.
- Follow the validation tiers in [`docs/agent-workflow.md`](agent-workflow.md).
