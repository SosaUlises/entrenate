# Entrenate Coach

## Vision

Entrenate Coach is the central intelligent layer of Entrenate (**Coach First**, **Voice First, no Voice Only**).

It is not a generic chatbot, body mascot, robot avatar or anime character. It uses real training data to help users make better training decisions with minimal friction during and outside sessions (**Menos celular. Más entrenamiento.**).

## Core principle

Data from Entrenate
→ deterministic engines / product rules
→ structured decision
→ Coach
→ explanation / natural-language interaction

The LLM is not the source of truth for training decisions.

## Identity

- Athletic, intelligent, human, serious and premium
- Dark-first, restrained and performance-oriented
- Expressive presence via **two ceramic eyes** (no pupils, no mouth, no body, no external decorative icons, no glow) as specified in `DESIGN.md`
- Voice First (never Voice Only): always paired with tactile and text alternatives
- No GymBro
- No body mascot or robot avatar
- No anime identity
- No separate visual system from Entrenate (`Inteligencia en movimiento`)

## Versions

### V0 — Foundation

Shared context, structured decisions and safe mutation boundaries.

### V1 — Progress Coach

Analyze training history and produce deterministic progression
recommendations.

Detailed specification:

`docs/coach/v1-progress-coach.md`

### V2 — Routine Planner

Generate and modify training plans from structured constraints.

Detailed specification:

`docs/coach/v2-routine-planner.md`

### V3 — Adaptive Training

Adapt training according to time, equipment, fatigue and preferences.

Detailed specification:

`docs/coach/v3-adaptive-training.md`

### V3.1 — Discomfort & Restrictions

Conservative adaptations when users report discomfort or limitations.

Detailed specification:

`docs/coach/v3-1-discomfort-restrictions.md`

### V4 — Nutrition Coach

General nutrition guidance related to training goals.

Detailed specification:

`docs/coach/v4-nutrition-coach.md`

### V5 — Proactive Coach

Surface contextual insights without requiring the user to start a conversation.

Detailed specification:

`docs/coach/v5-proactive-coach.md`

## Global constraints

- Do not bypass Domain/Application rules.
- Do not let LLM output write directly to the database.
- Mutations require preview and explicit confirmation.
- Do not expose capabilities before they are implemented.
- Do not implement later Coach versions while working on an earlier one unless
  an explicit prerequisite requires it.

## Implementation status & priority

Use `docs/PROJECT-STATUS.md` as the source of truth for which Coach versions are implemented versus planned (currently Progress Coach V1, Routine Planner V2, Adaptive Training V3, Live Coach V1, Post-Session Coach, Global Coach Read-Only `03.B.3` and Global Coach Proposal Orchestration `03.B.4` are implemented in backend; hardening/cleanup job `03.B.5`, Home integration `03.C`, global voice `03.D`, V3.1, V4 and global V5 remain planned).

Load only the version-specific specification required by the active task.