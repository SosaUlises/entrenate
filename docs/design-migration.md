# Entrenate — Plan y Auditoría de Migración Visual (`Inteligencia en movimiento`)

**Estado general:** **Fase 00** (`492db42`), **Fase 01 — Foundations & Shared UI** (`01.A` `e48ced1`, `01.B` `86d2825`, `01.C` `58e7372`), **Fase 02.A — AppShell & Coach First Navigation** (`8a328a3`), **Fase 02.B — Coach Home V2** (`e4dfd1a`), **Fase 03.A.1 — Conversation Design System & Progress Coach** (`5781382`), **Fase 03.A.2.1 — Routine Planner V2** (`4dec2aa`), **Fase 03.A.2.2 — Adaptive Training V2** (`2635312`), **Fase 03.A.2.3 — Post-Session Coach V2.1 (Information Simplification + Performance Semantics Polish)** (`618a52d`), **Fase 03.B.0** (`bdc0dbb`), **Fase 03.B.1** (`3289de4`), **Fase 03.B.2** (`fd6f7f1`) y **Fase 03.B.3 — Intent Routing & Read-Only Coach (incluyendo Grounding & Conversational Quality Polish)** cerradas sobre `feat/redesign`. **Siguiente hito: Fase 03.B.4 — Proposal Orchestration**.

**Fuentes relacionadas:**
- Especificación visual canónica: [`DESIGN.md`](../DESIGN.md)
- Contrato de implementación frontend: [`docs/design-system.md`](design-system.md)
- Estado real de implementación: [`docs/PROJECT-STATUS.md`](PROJECT-STATUS.md)
- Alcance y seguridad de Coach: [`docs/coach.md`](coach.md)
- Flujo de validación: [`docs/agent-workflow.md`](agent-workflow.md)

---

## 1. Marco de separación: Visión aprobada vs. Implementación actual vs. Capacidades futuras

| Capa | Estado real en repositorio |
|---|---|
| **Visión visual aprobada (`Inteligencia en movimiento`)** | Consolidada en [`DESIGN.md`](../DESIGN.md) y contratada en [`docs/design-system.md`](design-system.md): Coach First, Voice First (no Voice Only), Menos celular / Más entrenamiento, Obsidiana/Grafito/Cerámica/Térmico (`#101113`/`#202226`/`#F3F1EB`/`#FF8055`), Space Grotesk + Manrope, dos ojos cerámicos expresivos, navegación de 3 destinos (`Entrenar · Coach · Mi actividad`), desktop sidebar, sistema conversacional y de voz unificado, motion expresivo + funcional. |
| **Implementación actual en runtime (`Acero Térmico V5`)** | Activa en `frontend/src/`: paleta V5 (`#10110f` / `#e8e7df` / `#e1734e` / `#7fa4ad`), Raleway + Manrope, botón primario mineral oscuro, Bottom Nav de 5 destinos (`Inicio · Rutinas · Coach · Progreso · Ejercicios`) sin sidebar desktop, `LiveCoachFace` local en Training con micro-elementos externos (`thoughtBubbles` / `ideaBeacon`), STT/TTS acotados a `LiveCoachPrototype` en Training, 3 módulos de Coach (`Progress`, `Routine Planner`, `Adaptive Training`) + `Live Coach V1` y `Post-Session Coach`. |
| **Capacidades futuras (NO implementadas)** | Coach conversacional global multi-módulo, historial persistente de conversaciones y "Nueva conversación", manos libres / VAD, streaming STT parcial, preferencias ampliadas de voz (`Conversacional`/`Equilibrado`/`Silencioso`) y háptica, persistencia global del temporizador de descanso fuera de Training, métricas nuevas (volumen por grupo muscular, adherencia planificada vs real, récords nuevos), tarjetas compartibles, Discomfort & Restrictions (V3.1), Nutrition Coach (V4), Proactive Coach global (V5) y suscripción premium / cobros. |

---

## 2. Contradicciones resueltas y decisiones de producto pendientes

### 2.1 Contradicciones documentales resueltas en Fase 00
1. **`DESIGN.md` y `docs/design-system.md`:** Actualizados de Acero Térmico V5 a **Inteligencia en movimiento**, manteniendo el frontmatter YAML de `DESIGN.md` estrictamente compatible con el esquema de Stitch/Impeccable (sin clave raíz `motion` ni props no soportadas como `iconColor`/`borderColor` dentro de `components`).
2. **`docs/frontend-architecture.md`:** Retirada la prohibición obsoleta *"Do not use Space Grotesk"* y sincronizados tokens, tipografía, estructura real de `features/`, iconografía (Lucide + ojos cerámicos exclusivos para Coach) y navegación objetivo.
3. **`PRODUCT.md` y `docs/coach.md`:** Sincronizada la identidad del Coach (dos ojos vivos cerámicos, sin mascota con cuerpo/robot/anime), el posicionamiento Coach First / Voice First y el inventario real de capacidades de Coach ya implementadas frente a las planificadas.
4. **`AGENTS.md` y `docs/PROJECT-STATUS.md`:** Registrada la aprobación conceptual de la nueva dirección y el cierre de Fase 00 sin borrar el historial de V5 ni alterar los hitos pendientes de Production Readiness.
5. **Especificación temporal retirada:** `DESIGN-inteligencia-en-movimiento.md` fue retirado tras consolidar su contenido en `DESIGN.md`, evitando dos autoridades visuales en paralelo.

### 2.2 Decisiones de producto pendientes (no resueltas arbitrariamente)
1. **Rutas y redirecciones al pasar de 5 a 3 destinos:** Hoy `/` redirige a `/home` (`frontend/src/app/page.tsx`), `trainingProfileAppDestination` apunta a `/home` (`frontend/src/features/training-profile/gate/training-profile-navigation.ts`) y existen 10 referencias a `"/home"` en 8 archivos. **Pendiente definir:** ¿`/` pasará a redirigir a `/coach`, `/home` se convertirá en redirect o en el destino `Entrenar`, y qué rutas se mantienen como alias permanentes (`/routines`, `/progress`, `/history`, `/exercises`)?
2. **Alcance funcional del Home Coach antes de existir Coach conversacional global:** El backend actual (`backend/src/Entrenate.Api/Controllers/`) tiene 4 controladores de Coach aislados (`CoachProgressController`, `CoachRoutinePlannerController`, `CoachAdaptiveTrainingController`, `CoachLiveController`), sin orquestador conversacional global ni persistencia de hilos. **Pendiente definir:** En Fase 02/03, ¿el Home Coach enrutará a las capacidades reales existentes con accesos rápidos/sugerencias veraces o esperará un endpoint backend de conversación global?
3. **Color del wordmark master oficial (`entrenate-wordmark-master.png`):** El master oficial mantiene Blanco Técnico (`#E8E7DF`) y cobre V5 (`#E1734E`). Se conserva sin tocar ni recolorear hasta revisión explícita en dispositivo frente a `#101113` / `#F3F1EB` / `#FF8055`.
4. **Persistencia global de Active Session Bar y temporizador de descanso:** Hoy `guidedRest` vive solo en memoria de `ActiveTrainingContent` (`frontend/src/features/training/components/active-training-content.tsx`) y se pierde al navegar fuera de `/training`; además usa `setInterval` de 1 s en lugar de cálculo contra timestamp real. **Pendiente definir:** si el temporizador persistirá en cliente (contexto en `AppShell` + timestamps en `sessionStorage`) y si se incorporan pausa/reanudar además de los `±15 s` existentes.
5. **Preferencias de voz (`Conversacional`/`Equilibrado`/`Silencioso`) y háptica:** Hoy solo existe un toggle booleano por cuenta (`voice_enabled` en `localStorage` dentro de `live-coach-prototype.tsx`). **Pendiente aprobar** la evolución funcional antes de exponer selectores nuevos.
6. **Modelo comercial (suscripción premium con prueba, sin freemium permanente):** Aprobado conceptualmente, pero sin especificación funcional ni backend (duración de prueba, precios, pasarela, estados de vencimiento). Bloquea el subalcance de suscripción en Fase 09.
7. **Métricas nuevas y gráficos avanzados en `Mi actividad`:** Volumen por grupo muscular, adherencia planificada vs. real (`Consistency Chart` con porcentaje), nuevos criterios de récords (`PRs`) y tarjetas compartibles no cuentan hoy con endpoints ni reglas de dominio dedicadas. **Pendiente definir** qué alcance entra en Fase 06 con contratos existentes y qué queda para evolución funcional.
8. **Sidecar `.impeccable/design.json`:** Actualmente refleja Acero Térmico V5. Queda agendada su regeneración controlada durante **Fase 01** al materializar tokens y componentes en código.

---

## 3. Auditoría e inventario completo del frontend

Clasificación utilizada:
- **REUSE:** reutilizable sin modificaciones relevantes.
- **UPDATE:** existente; requiere adaptación visual, tipográfica, de tokens o de estructura.
- **CREATE:** componente visual/layout nuevo requerido por `Inteligencia en movimiento`.
- **RETIRE:** elemento visual anterior a retirar tras verificar cero dependencias.
- **BLOCKED:** requiere una capacidad funcional o decisión todavía no implementada.

### 3.1 Tokens y estilos globales

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| Variables CSS y `@theme inline` | `frontend/src/app/globals.css` | **UPDATE** | Reemplazar paleta V5 (`#10110f`..`#7fa4ad`) por Obsidiana/Grafito/Cerámica/Térmico (`#101113`..`#82AFC5`), sumar `--radius-container: 1.25rem` (`20px`), `--radius-overlay: 1.5rem` (`24px`) y tokens `--motion-*` / `--ease-*`. |
| Alias `--steel` | `frontend/src/app/globals.css` + 21 archivos (60 usos) | **UPDATE** (transicional → **RETIRE** al cerrar pantallas) | Mantener `--steel: var(--info)` como alias temporal en Fase 01; migrar los 60 usos en 21 archivos a `--info` / `--text-muted` / `--thermal-accent` por fase y retirar al llegar a 0 referencias. |
| Alias `--secondary` | `frontend/src/app/globals.css` (líneas 33, 47) | **RETIRE** | Auditado con **0 usos** fuera de `globals.css` (todos los matches en código corresponden a `--text-secondary`). Seguro de retirar en Fase 01. |
| Clases `.training-*` y `rgba()` hardcodeados en CSS | `frontend/src/app/globals.css` (líneas 104, 132–229) | **UPDATE** | Reemplazar 5 `rgba(225, 115, 78, ...)` y `rgba(34, 37, 31, 0.72)` por tokens/mixes semánticos de la nueva paleta. |
| Sombras inline con `rgba(225,115,78,0.18)` | 9 componentes en `frontend/src/features/training-profile/onboarding/components/` (`age-step.tsx`, `duration-step.tsx`, `environment-step.tsx`, `equipment-step.tsx`, `experience-step.tsx`, `objective-step.tsx`, `preferred-days-step.tsx`, `sex-step.tsx`, `training-days-step.tsx`, `weight-step.tsx`) | **UPDATE** | Eliminar `rgba(225,115,78,0.18)` hardcodeado al migrar Onboarding (Fase 08) o al sustituir por selección semántica basada en tokens. |
| Scrollbar utility `.activity-scrollbar` | `frontend/src/app/globals.css` (líneas 113–129) | **REUSE** | Usa `var(--border-strong)`, heredará automáticamente la nueva paleta. |
| Sidecar Impeccable | `.impeccable/design.json` | **UPDATE** | Sincronizar en Fase 01 cuando existan los nuevos tokens y primitivas en código. |

### 3.2 Carga tipográfica

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| Carga de fuentes `next/font/google` | `frontend/src/app/layout.tsx` | **UPDATE** | Reemplazar `Raleway` (`600, 700, 800`) por `Space_Grotesk` (`600, 700`) mapeada a `--font-brand`; ampliar `Manrope` de `["400","500","600"]` a `["400","500","600","700"]` (requerido para títulos de componente `18px/700` y negritas). |
| Usos de `font-brand` | 56 archivos en `frontend/src/` (184 ocurrencias) | **REUSE** (propagación automática) / **UPDATE** en escalas | Heredan Space Grotesk automáticamente al actualizar `--font-brand`; ajustar tamaños/pesos por pantalla según su fase. |
| Usos de `font-extrabold` / `fontWeight: 800` | 20 ocurrencias (`layout.tsx`, `forgot-password-form.tsx`, `login-form.tsx`, `register-form.tsx`, `reset-password-form.tsx`, `adaptive-training-setup.tsx`, `guided-training-view.tsx`, `age-step.tsx`, `duration-step.tsx`, `environment-step.tsx`, `experience-step.tsx`, `objective-step.tsx`, `onboarding-welcome.tsx`, `training-days-step.tsx`, `weight-step.tsx`) | **UPDATE** | Space Grotesk soporta máximo `700`; migrar `font-extrabold` / `800` a `font-bold` (`700`) para evitar faux-bold del navegador. |

### 3.3 Componentes UI compartidos

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| `Button` y `buttonClassName` | `frontend/src/components/ui/button.tsx` | **UPDATE** | Cambiar `primary` a Cerámica sólida (`bg-primary text-primary-foreground`, pressed `primary-pressed`, iconos oscuros), `destructive` a rojo semántico tenue + borde de error, agregar tamaño `xl` (`64px`) y ajustar `lg` de `52px` a `56px`, iconos `18–22px`, `active:scale-[0.98]` (`120–180ms`). Preservar `isLoading`, disabled y accesibilidad. |
| `Input` | `frontend/src/components/ui/input.tsx` | **UPDATE** | Ajustar altura de `min-h-14` (`56px`) a `52px` (`min-h-[3.25rem]`), tamaño de fuente de `text-sm` (`14px`) a `text-base` (`16px`, evita zoom automático en iOS), mantener foco térmico sin halo. |
| `PasswordInput` | `frontend/src/components/ui/password-input.tsx` | **UPDATE** | Corregir target táctil del botón toggle de `size-10` (`40px`) a `size-11` (`44px`, mínimo accesible). |
| `FormField` | `frontend/src/components/ui/form-field.tsx` | **REUSE** | Ya implementa label `14/600` y ayuda/error `13px` semánticos. |
| `Alert` | `frontend/src/components/ui/alert.tsx` | **UPDATE** | Validar contraste sobre nuevas superficies y reforzar señal no dependiente solo de color/borde. |
| `Spinner` | `frontend/src/components/ui/spinner.tsx` | **REUSE** | Accesible (`role="status"`), respeta `motion-reduce:animate-none`. |
| Utilidad `cn()` | `frontend/src/lib/class-names.ts` | **REUSE** | Sin cambios necesarios. |
| Primitiva `CoachEyes` compartida | *(nuevo)* `frontend/src/components/ui/coach-eyes.tsx` (propuesto) | **CREATE** | Dos círculos cerámicos (separación ~28% diámetro), 9 expresiones morfeables separadas de estados operativos, capas combinables (mirada/parpadeo/inclinación/asentimiento/reactividad), pausa offscreen/background, escalas hero/compact/nav, fallback estático en `prefers-reduced-motion`. |
| Primitivas compartidas de selección, overlay, skeleton y voz | *(nuevos)* `segmented-control`, `chip`, `bottom-sheet`, `skeleton`, `voice-mic-button`, `audio-waveform` en `frontend/src/components/ui/` | **CREATE** | Centralizar patrones repetidos hoy localmente en Training, Coach, Routines y Onboarding con radios `12/16/20/24px`, targets `>= 44–48px` y sin shimmer luminoso. |
| Laboratorio de UI (verificación interna) | *(nuevo, opcional dev/staging)* | **CREATE** | Validar visualmente tokens, botones, inputs, CoachEyes, estados y contraste antes de migrar pantallas. |

### 3.4 Layouts y AppShell

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| `RootLayout` | `frontend/src/app/layout.tsx` | **UPDATE** | Carga de Space Grotesk + Manrope; conserva `TrainingProfileGateProvider` y `lang="es"`. |
| `AuthenticatedLayout` | `frontend/src/app/(app)/layout.tsx` | **REUSE** | Mantiene `TrainingProfileGate access="profile"` + `AppShell`. |
| `AppShell` | `frontend/src/components/layout/app-shell.tsx`, `frontend/src/components/layout/app-navigation.ts` | **MIGRATED (Fase 02.A, pending visual review)** | Migrado a navegación integrada de 3 destinos sobre Obsidiana (`Entrenar` `/routines`, `Coach` `/home`, `Mi actividad` `/progress`), `CoachEyes` neutral compacto + Lucide `Dumbbell`/`ChartNoAxesCombined`, marcador térmico `20×2px`, cabecera Home con wordmark oficial + cuenta `44×44px`, columna centrada desktop `600px` para Coach Home preservando ancho de features existentes, y región componible `bottomSlot` sin reservar hueco vacío. |
| `MainPageHeader` | `frontend/src/components/layout/main-page-header.tsx` | **UPDATE** | Alinear escala a Título de página (`28px / 600` Space Grotesk) y espaciado de la nueva grilla móvil (`20px` margen). |
| `AuthShell` | `frontend/src/components/layout/auth-shell.tsx` | **UPDATE** | Preservar `BrandMark`, centrado móvil/desktop y flujos; ajustar ritmo/tokens en Fase 09. |
| `OnboardingShell` | `frontend/src/components/layout/onboarding-shell.tsx` | **UPDATE** | Preservar estructura full-height sin bottom nav; alinear en Fase 08. |
| `ActiveSessionBar` global | *(nuevo)* `frontend/src/components/layout/active-session-bar.tsx` | **CREATE** (con dependencia funcional parcial) | Barra persistente encima de navegación fuera de `/training` con sesión/ejercicio/serie y `Retomar`. Mostrar tiempo de descanso requiere resolver persistencia de temporizador fuera de `ActiveTrainingContent`. |

### 3.5 Navegación y rutas

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| Iconos custom Bottom Nav V5 | `frontend/src/components/layout/bottom-nav-icons.tsx` | **RETIRED (Fase 02.A)** | Retirado tras verificar 0 referencias al migrar `AppShell` a Lucide (`Dumbbell`, `ChartNoAxesCombined`) + `CoachEyes`. |
| Redirección raíz y destino post-perfil | `frontend/src/app/page.tsx`, `frontend/src/features/training-profile/gate/training-profile-navigation.ts`, `frontend/src/features/training-profile/onboarding/components/onboarding-summary.tsx`, `frontend/src/features/training/components/active-training-content.tsx`, `frontend/src/features/exercises/components/exercise-catalog.tsx`, `frontend/src/features/training-profile/profile/components/profile-content.tsx`, `frontend/src/features/routines/actions/delete-routine.action.ts` | **UPDATE** (sujeto a decisión pendiente #1) | 10 referencias actuales a `"/home"`. Preservar compatibilidad de rutas existentes sin borrarlas precipitadamente; definir redirects/deep links al consolidar `Entrenar · Coach · Mi actividad`. |
| Rutas existentes `(app)`, `(auth)`, `(onboarding)` y `/api/coach/live/speech` | 33 rutas en `frontend/src/app/` | **REUSE** (rutas preservadas) / **UPDATE** (vistas internas por fase) | No eliminar ninguna ruta existente durante la migración. |
| `TrainingProfileGate` | `frontend/src/features/training-profile/gate/training-profile-gate.tsx`, `training-profile-gate.service.ts`, `check-training-profile.action.ts` | **REUSE** | Conserva verificación de sesión y perfil sin cambios de contrato. |

### 3.6 Assets de marca y media

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| Wordmark oficial y `BrandMark` | `frontend/public/brand/entrenate-wordmark-master.png`, `frontend/src/components/layout/brand-mark.tsx` | **REUSE** | Asset canónico oficial. Prohibido redibujar o recolorear sin revisión explícita. |
| Exercise Demo V2 y master neutral | `frontend/public/exercises/v2/` (37 ejercicios × frames + `_master/neutral-exercise-model-v1-master.png`), `entrenate-exercise-demo.tsx`, `exercise-demo-v2-registry.ts`, `exercise-movement-demo.tsx`, `workout-guide-exercise-demo.tsx` | **REUSE** | Conservar intactos todos los assets y la reproducción determinística de frames. |
| Imágenes de equipamiento, mapas musculares y onboarding | `frontend/public/equipment/` (24 PNG), `frontend/public/muscle-maps/` (7 PNG), `frontend/public/onboarding/` (8 PNG), `muscle-filter-rail.tsx`, `equipment-images.ts` | **REUSE** (assets) / **UPDATE** (contenedores en su fase) | No modificar ni eliminar assets oficiales. |

### 3.7 Componentes del Coach

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| `CoachHubContent` | `frontend/src/features/coach/components/coach-hub-content.tsx` | **UPDATE** | Evoluciona de lista estática V5 (`/coach`) hacia Home Coach (ojos hero, saludo/contexto, accesos/sugerencias veraces y compositor en la medida del soporte real). |
| `CoachResponseMarkdown` | `frontend/src/features/coach/components/coach-response-markdown.tsx` | **UPDATE** | Reutilizar toda la sanitización de códigos internos y parsing Markdown; actualizar `marker:text-steel` → `marker:text-text-muted` / `info` y tipografía `16px / 500`, `leading-[1.6]`. |
| Primitivas conversacionales compartidas y sheets de módulos Coach | `frontend/src/components/conversation/*`, `progress-coach-conversation-sheet.tsx` (**MIGRATED 03.A.1**), `routine-planner-conversation-sheet.tsx` (**MIGRATED 03.A.2.1**), `adaptive-training-conversation-sheet.tsx` (**MIGRATED 03.A.2.2**) | **MIGRATED (03.A.1, 03.A.2.1, 03.A.2.2)** | Primitivas desacopladas de servicios/proveedores integradas en Progress Coach, Routine Planner y Adaptive Training (`proposalId`/`proposalHash`, snapshot de `SessionAdaptationRequest`, `sensitiveValues` completos, `isStale` 409, límite 500 chars, limpieza confirmada). Post-Session Coach queda pendiente para Fase 03.A.2.3. |
| Flujos de Progress Coach, Routine Planner y Adaptive Training | `progress-coach-entry.tsx`, `progress-coach-exercise-content.tsx`, `routine-planner-entry.tsx`, `routine-planner-proposal-preview.tsx`, `adaptive-training-setup.tsx` | **UPDATE** | Adaptar visualmente a tarjetas Grafito, tipografía y controles nuevos sin alterar servicios, acciones ni validaciones de dominio. |
| `PostSessionCoachSummary` | `frontend/src/features/history/components/post-session-coach-summary.tsx` | **MIGRATED (Fase 03.A.2.3, pending review)** | Migrado a Post-Session Coach V2 (`05-post-session-coach.md`) sobre `/history/[id]` para sesiones completadas: presencia `CoachEyes` 96 px (expresión contextual y copy temporal honesto), resumen protagonista Grafito con métricas tabulares Space Grotesk, análisis de rendimiento con denominadores evaluables reales + detalle expandible por ejercicio, series destacadas consolidadas sin PR históricos, adaptaciones expandibles y 6 consultas determinísticas con `Chip`, `UserMessage` y `CoachMessage` sin chat libre ni voz. |
| Servicios, acciones y tipos de Coach | `frontend/src/features/coach/actions/*` (14 archivos), `services/*` (4), `types/*` (4), `coach-provider-errors.ts` | **REUSE** | Contratos tipados centralizados y validados; no modificar en fases visuales. |
| Conversación global unificada e historial persistente de hilos | *(sin backend/frontend actual)* | **BLOCKED** | Requiere especificación funcional y endpoints backend de orquestación multi-módulo y persistencia con políticas de retención/privacidad. |

### 3.8 Expresiones y animaciones existentes

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| `LiveCoachFace` y CSS de estados V5 | `frontend/src/features/training/components/live-coach-face.tsx`, `live-coach-face.module.css` | **RETIRE** (reemplazado por `CoachEyes` compartido) | Actualmente limitado a círculos rígidos sin morph (gap ~58.8% en lugar de ~28%), acoplado a `features/training/` y con micro-elementos externos prohibidos por la nueva dirección (`thoughtBubbles` y `ideaBeacon` foquito térmico). Sus buenas prácticas (`prefers-reduced-motion`, `data-state` estático) se trasladan a `CoachEyes`. |
| Animación de entrada Live Coach | `frontend/src/features/training/components/live-coach-prototype.module.css` | **UPDATE** | Alinear a tokens `--motion-standard` (`180ms`) y `--ease-precise` / `--ease-organic`, `translateY(6px)` para contenido conversacional. |
| Feedback animado `±15 s` del descanso | `frontend/src/features/training/components/guided-training-view.tsx` (Web Animations API, líneas 207–231) | **REUSE** / **UPDATE** menor | Ya respeta `prefers-reduced-motion`; alinear duración/easing a tokens. |
| Indicador de experiencia y demos de movimiento | `experience-level-indicator.tsx`, `exercise-movement-demo.tsx` | **REUSE** | Sin deuda estructural. |

### 3.9 Experiencia por voz

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| Orquestador Live Coach (captura STT, TTS, fallback texto, estados y confirmaciones) | `frontend/src/features/training/components/live-coach-prototype.tsx` (1.461 líneas) | **UPDATE** (visual y modularización UI, preservando lógica autoritativa) | Reutilizar íntegramente `MediaRecorder` + jerarquía de codecs, límite 15 s, proxy TTS `/api/coach/live/speech`, lifecycle de `Audio` con cleanup de URLs, cancelación segura y fallback texto. Migrar visualmente a integración operativa en pantalla de Training, botón circular `44/56/76px` (cerámico disponible / térmico escucha + stop / grafito proceso y reproducción) y datos estructurados primero con transcripción expandible. |
| Proxy de audio TTS | `frontend/src/app/api/coach/live/speech/route.ts` | **REUSE** | Mantiene auth Bearer, `no-store`, `responseId` ownership y streaming `audio/mpeg`. |
| Onda sonora ligada a audio real (`Web Audio API`) | *(inexistente hoy)* | **CREATE** | Implementar con `AudioContext` / `AnalyserNode` sobre el `MediaStream` activo (térmico) y reproducción real (cerámico), con fallback honesto sin simular captura falsa si el navegador restringe el analizador. |
| Voz global fuera de sesión activa (en Home Coach / Conversación) | *(solo existe `CoachLiveController` acotado a sesión activa)* | **BLOCKED** | Requiere soporte funcional/backend para STT/TTS y conversación fuera de una sesión de entrenamiento activa. |
| Streaming STT parcial, manos libres / VAD y preferencias de voz ampliadas + haptics | *(solo toggle booleano `voice_enabled` en `localStorage`, sin `navigator.vibrate`)* | **BLOCKED** | Requiere aprobación y diseño funcional antes de exponer controles. |

### 3.10 Training y temporizadores

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| `ActiveTrainingContent` | `frontend/src/features/training/components/active-training-content.tsx` | **UPDATE** | Preservar recovery de sesión, modos guiado/libre, dirty-guard, sincronización `updatedSession`, `complete`/`cancel` y acciones de Live Coach. Revisar elevación/persistencia del `guidedRest` (cálculo por timestamp en vez de decremento ciego de `setInterval` para evitar drift en segundo plano). |
| `GuidedTrainingView` (`GuidedSetForm` + `RestView`) | `frontend/src/features/training/components/guided-training-view.tsx` | **UPDATE** | Migrar controles numéricos deportivos (botones `−/+` >= `48px` contextuales sin imponer `2,5 kg` global, edición directa opcional, copiar última serie solo como borrador, sin `font-extrabold`), y migrar `RestView` a **Temporizador Variante C** (números cerámicos `64–80px` Space Grotesk, `CoachEyes` en expresión `Relajado`, barra fina térmica, siguiente ejercicio/serie, `±15 s`, y pausa/reanudar sujeto a decisión #4). |
| `FreeTrainingView` | `frontend/src/features/training/components/free-training-view.tsx` | **UPDATE** | Alinear tabla/inputs de carga libre a nuevos tokens, tipografía Space Grotesk + Manrope y targets táctiles. |
| `TrainingProgressRail` | `frontend/src/features/training/components/training-progress-rail.tsx` | **UPDATE** | Cambiar barra de `bg-info/55` a semántica definida en `DESIGN.md` (distinguiendo progreso de sesión, series y secuencia sin indicadores redundantes). |
| `ActiveSessionRecoveryDialog` | `frontend/src/features/training/components/active-session-recovery-dialog.tsx` | **UPDATE** | Alinear overlay a Grafito radio `24px` y nuevos botones; conservar toda la lógica de recuperación/cancelación. |
| Lógica y servicios de Training | `actions/training.actions.ts`, `services/training.service.ts`, `types/training.types.ts`, `training-position.ts`, `active-session-time.ts` | **REUSE** | Fuente de verdad en cliente para contratos de sesión, `getFirstMissingTarget` y stale session; no alterar contratos. |

### 3.11 Confirmaciones y acciones pendientes

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| `LiveAdaptationPreviewContent` | `frontend/src/features/training/components/live-adaptation-preview.tsx` | **UPDATE** | Alinear a tarjeta Grafito, jerarquía antes/después clara y Space Grotesk; conservar transparencia de ejercicios retenidos/omitidos y cambios de prescripción. |
| Confirmación de acciones pendientes en Live Coach | `frontend/src/features/training/components/live-coach-prototype.tsx`, `features/coach/actions/live-coach-pending-action.actions.ts` | **UPDATE** (UI) / **REUSE** (acciones y reglas) | Preservar single-use, TTL, stale/conflict handling, edición verbal previa y confirmación táctil/verbal; usar botón cerámico rectangular para confirmar y rojo semántico/neutral para cancelar. |
| `RoutinePlannerConfirmationSheet` y `AdaptiveTrainingConfirmationSheet` | `frontend/src/features/coach/components/routine-planner-confirmation-sheet.tsx`, `adaptive-training-confirmation-sheet.tsx` | **UPDATE** | Migrar overlays a radio `24px`, tarjetas Grafito, botones primarios cerámicos y patrones de confirmación unificados; preservar idempotencia y stale detection. |
| `RoutineDraftRecoveryDialog` y `ProfileEditorDialog` | `frontend/src/features/routines/components/routine-draft-recovery-dialog.tsx`, `features/training-profile/profile/components/profile-editor-dialog.tsx` | **UPDATE** | Alinear diálogos a overlay primitivo compartido; conservar recuperación de borradores y edición de perfil. |

### 3.12 Gráficos y métricas

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| `ExerciseProgressChart` | `frontend/src/features/progress/components/exercise-progress-chart.tsx` | **UPDATE** | Migrar a patrón **Evolution Chart**: serie protagonista en `thermal-accent` (`2–2,5px` en vez de `stroke-steel` `3px`), puntos reales, referencias `~1px`, tooltip/texto sobre Grafito, y explicitar que el eje X representa orden de sesiones (o evaluar eje temporal real). Conservar teclado accesible (`r="22"`, `tabIndex={0}`), `aria-live` y `sr-only`. |
| `ProgressHubContent` y `ExerciseProgressContent` | `frontend/src/features/progress/components/progress-hub-content.tsx`, `exercise-progress-content.tsx` | **UPDATE** | Integrar bajo destino `Mi actividad` manteniendo acceso directo a `/progress` y `/exercises/[id]/progress`; migrar escalas métricas a Space Grotesk y formato `es-AR`. |
| `TrainingActivityCalendar` | `frontend/src/features/history/components/training-activity-calendar.tsx` | **UPDATE** | Migrar paleta (`steel` → tokens nuevos), integrar en `Mi actividad` como base del calendario de consistencia; conservar vista mes/año y diálogo de día. |
| `HistoryContent` y `HistoryDetailContent` | `frontend/src/features/history/components/history-content.tsx`, `history-detail-content.tsx` | **UPDATE** | Integrar en `Mi actividad`; adaptar tabla compacta de series (serie, peso, reps, RIR, estado, guion si pendiente, omitidos diferenciados). |
| `HomeContent` y `SessionPickerSheet` | `frontend/src/features/home/components/home-content.tsx`, `session-picker-sheet.tsx` | **MIGRATED (Fase 02.B, visually approved)** | Migrado a Coach Home V2 (`01-coach-home.md`): presencia `CoachEyes` (128/112 px), saludo/subtítulo contextual, única tarjeta deportiva Grafito para los 7 estados reales (A–G) con iconografía contextual Lucide en acciones principales (`CalendarDays` / `Play`), selector de sesiones en `BottomSheet` con confirmación explícita de inicio y recuperación de sesión activa, y accesos compactos `Chip` (`¿En qué te ayudo?`) a herramientas reales del Coach sin compositor ni voz fuera de Training. |
| Formateadores y lógica de progreso/historial | `progress-formatters.ts`, `progress-trend.ts`, `activity-calendar.ts`, `history-formatters.ts`, servicios y acciones de `progress/` y `history/` | **REUSE** | Mantener cálculos y formateo `es-AR` sin inventar métricas desde UI. |
| `Comparison Chart`, `Training Volume` por grupo muscular, adherencia planificada vs. real, nuevos `PRs` y tarjetas compartibles | *(sin contratos backend actuales)* | **BLOCKED** | Requieren definición de dominio y endpoints backend antes de exponerse. |

### 3.13 Estados loading, empty, error y retry

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| Cliente HTTP y manejo tipado de errores | `frontend/src/services/api-client.ts`, `frontend/src/features/coach/coach-provider-errors.ts` | **REUSE** | Conserva clasificación (`validation`, `unauthorized`, `not-found`, `conflict`, `rate-limit`, `server`, `network`) sin exponer excepciones internas. |
| Estados de cuenta/sesión en `AppShell` | `frontend/src/components/layout/app-shell.tsx` (líneas 105–140) | **UPDATE** | Actualizar visualmente (skeleton/alert/botones nuevos) preservando retry y cerrar sesión ante fallo. |
| Estados de pantalla en features (`Home`, `Training`, `Routines`, `Exercises`, `History`, `Progress`, `Coach`, `Profile`, `Auth`, `Onboarding`) | Todos los `*-content.tsx` y `*-form.tsx` | **UPDATE** (por fase) | Conservar todos los estados loading/empty/error/retry/insufficient-data/disabled; estandarizar skeletons de pulso sutil (sin shimmer) y estados vacíos accionables. |

### 3.14 Componentes responsive

| Elemento | Archivo(s) reales | Clasificación | Detalle de auditoría y acción requerida |
|---|---|---|---|
| Arquitectura de breakpoints actual | 199 usos `sm:`, 54 usos `md:`, solo **1** uso `lg:`/`xl:` en todo `frontend/src/` | **UPDATE** | Actualmente desktop solo centra una columna móvil (`max-w-2xl`) con Bottom Nav fija abajo. Incorporar layout desktop con **sidebar lateral (`lg:`)** de 3 destinos (`Entrenar · Coach · Mi actividad`) y contenedor de trabajo adaptado sin estirar artificialmente controles móviles. |
| Safe areas y teclado móvil | `app-shell.tsx` (`env(safe-area-inset-top/bottom)`), sheets `<dialog>` | **UPDATE** | Mantener safe areas en Bottom Nav, headers y compositor conversacional prioritario con teclado virtual abierto; validar `390×667`, `390×844`, móviles pequeños (`360px`), zoom y desktop en cada fase. |

---

## 4. Dependencias funcionales pendientes

| ID | Dependencia funcional | Tipo | Fases afectadas | Impacto / Mitigación |
|---|---|---|---|---|
| **DEP-01** | Orquestador de **Coach conversacional global** multi-módulo | Backend + Frontend funcional | Fase 02 (Home Coach), Fase 03 (Conversación) | Mientras no exista, Fase 02/03 solo expone conversaciones reales existentes (Progress, Routine Planner, Adaptive Training, Live Coach en Training) y accesos directos honestos; nunca simular conversación global falsa. |
| **DEP-02** | **Historial persistente de conversaciones** y "Nueva conversación" | Backend + Privacidad/Retención | Fase 03 (Conversación) | Mantener sesiones conversacionales efímeras y explícitamente marcadas como temporales hasta implementar persistencia y políticas de borrado. |
| **DEP-03** | **Voz (STT/TTS) fuera de Training** (en Home Coach / Conversación) | Backend (`CoachLiveController` hoy requiere sesión activa) | Fase 02, Fase 03 | No habilitar micrófono en pantallas sin endpoint de voz operativo; mantener compositor textual operativo y claro. |
| **DEP-04** | **Persistencia global del temporizador de descanso** fuera de `/training` + pausa/reanudar | Frontend arquitectura (o Backend si se requiere multi-dispositivo) | Fase 02 (Active Session Bar), Fase 04 (Training / Variante C) | En Fase 02/04 definir estado compartido por timestamp en cliente (`AppShell` + `sessionStorage` por cuenta) para que salir de `/training` no reinicie ni pierda el descanso. |
| **DEP-05** | **Preferencias ampliadas de voz** (`Conversacional`/`Equilibrado`/`Silencioso`), **haptics** y **preferencia in-app de movimiento reducido** | Frontend funcional (y opcional perfil backend) | Fase 04 (Live Coach), Fase 10 (Perfil) | Conservar el toggle actual por cuenta y `prefers-reduced-motion` del sistema hasta aprobar extensión funcional. |
| **DEP-06** | **Manos libres / detección de turnos** y **streaming STT parcial** | Backend + Proveedor + Frontend | Futuro post-migración | Mantener modelo principal "tocar para hablar / tocar para enviar" y transcripción al finalizar captura. |
| **DEP-07** | **Métricas nuevas en `Mi actividad`** (volumen por músculo, adherencia planificada vs real, récords nuevos, tarjetas compartibles) | Backend (Dominio + API) | Fase 06 (`Mi actividad`) | Fase 06 migra únicamente calendario de actividad, historial, detalle/resumen post-sesión y progreso por ejercicio ya existentes en API. |
| **DEP-08** | **Suscripción premium con prueba** (precios, duración, pagos, estados de acceso) | Producto + Backend + Billing | Fase 09 (`Auth / Suscripción`) | Fase 09 migra únicamente las 4 pantallas de Auth existentes (`login`, `register`, `forgot-password`, `reset-password`); la suscripción queda bloqueada hasta especificación propia. |
| **DEP-09** | **Discomfort & Restrictions (V3.1)**, **Nutrition Coach (V4)** y **Proactive Coach global (V5)** | Backend + Dominio + Seguridad | Futuro roadmap Coach | Mantener entradas no disponibles estrictamente deshabilitadas / "Próximamente" o ausentes, nunca operativas. |

---

## 5. Riesgos de regresión y mitigaciones

| Riesgo | Severidad | Causa raíz auditada | Mitigación obligatoria |
|---|---|---|---|
| **Contraste invertido en botones primarios durante Fase 01** | Alta | `Button` `primary` pasa de superficie mineral oscura con texto blanco a **Cerámica sólida (`#F3F1EB`) con texto/iconos oscuros (`#101113`)**. Clases override en features (como `text-text-primary` o `[&_svg]:text-thermal-accent`) podrían dejar texto claro sobre fondo claro. | Auditar todas las invocaciones de `<Button>` y `buttonClassName` en Fase 01; verificar contraste WCAG AA en cada variante y estado (`hover`, `pressed`, `disabled`, `loading`). |
| **Faux-bold tipográfico con Space Grotesk** | Media | 20 ocurrencias de `font-extrabold` / `fontWeight: 800` heredadas de Raleway; Space Grotesk llega hasta `700`. | Reemplazar `font-extrabold` / `800` por `font-bold` (`700`) desde Fase 01 y validar renderizado en Windows/iOS/Android. |
| **Ruptura de colores por retiro prematuro de `--steel`** | Alta | 60 referencias activas a `steel` en 21 archivos. | Mantener `--steel: var(--info)` como alias transicional desde Fase 01 hasta completar las fases de pantalla y verificar 0 ocurrencias antes de borrarlo. |
| **Desalineación de foco/inputs en iOS y targets < 44px** | Media | `Input` hoy usa `14px` (provoca zoom en iOS Safari) y `PasswordInput` toggle mide `40px` (`size-10`). | Subir `Input` a `16px` (`text-base`) y `52px` de alto, y `PasswordInput` toggle a `>= 44px` en Fase 01. |
| **Rotura de deep links, redirects o recuperación de sesión al pasar a 3 destinos** | Alta | 10 referencias a `"/home"`, `TrainingProfileGate`, cancelación de sesión y `revalidatePath("/home")`. | Conservar rutas existentes (`/home`, `/routines`, `/progress`, `/history`, `/exercises`, `/coach`, `/training`, `/profile`) con compatibilidad explícita antes de cambiar redirects en Fase 02. |
| **Regresión en flujos críticos de Live Coach V1 y Training** | Crítica | `live-coach-prototype.tsx` (1.461 líneas) concentra STT, TTS, confirmaciones single-use, stale checks, proactive y sync de sesión. | No alterar acciones/servicios ni reglas de confirmación; desacoplar únicamente capa visual (`CoachEyes`, controles de voz, layout) con pruebas manuales E2E completas en Fase 04. |
| **Rendimiento / batería en móvil por animaciones de `CoachEyes`** | Media | 9 expresiones morfeables + parpadeo/mirada periódicos en múltiples pantallas. | Usar solo propiedades compuestas/SVG livianas, pausar con `IntersectionObserver` y `document.visibilityState === "hidden"`, y apagar animaciones no esenciales con `prefers-reduced-motion`. |
| **Duplicación de rostros del Coach en transición Home → Conversación** | Baja/Media | Renderizar simultáneamente ojos hero y ojos en header durante la transición de `~320ms`. | Garantizar un único componente/instancia de ojos visible en cada instante de la transición. |
| **Desfase con Production Readiness** | Media | Mezclar migración visual con cambios de infraestructura, seguridad o contratos API. | Mantener los hitos de Production Readiness en `docs/PROJECT-STATUS.md` intactos e independientes de la migración visual. |

---

## 6. Orden de implementación y estado de fases

| Fase | Alcance principal | Dependencias | Validación mínima (`docs/agent-workflow.md`) | Estado |
|---|---|---|---|---|
| **Fase 00** | **Consolidación documental y auditoría de migración** (`DESIGN.md`, `docs/design-system.md`, `docs/design-migration.md`, sincronización docs, retiro de borrador temporal) | Ninguna | Revisión cruzada documental + `npm run check:quick` (sin tocar código) | **COMPLETED** |
| **Fase 01.A** | **Visual Foundations & Shared UI + Visual Polish** (tokens CSS Obsidiana/Grafito/Cerámica/Térmico/Titanio + `--border-control: #707680` + radios `8/12/16/20/24px` + motion y `@layer base` en `globals.css`, retiro de `--secondary`, `Space Grotesk` `600/700` + `Manrope` `400–700` en `layout.tsx`, normalización auditada de `Raleway` y `font-extrabold`, `Button`/`Input`/`PasswordInput`/`Alert`, nuevas primitivas `Chip`/`SegmentedControl`/`BottomSheet` con scroll lock/`Skeleton` sobre `--surface-active` `0.72–1.0`, laboratorio dev-only `/dev/design-system` con 404 verificado en producción, actualización de `.impeccable/design.json`) | Cierre de Fase 00 | Commit `e48ced1`; implementación y apariencia aprobadas por el responsable de producto; `check:quick` + `lint` + `typecheck` + `next build` (33/33) + 404 en producción OK *(verificaciones interactivas en navegador automatizado pendientes)* | **CLOSED (visually approved)** |
| **Fase 01.B** | **Coach Identity & Voice UI + Coach Personality Polish** (`CoachEyes` con motor `coach-eyes-geometry.ts` de 12 segmentos cúbicos Bézier, Organic Morph interrumpible 320 ms en 9 expresiones refinadas —diferenciación Atención/Sorpresa, Concentración/Relajado y contorno empático de Preocupación—, `size` explícito como ancho visible de ojos dentro de `viewBox -22 -30 208 132`, 9 estados operativos independientes, 9 gestos con retorno contextual, parpadeo ambiental 4–9 s con pausa por visibilidad, reactividad de audio externa, reduced motion y 0 re-renders por frame; `VoiceMicButton` en 44/56/76 px y 7 estados con eje central estable al aparecer cancelar captura; `AudioWaveform` térmico/cerámico/idle simétrico en 3 densidades; ampliación de `/dev/design-system` con Coach Lab, 8 escenarios contextuales y Voice Lab simulado) | Cierre de Fase 01.A | Commit `86d2825`; implementación y apariencia aprobadas por el responsable de producto; verificador matemático de 81 transiciones (891 frames, 0 fallos) + `eslint` + `tsc` + `next build` (33/33) + `check:quick` + 404 en producción + SSR dev OK *(verificaciones interactivas en navegador automatizado pendientes)* | **CLOSED (visually approved)** |
| **Fase 01.C** | **Design System Consolidation & Validation** (revisión de consistencia documental/código, promoción del verificador reproducible a `frontend/scripts/verify-coach-morph.mjs`, auditoría de aislamiento 0 APIs/permisos en `components/ui/` y `/dev/`, sincronización de `docs/design-system.md` y `.impeccable/design.json`, smoke tests en producción `next start`, inventario preliminar solo lectura para Fase 02) | Cierre de Fase 01.A y 01.B | `verify-coach-morph.mjs` (81 transiciones / 891 frames, 0 fallos) + `eslint` + `tsc` + `next build` (33/33) + `check:quick` + smoke tests producción (404 en `/dev/design-system`, 200/307 en 9 rutas) + 0 diff en `backend/`/`package.json`/`public/` *(pruebas interactivas de navegador automatizado documentadas como pendientes)* | **CLOSED (Foundations consolidated)** |
| **Fase 02.A** | **AppShell & Coach First Navigation** (`docs/design/screens/00-app-shell.md`: migración a navegación integrada de 3 destinos `Entrenar · Coach · Mi actividad` sobre Obsidiana con Lucide + `CoachEyes`, resolución por segmento/árbol en `app-navigation.ts`, retiro de `bottom-nav-icons.tsx`, cabecera Home con wordmark oficial + cuenta `44×44px`, columna desktop `600px` en Coach Home conservando ancho de otras features, región `bottomSlot` componible sin hueco vacío, y enlaces contextuales mínimos a `/exercises`, `/history` y `/coach`) | Cierre de Fase 01.C + `00-app-shell.md` | Commit `8a328a3`; apariencia aprobada por el responsable de producto; `eslint` + `tsc` + `next build` (33/33) + `check:quick` + `verify-coach-morph.mjs` + smoke tests producción *(pruebas interactivas de navegador automatizado pendientes)* | **CLOSED (visually approved)** |
| **Fase 02.B** | **Coach Home V2** (`docs/design/screens/01-coach-home.md`: ajuste de proporción visible de `BrandMark` header a 143–148 px contemplando márgenes PNG, `chipClassName` en `Chip`, `CoachEyes` 128/112 px sobre Obsidiana, tarjeta deportiva contextual única Grafito para estados reales A–G con iconografía contextual Lucide `CalendarDays`/`Play` en acciones principales, `SessionPickerSheet` sobre `BottomSheet` con confirmación explícita 56 px y recuperación de sesión activa, accesos compactos `Chip` en `¿En qué te ayudo?` sin compositor ni voz fuera de Training) | Cierre de Fase 02.A + `01-coach-home.md` | Revisión visual aprobada en mobile, desktop y `BottomSheet`; `eslint` + `tsc` + `next build` (33/33) + `check:quick` + `verify-coach-morph.mjs` + smoke tests producción + auditoría Impeccable *(pruebas interactivas de navegador automatizado pendientes)* | **CLOSED (visually approved)** |
| **Fase 03.A.1** | **Conversation Design System & Progress Coach + Visual Polish** (`docs/design/screens/02-coach-conversation.md`: primitivas compartidas en `frontend/src/components/conversation/` desacopladas de servicios/proveedores —`ConversationShell` modal/página, `ConversationHeader` con `CoachEyes` 48 px, `ConversationThread` con auto-scroll inteligente y salto al final, `UserMessage`, `CoachMessage` abierto en Manrope `16 px / 400` `leading-[1.6]` con slot `structuredContent`, `ConversationComposer` Grafito 20 px textual sin voz con límite 500 chars, contador oculto en vacío + advertencia de proximidad sin layout shift e IME-safe, `ConversationProcessing`, `ConversationError` y `ConversationEmptyState`— e integración real en `ProgressCoachConversationSheet` con aviso explícito de independencia entre turnos, limpieza confirmada vía `BottomSheet` con ícono `Trash2`, `exerciseId`, `requestEpochRef`, `CoachResponseMarkdown` y `coach-provider-errors.ts`) | Cierre de Fase 02.B + `02-coach-conversation.md` | Revisión visual favorable en mobile y desktop + polish aplicado; `eslint` + `tsc` + `next build` (33/33) + `check:quick` + `verify-coach-morph.mjs` + smoke tests producción *(QA interactivo en navegador pendiente)* | **CLOSED (visually approved)** |
| **Fase 03.A.2.1** | **Routine Planner V2 + Visual Polish** (`docs/design/screens/03-routine-planner.md`: entrada `/coach/routines` con `CoachEyes` 128 px, tarjeta Grafito de perfil real y acceso «Editar mi perfil»; procesamiento en concentración sin pasos falsos; propuesta `/coach/routines/proposal` con tarjeta resumen de métricas estructuradas reales sin confundir ocurrencias/únicos ni series totales/efectivas, distribución semanal expandible con series/reps en Space Grotesk tabular, volumen muscular efectivo expandible con barras neutrales en Titanio aclarando comparación relativa entre grupos, diagnósticos visibles no colapsados, conversación explicativa sobre `components/conversation/` con manejo de `stale` 409 y limpieza confirmada, y confirmación/resultado sobre `BottomSheet` invitando a revisar observaciones e interpretando `createdNow` e `isActive`; pendientes funcionales futuros registrados para evaluación del motor: relación duración disponible/estimada vs volumen objetivo, criterios del estimador de duración, casos con tiempo disponible sin volumen completo y tono conversacional natural) | Cierre de Fase 03.A.1 + `03-routine-planner.md` | Revisión visual aprobada + polish aplicado; `eslint` + `tsc` + `next build` (33/33) + `check:quick` + `verify-coach-morph.mjs` + smoke tests producción + auditoría Impeccable *(QA interactivo en navegador pendiente)* | **CLOSED (visually approved)** |
| **Fase 03.A.2.2** | **Adaptive Training V2 + Visual Polish** (`docs/design/screens/04-adaptive-training.md`: configuración `/coach/adaptive-training/[routineId]/[routineDayId]` con `CoachEyes` Atención 128 px, resumen de sesión original, presets de tiempo + «Sin límite adicional» + «Otro» 15–240 min, `SegmentedControl` Normal/Más liviano, equipamiento en 3 modos explícitos preservando `null`/`[]`/array y ejercicios excluidos; generación en Concentración; revisión en `adaptive-training-proposal-review.tsx` con comparación Titanio/Térmico, factibilidad térmica neutral «Adaptada para hoy» separada de advertencias reales, agrupación expandible de cambios compatibles con RIR explicado como repeticiones en reserva y `SegmentedControl` Adaptado/Original; conversación sobre `components/conversation/` y confirmación sobre `BottomSheet` preservando `ActiveSessionRecoveryDialog` ante 409) | Cierre de Fase 03.A.2.1 + `04-adaptive-training.md` | Revisión visual aprobada + polish aplicado; `eslint` + `tsc` + `next build` (33/33) + `check:quick` + `verify-coach-morph.mjs` + smoke tests producción *(QA interactivo en navegador pendiente)* | **CLOSED (visually approved)** |
| **Fase 03.A.2.3** | **Post-Session Coach V2.1 — Information Simplification + Performance Semantics Polish** (`docs/design/screens/05-post-session-coach.md`: unificación Coach First de `/history/[id]` para sesiones completadas en 3 niveles aprobada visualmente + separación explícita entre cumplimiento de repeticiones, esfuerzo/RIR y datos insuficientes en UI y redacción determinística de `PostSessionCoachAnswerResolver` sin cambiar contratos API ni reglas del motor; pendientes deportivos futuros registrados para revisión específica: selección de RIR objetivo según experiencia/ejercicio, interpretación contextual de proximidad al fallo, relación rendimiento/esfuerzo/recuperación, comparaciones históricas equivalentes, progresión contextualizada y consistencia semántica entre todos los módulos de Coach) | Cierre de Fase 03.A.2.2 + `05-post-session-coach.md` | Revisión visual V2.1 y Performance Semantics Polish aprobados; `dotnet test` (17/17 `PostSessionCoachSummaryEngineTests`, 774/774 Coach) + `eslint` + `tsc` + `next build` (33/33) + `check:quick` + smoke tests producción *(QA interactivo en navegador pendiente)* | **CLOSED (visually approved)** |
| **Fase 03.B.0** | **Global Coach Orchestrator · Architecture Definition** ([`docs/architecture/global-coach-orchestrator.md`](architecture/global-coach-orchestrator.md): arquitectura lógica sobre Clean Architecture/MediatR/PostgreSQL, contexto global en 3 niveles con presupuestos y proyecciones acotadas, enrutamiento híbrido de 8 intenciones cerradas, evolución compatible de proveedor IA `IGlobalCoachModelProvider`, persistencia conceptual de hilos/turnos/propuestas, ciclo de vida de confirmación explícita, contratos tipados compatibles con `CoachMessage.structuredContent`, contrato centralizado de personalidad/comunicación deportiva en `03.B.3`, threat model, estrategia de pruebas y hoja de ruta `03.B.1`–`03.E`) | Cierre de Fase 03.A.2.3 (`618a52d`) | Commit `bdc0dbb`; documento arquitectónico aprobado con decisiones consolidadas | **CLOSED (approved)** |
| **Fase 03.B.1** | **Global Context Foundation** (contratos internos `GlobalCoachSnapshot`, `GlobalCoachModelContext`, `GlobalCoachContextOptions` validado al inicio, `IGlobalCoachContextBuilder`/`GlobalCoachContextBuilder`, `IGlobalCoachContextReadStore`/`GlobalCoachContextReadStore` con 4 proyecciones SQL `AsNoTracking` acotadas + consultas especializadas bajo demanda + spike empírico de Groq `json_schema` `strict: true` sobre `/responses`) | Cierre de Fase 03.B.0 (`bdc0dbb`) | Commit `3289de4`; validado en unit tests + PostgreSQL real en gate de `03.B.2` | **CLOSED (approved)** |
| **Fase 03.B.2** | **Conversation Persistence** (entidades `ConversacionCoach` + `TurnoConversacionalCoach`, migración `AddGlobalCoachConversationPersistence` con índices únicos `ClientTurnId`, `Secuencia` e índice único parcial `WHERE "Estado" = 1`, `GlobalCoachPersistenceOptions` validado al inicio, `GlobalCoachStructuredState`, `IGlobalCoachConversationService`/`GlobalCoachConversationStore` con ownership estricto, idempotencia, política `SupersededTurn` para turnos superados, concurrencia multi-instancia, recuperación de leases abandonados por `AttemptId`, paginación, ventana de 6 turnos completados, borrado en cascada y purga por retención 90 días —ejecución automática programada registrada como requisito de `03.B.5` antes de `03.C`—) | Cierre de Fase 03.B.1 (`3289de4`) | Commit `fd6f7f1`; `dotnet test backend/Entrenate.sln -c Release` conjunto (818 Application + 55 Infrastructure PostgreSQL) + `has-pending-model-changes: 0` | **CLOSED (approved)** |
| **Fase 03.B.3** | **Intent Routing & Read-Only Coach** (`IGlobalCoachModelProvider`/`GroqGlobalCoachModelProvider` con `json_schema` estricto y preservando `ICoachConversationProvider`, `GlobalCoachPersonality` centralizada con sanitizador backend, `GlobalCoachEntityResolver`, `GlobalCoachIntentRouter` híbrido de 13 intenciones cerradas, `GlobalCoachCapabilityDispatcher` de solo lectura reutilizando `Progress`, `PostSession` y contexto acotado, `GlobalCoachResponseComposer`, `GlobalCoachOrchestrator` con presupuesto total 45 s < lease 60 s, migración `AddGlobalCoachTurnStructuredPayload`, `GlobalCoachController` autenticado y rate limit HTTP 30 msg / 5 min por usuario —sin propuestas globales ni conexión a Home—) | Cierre de Fase 03.B.2 (`fd6f7f1`) | `dotnet test backend/Entrenate.sln -c Release` (Application + Infrastructure PostgreSQL) + `has-pending-model-changes: 0` *(pendiente de revisión y commit)* | **IMPLEMENTED (pending review)** |
| **Fase 03.B.4–5** | **Global Coach Orchestrator (Backend incremental restante):** `03.B.4` Proposal Orchestration · `03.B.5` Backend Integration & Hardening (incluye activación automática de `PurgeExpiredConversationsAsync`) | Cierre de `03.B.3` | Unit + integración EF Core + seguridad/grounding por subfase | **PENDING** |
| **Fase 03.C–E** | **Coach Home Integration (`03.C`), Global Voice (`03.D`) y Conversation QA (`03.E`)** (incluye backlog de personalidad conversacional natural en español rioplatense, evitar jerga interna, grounding y revisión deportiva transversal preservada) | `03.B.5` | `npm run check:full` + QA visual + E2E autenticados | **PENDING** |
| **Fase 04** | **Training & Live Coach + Temporizador Variante C** (`ActiveTrainingContent`, `GuidedTrainingView`, `FreeTrainingView`, `TrainingProgressRail`, integración operativa de voz, onda ligada a audio real, retiro de `LiveCoachFace` legacy) | Fase 01, Fase 03 + Decisión #4 | `npm run check:full` + Impeccable + E2E de sesión guiada/libre, descanso, STT/TTS y confirmaciones | **PENDING** |
| **Fase 05** | **Entrenar y Rutinas** (hub operativo `Entrenar`, lista/detalle/creación/edición de rutinas, borradores, acceso a Adaptive Training y Routine Planner) | Fase 01, Fase 02 | `npm run check:screen` + Impeccable | **PENDING** |
| **Fase 06** | **Mi actividad** (unificación de Historial, Calendario, Progreso por ejercicio, `Evolution Chart` térmico, `PostSessionCoachSummary`; sin inventar métricas bloqueadas en DEP-07) | Fase 01, Fase 02 | `npm run check:screen` + Impeccable | **PENDING** |
| **Fase 07** | **Biblioteca de ejercicios** (`ExerciseCatalog`, filtros musculares, conservación intacta de Exercise Demo V2) | Fase 01, Fase 02 | `npm run check:screen` + Impeccable | **PENDING** |
| **Fase 08** | **Onboarding** (`OnboardingShell` y 11 pasos + summary, limpieza de `rgba(225,115,78,0.18)` y `font-extrabold`, conservación de assets oficiales) | Fase 01 | `npm run check:screen` + Impeccable | **PENDING** |
| **Fase 09** | **Auth** (`AuthShell`, login/register/forgot/reset; **Suscripción queda BLOCKED** por DEP-08) | Fase 01 | `npm run check:screen` + Impeccable | **PENDING** |
| **Fase 10** | **Perfil y preferencias** (`ProfileContent`, `ProfileEditorDialog`, acceso desde header, conservación de privacidad/seguridad) | Fase 01, Fase 02 (+ DEP-05 si se aprueban preferencias ampliadas) | `npm run check:screen` + Impeccable | **PENDING** |
| **Fase 11** | **Limpieza final y validación global** (retiro definitivo de alias `--steel` tras verificar 0 usos, auditoría integral mobile/desktop/a11y/reduced-motion/rendimiento, actualización final de `docs/PROJECT-STATUS.md`) | Fases 01–10 | `npm run check:full` + auditoría integral + capturas de estados reales | **PENDING** |

---

## 7. Criterios de aceptación por fase

### Transversales (obligatorios en toda fase con código)
1. **Cero cambios fuera de alcance:** sin modificaciones en `backend/`, sin cambios de contratos API, sin librerías nuevas sin justificación aprobada, sin eliminar rutas existentes ni assets oficiales.
2. **Tokens y tipografía:** cero colores raw nuevos en componentes; Space Grotesk (`<= 700`) y Manrope (`400–700`) consistentes; mínimo funcional `13px`; `tabular-nums` en cifras comparables.
3. **Accesibilidad y ergonomía:** targets `>= 44×44px` (`48px` estándar, `56–64px` operativos), foco térmico visible `2px`, labels accesibles, alternativa táctil/textual a toda acción por voz, estados nunca dependientes solo del color, `prefers-reduced-motion` verificado.
4. **Resiliencia operativa:** preservados `loading`, `empty`, `error`, `retry`, `disabled`, bloqueo de envíos duplicados, recovery de sesiones/borradores y confirmación explícita de mutaciones del Coach.
5. **Responsive:** validado en móvil pequeño (`360px`), `390×667`, `390×844`, teclado abierto, safe areas, zoom y desktop sin overflow horizontal.
6. **Calidad verificable:** ejecutar el tier correspondiente de [`docs/agent-workflow.md`](agent-workflow.md) (`check:quick`, `check:screen`, `check:full`) y reportar resultados reales sin omitir limitaciones.

---

## 8. Propuesta concreta para Fase 01 — Foundations & Shared UI

**Objetivo:** Materializar los cimientos visuales de **Inteligencia en movimiento** en `frontend/src/` sin alterar rutas, navegación de 5 destinos ni lógica de negocio de ninguna feature.

**Alcance exacto propuesto:**
1. **Tokens globales (`frontend/src/app/globals.css`):**
   - Actualizar variables de color a Obsidiana/Grafito/Cerámica/Térmico (`#101113`..`#82AFC5`).
   - Mantener `--steel: var(--info)` como alias transicional documentado; retirar `--secondary` (0 usos).
   - Actualizar radios (`--radius-container: 1.25rem`, agregar `--radius-overlay: 1.5rem`) y agregar tokens de motion (`--motion-instant`..`--motion-celebration`, `--ease-precise`, `--ease-organic`, `--ease-expressive`).
   - Reemplazar los 5 `rgba()` V5 hardcodeados en `globals.css` por tokens/mixes semánticos.
2. **Tipografía (`frontend/src/app/layout.tsx` + limpieza de `font-extrabold`):**
   - Cambiar `Raleway` por `Space_Grotesk` (`600, 700`) en `--font-brand`.
   - Agregar peso `700` a `Manrope` (`400, 500, 600, 700`).
   - Normalizar las 20 ocurrencias de `font-extrabold` / `800` a `font-bold` (`700`) para evitar faux-bold con Space Grotesk.
3. **Actualización de primitivas existentes (`frontend/src/components/ui/`):**
   - `button.tsx`: `primary` cerámica sólida + texto/icono obsidiana + pressed `#CBC9C3`; `secondary` grafito; `destructive` rojo semántico tenue con borde de error; tamaños `sm` 44 / `md` 48 / `lg` 56 / `xl` 64; iconos `18–22px`; `active:scale-[0.98]`. Auditar llamadas existentes para prevenir contrastes rotos por overrides locales.
   - `input.tsx`: `52px` alto, `16px` (`text-base`), foco térmico sin halo.
   - `password-input.tsx`: elevar toggle a `size-11` (`44px`).
   - `alert.tsx`: verificar contraste y refuerzo visual no dependiente solo del color.
4. **Creación de nuevas primitivas compartidas (solo capa visual, sin lógica de dominio):**
   - `CoachEyes` (`frontend/src/components/ui/coach-eyes.tsx`): dos círculos cerámicos (separación ~28%), 9 expresiones morfeables, separación emoción vs estado operativo, capas de gestos/parpadeo, pausa offscreen/background, soporte `prefers-reduced-motion`, escalas `hero`/`compact`/`nav`. *(Sin retirar todavía `LiveCoachFace` de Training hasta Fase 04, o dejándolo listo para adopción).*
   - Primitivas reutilizables de base: `Chip`, `SegmentedControl`, `BottomSheet` (`24px` radio), `Skeleton` (pulso sutil), `VoiceMicButton` (`44/56/76px`) y `AudioWaveform` (barras ligadas a señal numérica real, sin simulación falsa).
5. **Sincronización de sidecar:**
   - Actualizar `.impeccable/design.json` para reflejar los nuevos tokens y primitivas de Fase 01.
6. **Validación de cierre de Fase 01:**
   - `npm run check:full` en `frontend/` (lint + typecheck + build de las 33 rutas).
   - Inspección visual en navegador real (390×667, 390×844, desktop, reduced motion) verificando que las pantallas actuales no sufren regresiones de contraste ni overflow tras el cambio de tokens y `Button`.

---

## 9. Inventario preliminar para Fase 02 — Coach Home & AppShell (solo lectura)

Inspección preliminar realizada al cierre de Fase 01.C sin modificar ninguno de estos archivos ni adelantar diseño definitivo:

### Archivos clave a considerar en Fase 02
- **Layout y navegación:** `frontend/src/app/(app)/layout.tsx`, `frontend/src/components/layout/app-shell.tsx`, `frontend/src/components/layout/bottom-nav-icons.tsx` (a retirar al pasar a 3 destinos con Lucide + `CoachEyes`), `frontend/src/components/layout/main-page-header.tsx`.
- **Rutas y redirecciones:** `frontend/src/app/page.tsx`, `frontend/src/app/(app)/home/page.tsx`, `frontend/src/app/(app)/coach/page.tsx`, `frontend/src/features/training-profile/gate/training-profile-gate.tsx`, `frontend/src/features/training-profile/gate/training-profile-navigation.ts` (y restantes referencias a `"/home"` listadas en sección 3.5).
- **Cuenta y sesión autenticada:** `frontend/src/features/auth/context/authenticated-user-context.tsx`, `frontend/src/features/auth/actions/get-current-user.action.ts`, `frontend/src/features/auth/actions/logout.action.ts`.
- **Home, rutinas y recuperación de sesión activa:** `frontend/src/features/home/actions/get-home-state.action.ts`, `frontend/src/features/home/components/home-content.tsx`, `frontend/src/features/training/components/active-session-recovery-dialog.tsx`, `frontend/src/features/training/active-session-time.ts`, `frontend/src/features/training/actions/training.actions.ts`, `frontend/src/features/routines/actions/get-routine-detail.action.ts`.
- **Coach Hub y acciones reales existentes:** `frontend/src/features/coach/components/coach-hub-content.tsx` y las 14 acciones de `frontend/src/features/coach/actions/` (Progress Coach, Routine Planner, Adaptive Training, Live Coach V1, Post-Session Coach).

### Capacidades disponibles hoy vs. pendientes funcionales
- **Disponibles hoy sin cambios de backend:** autenticación y menú de cuenta en header, `getHomeStateAction` (sesión activa con ejercicio/serie/horaInicio, sin rutinas, rutinas disponibles), recuperación/cancelación de sesión activa, inicio de sesión desde rutina/día, enlaces a Progress Coach (`/coach/progress`), Routine Planner (`/coach/routines`), Adaptive Training (`/routines`) y biblioteca de primitivas Fase 01 (`CoachEyes`, `Button`, `Input`, `PasswordInput`, `FormField`, `Chip`, `SegmentedControl`, `BottomSheet`, `Skeleton`, `Spinner`, `Alert`, `VoiceMicButton`, `AudioWaveform`).
- **Requieren desarrollo funcional adicional (no inventar en Fase 02):** orquestador conversacional global multi-módulo (`DEP-01`), historial persistente de conversaciones (`DEP-02`), endpoints de voz STT/TTS fuera de sesión activa (`DEP-03`), persistencia global del temporizador de descanso fuera de `/training` (`DEP-04`), suscripción/pagos (`DEP-08`), Production Readiness y definición final de rutas/redirects de `/home` (`Decisión pendiente #1`).
