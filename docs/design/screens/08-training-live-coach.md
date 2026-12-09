# Pantalla 08 — Training, Rest Experience, Live Coach & ActiveSessionBar (`Fase 04`)

**Estado:** **Fase 04 completada y validada (`04.0`–`04.5`, rama `feat/training-live-coach`)** — todas las superficies aprobadas visualmente por el responsable del producto (`04.1` Training Console V3 + Mode Selection, `04.2` Rest Experience Variante C + `ActiveSessionBar` contextual, `04.3` Live Coach V3, `04.4` Training Completion + Post-Session Coach V3, `04.5` Integration & QA).
**Fuentes canónicas:** [`DESIGN.md`](../../../DESIGN.md), [`PRODUCT.md`](../../../PRODUCT.md), [`docs/design-system.md`](../../design-system.md), [`docs/design-migration.md`](../../design-migration.md).  
**Referencias visuales oficiales (`docs/design/references/04-training/`):**
- `04.1` Training Console: [`01-training-console.png`](../references/04-training/01-training-console.png)
- `04.2` Rest Experience: [`02-rest-timer.png`](../references/04-training/02-rest-timer.png)
- `04.3` Live Coach: [`03-live-coach.png`](../references/04-training/03-live-coach.png)
- `04.4` Training Completion: [`04-training-completion.png`](../references/04-training/04-training-completion.png)
- `04.4` Post-Session Coach V3: [`05-post-session-coach.png`](../references/04-training/05-post-session-coach.png)
- `04.1` Training Mode Selection: [`06-training-mode-selection.png`](../references/04-training/06-training-mode-selection.png)
**Principios rectores:** Acero Térmico (`Obsidiana #101113`, `Grafito #202226`, `Cerámica #F3F1EB`, `Térmico #FF8055`, `Titanio #82AFC5`), Coach First, Voice First (no Voice Only), Menos celular / Más entrenamiento, separación estricta entre **Live Coach** (sesión activa) y **Global Coach** (conversación multi-módulo).

---

## 1. Diagnóstico técnico del estado actual

Auditoría directa sobre `frontend/src/features/training/` y `frontend/src/components/layout/app-shell.tsx`:

| Área | Implementación actual | Reutilizable sin cambios de contrato | Brechas frente al diseño aprobado |
|---|---|---|---|
| **Training Console** | `ActiveTrainingContent` (464 L), `GuidedTrainingView` (500 L), `FreeTrainingView` (342 L), `TrainingProgressRail` | `training.actions.ts`, `training.service.ts`, `training.types.ts`, `training-position.ts`, `active-session-time.ts`, `ExerciseMovementDemo` (Demo V2 lazy), validación `0–1000 kg` / `1–200 reps` / `RIR 0–5 | null` | Lenguaje visual divergente entre guiado (campos grandes + botones RIR) y libre (tabla densa 5 cols con `<input>` RIR); clases legacy `.training-*`; `<dialog>` nativos en vez de `BottomSheet`; `TrainingSessionExercise` no trae historial de sesiones previas (solo series completadas de la sesión actual). |
| **Rest Experience** | `guidedRest` en estado local de `ActiveTrainingContent` + `RestView` en `GuidedTrainingView` | Lógica de validación contra `getFirstMissingTarget` y ajuste `±15 s` | Usa `setInterval` decrementando `remaining - 1` (deriva en segundo plano y se pierde al navegar o recargar); solo existe en modo guiado; sin anillo circular Variante C; sin pausa, reanudación ni reinicio. |
| **Live Coach** | `LiveCoachPrototype` (1,461 L) + `LiveCoachFace` (legacy CSS 14 KB) + `LiveAdaptationPreviewContent` | Todas las 5 Server Actions (`/api/coach/live/*`), `/api/coach/live/speech`, 8 `LiveCoachPendingAction` con confirmación single-use/stale/expiry, `LiveCoachClientAction`, `LiveCoachProactiveSuggestion`, `BestSetCriterion`, `entrenate.live_coach.voice_enabled:${userId}` (`DEP-05`) | Anclado en header superior como `<dialog>` modal; usa `LiveCoachFace` legacy en vez de `CoachEyes` + `VoiceMicButton` + `AudioWaveform`; carece de `AnalyserNode` para onda real; sin dock inferior adaptativo ni modo inmersivo con contexto de sesión/descanso. |
| **ActiveSessionBar** | No existe aún | `AppShell` (`AppShellBottomSlot`, `ResizeObserver`, `shouldShowBottomNav`), `getActiveTrainingSessionAction` | Falta contexto compartido de sesión/descanso en `AppShell` con persistencia por timestamp en `sessionStorage` (`DEP-04`) y barra compacta sobre Bottom Nav. |
| **Training Completion** | Estado `!target` en `GuidedTrainingView` + `<dialog>` en `ActiveTrainingContent` → `router.replace("/history/[id]")` | `completeTrainingSessionAction`, `cancelTrainingSessionAction`, `Post-Session Coach V2.1` en `/history/[id]` | Revisión de sesión completa/parcial en `<dialog>` básico sin resumen estructurado en `BottomSheet`; debe limpiar contexto compartido y `sessionStorage` únicamente tras éxito acreditado. |

---

## 2. Arquitectura visual y funcional aprobada

### 2.1 Training Console (`04.1` — V3 · Performance First, alineada a `01-training-console.png`)
- **Encabezado minimalista y progreso segmentado:** `ChevronDown` izquierdo, tiempo transcurrido real (`MM:SS` / `H:MM:SS`) centrado y menú `...` derecho; inmediatamente debajo, barra segmentada de `2 px` por ejercicio.
- **Bloque del ejercicio directo sobre Obsidiana:** eyebrow `01 / 04 EJERCICIOS`, título en `Space Grotesk` (`24 px / 700`), serie actual en **naranja térmico** (`Serie 2 de 3`) a la izquierda y objetivo compacto (`8–12 reps · RIR 1–2`) a la derecha, cerrado por una línea hairline sutil.
- **Carga y Repeticiones sin tarjetas envolventes (Guiado y Libre):**
  - **Carga** como métrica principal (`Space Grotesk`, ~`96 px` orientativos en móvil estándar / adaptado responsive en `320 px`) y **Repeticiones** como secundaria (~`76 px`), directamente sobre Obsidiana con edición directa y botones circulares **`48×48 px` (`−`/`+`)** debajo de cada unidad (`kg` / `reps`).
  - **Referencia discreta en una línea centrada:** distingue explícitamente rendimiento de la sesión actual (`En esta sesión: ...`) del historial previo (accesible bajo demanda en `Historial`), o muestra `Descanso objetivo` cuando aún no hay series previas en la sesión.
- **Selector RIR horizontal sin preselección:** `¿Cuántas más podías hacer?` centrado, 6 botones `0`–`5` sin preselección automática y leyenda `RIR · Opcional` desplegable para ayuda.
- **CTA Cerámico `Registrar serie N`** + fila centrada discreta de acciones secundarias (**`Historial`**, **`Técnica`**, **`Indicaciones`** y en Carga libre **`Series (N)`** con edición inline).
- **Dock inferior Grafito de Live Coach:** cápsula Grafito (`rounded-[20px] bg-surface`) con `CoachEyes`, `Coach` / `Tocá para hablar` y botón circular Cerámico de micrófono, visible en `390×844` sin scroll y preservando el motor actual intacto hasta `04.3`.
- **Protección de cambios sin guardar (`isDirty`):** confirmación en `BottomSheet` antes de salir o cambiar de modo si hay datos sin guardar.

### 2.2 Rest Experience — Temporizador Variante C (`04.2`)
- **Diseño dominante:** anillo circular SVG (**Variante C**) centrado sobre Obsidiana con trazo base Grafito (`--surface-elevated`), arco de progreso en **Térmico** (`#FF8055`) / **Cerámica** y cifra central en `Space Grotesk` tabular (`MM:SS`, `48–64 px`). En `prefers-reduced-motion`, el anillo actualiza sin transiciones suaves ni pulsos.
- **Disparo automático controlado:** inicia automáticamente tras el registro exitoso de una serie (`upsertTrainingSetAction` → `success`) **salvo** cuando no quedan series objetivo pendientes (sesión lista para finalizar). En carga libre puede iniciarse de forma consistente tras guardar una serie o invocarse sin bloquear la edición libre.
- **Controles obligatorios (`>= 48 px`):**
  - `−15 s` y `+15 s` (con feedback discreto no intrusivo).
  - **Pausar / Reanudar** (congela `pausedRemainingSeconds` y recalcula `endsAtMs` al reanudar).
  - **Reiniciar** (vuelve a `totalSeconds` del ejercicio fuente).
  - **Terminar descanso** (mientras `remaining > 0`) / **Continuar** (CTA primario Cerámica cuando llega a `00:00`).
- **Llegada a cero (`00:00`):** permanece esperando explícitamente al usuario (`DESCANSO TERMINADO` + botón `Continuar`); **nunca** avanza automáticamente de serie/ejercicio.
- **Avisos discretos:** señal visual (cambio de estado a Cerámica/Éxito) y aviso discreto opcional sin interrumpir jamás la reproducción de audio TTS de Live Coach ni competir con el foco del teclado.

### 2.3 ActiveSessionBar & Persistencia de Temporizador — Resolución de `DEP-04` (`04.2`)
- **Resolución formal de `DEP-04`:**
  - Se introduce un contexto cliente `ActiveTrainingSessionProvider` montado en `AppShell` (`frontend/src/features/training/context/active-training-session-context.tsx`).
  - **Fuente de tiempo por timestamps (cero deriva por `setInterval`):**
    - Estado persistido en `sessionStorage` bajo clave acotada por cuenta y sesión: `entrenate.training_rest.v1:${userId}:${sessionId}`.
    - Campos mínimos: `version: 1`, `userId`, `sessionId`, `sourceExerciseSessionId`, `targetExerciseSessionId`, `targetSetNumber`, `totalSeconds`, `startedAtMs`, `endsAtMs`, `pausedRemainingSeconds`, `status` (`"running" | "paused" | "completed"`).
    - El tiempo restante siempre se deriva de `Math.max(0, Math.ceil((endsAtMs - Date.now()) / 1000))` cuando `status === "running"`, con refresco de UI cada `250–500 ms` + listener `visibilitychange`.
  - **Recuperación:** sobrevive navegación entre pestañas internas (`/home`, `/routines`, `/progress`, `/exercises`, `/profile`) y recarga de la **misma pestaña** del navegador; si el `sessionId` guardado no coincide con la sesión activa del backend (o al cerrar sesión), se descarta de inmediato.
  - **Sincronización con Live Coach:** `LiveCoachClientAction` (`StartRestTimer` / `StopRestTimer`) y `clientSnapshot.restTimer` consumen este mismo contexto compartido.
- **Reglas de `ActiveSessionBar`:**
  - Barra compacta (`min-h-14`, superficie Grafito elevada + borde superior sutil + indicador térmico activo) montada en `AppShell` inmediatamente encima de la navegación principal (`Bottom Nav` en móvil; fija en parte inferior del contenido en desktop).
  - Muestra: nombre del ejercicio / estado de sesión (`Serie X/Y` o `Lista para finalizar`) + cuenta regresiva viva del descanso (si está corriendo o pausado) + acción directa **`Retomar`** → `/training`.
  - **Prohibiciones estrictas:**
    - **Nunca** se muestra sobre superficies inmersivas (`!shouldShowBottomNav(pathname)`: `/training`, `/coach/c/*`, `/coach/voice`, `/coach/history`, `/coach/new`, `/history/[id]`, `/routines/*/exercises`) ni sobre Coach Home (`/home`, donde la tarjeta principal ya ofrece `Retomar entrenamiento` e integra el tiempo restante de descanso para evitar acciones duplicadas).
    - **Nunca** incluye acciones destructivas (sin botones de cancelar ni finalizar sesión desde la barra).
    - En superficies sin acceso directo a la sesión (`/progress`, `/history`, `/profile`, `/routines`, `/exercises`), `ActiveSessionBar` se apila sobre la navegación inferior medida por el mismo `ResizeObserver` de `bottomChromeRef`.

### 2.4 Live Coach (`04.3`)
- **Separación operativa estricta:** Live Coach conserva exclusivamente sus propios endpoints (`/api/coach/live/*`, `/api/coach/live/speech`), acciones y tipos (`live-coach.types.ts`); **no** comparte hilos, estado ni endpoints con Global Coach (`/api/coach/global/*`).
- **Dock inferior compacto y adaptativo:**
  - Reemplaza el disparador modal del header superior dentro de `/training`.
  - Muestra `CoachEyes` compacto (`36–44 px`), estado breve (o sugerencia proactiva selectiva si existe), control `VoiceMicButton` (`44–48 px`) y acceso táctil para expandir al **modo inmersivo** o escribir texto (Voice First, nunca Voice Only).
  - Se adapta al teclado virtual y al estado de descanso sin ocultar el botón principal de registro de serie.
- **Modo inmersivo opcional:**
  - Superficie dedicada (sheet/overlay de pantalla completa sobre Obsidiana) que mantiene visible en la cabecera compacta el **contexto de sesión** (ejercicio/serie actual) y el **descanso en curso** (mini indicador sincronizado con el temporizador compartido).
  - Usa `CoachEyes` (`96–112 px`), `VoiceMicButton` (`64–76 px`) y `AudioWaveform` conectado a señal de audio real vía `AnalyserNode` (`AudioContext` + `MediaStream`, con degradación limpia si no disponible y respeto a `prefers-reduced-motion`).
- **Confirmaciones, proactividad y preferencias (`DEP-05`):**
  - Preserva íntegramente las 8 `LiveCoachPendingAction` con confirmación explícita single-use, preview `LiveAdaptationPreviewContent`, manejo de `409`/expiración y `BestSetCriterion`.
  - Proactividad selectiva (`RepeatedUnderperformance`, `ExcessiveEffort`, `SessionTimeDrift`, `LongRest`) mostrada de forma sobria y descartable en el dock sin interrumpir la carga de datos.
  - **`DEP-05` acotada:** conserva el toggle booleano existente por usuario (`entrenate.live_coach.voice_enabled:${userId}`) y `prefers-reduced-motion` del sistema; no se agregan selectores ampliados (`Conversacional`/`Equilibrado`/`Silencioso`) ni háptica sin aprobación adicional.
- **Retiro legacy:** retirar `live-coach-face.tsx` y `live-coach-face.module.css` únicamente tras verificar 0 referencias al cerrar `04.3`.

### 2.5 Training Completion & Post-Session Coach V3 (`04.4`, alineado a `04-training-completion.png` y `05-post-session-coach.png`)
- **Estado listo para finalizar (`TrainingCompletionView`):** indicador circular de éxito, eyebrow `SESIÓN LISTA`, título centrado, métricas `Ejercicios` / `Series` directamente sobre Obsidiana sin tarjetas, `CoachEyes` con mensaje fundamentado en el estado real, CTA Cerámico `Finalizar entrenamiento`, acción secundaria `Revisar series registradas` y dock persistente, **sin cierre automático**.
- **Revisión y confirmación en `BottomSheet`:**
  - Tanto la finalización completa como la **finalización parcial** o **sin series registradas** muestran un `BottomSheet` de revisión con resumen real (`Ejercicios`, `Series registradas`) y aviso explícito cuando quedan series pendientes o ejercicios omitidos.
  - La cancelación destructiva mantiene confirmación explícita separada en `BottomSheet` (`variant="destructive"`).
- **Limpieza acreditada y separación de responsabilidades:**
  - El estado activo local, `ActiveSessionBar` y la clave `sessionStorage` del temporizador se limpian **únicamente** después de recibir `status === "success"` de `completeTrainingSessionAction` o `cancelTrainingSessionAction`.
  - **Separación persistencia deportiva vs devolución:** `completeTrainingSessionAction` persiste el cierre de la sesión deportiva y redirige a `/history/${sessionId}`, donde **Post-Session Coach V3** presenta la devolución sobre los contratos existentes (`/api/coach/post-session/*`) con encabezado minimalista (`← · Resumen · ...`), `CoachEyes` protagonista + `ENTRENAMIENTO GUARDADO`, métricas sin tarjetas (`Duración`, `Ejercicios`, `Series`), sección «Mi devolución» sin conclusiones duplicadas, bloque «Hablemos de tu entrenamiento» con preguntas sugeridas y acceso a «Más preguntas», secciones de «Detalle del entrenamiento» colapsadas por defecto y CTA Cerámico «Volver a Coach».

---

## 3. Estados, responsive y accesibilidad

- **Estados obligatorios:** `loading` (skeleton/spinner sobre Obsidiana), `empty` (sin sesión activa + CTA a `/routines`), `error` (con `Reintentar`), `unauthenticated` (limpia sesión y redirige a `/login`), `conflict`/`not-found` (resincronización segura), `isDirty` (guardia de salida), `pending` (bloqueo anti doble envío en registro, finalización, cancelación y confirmaciones Live Coach), `audio_blocked` / error de micrófono (alternativa textual siempre visible).
- **Responsive:** validado en `320×568`, `360×640`, `390×667`, `390×844` (con teclado virtual y safe areas `env(safe-area-inset-bottom)`), `768×1024` y `1440×900` con `0` overflow horizontal.
- **Accesibilidad:** targets `>= 44×44 px` (`>= 48 px` en acciones de entrenamiento y temporizador), `role="timer"` + `aria-live="polite"` no ruidoso, contraste WCAG AA sobre Obsidiana/Grafito/Cerámica, foco térmico `2 px` y soporte completo de `prefers-reduced-motion`.

---

## 4. Brechas y dependencias deportivas / técnicas a vigilar

1. **Historial de sesiones previas del ejercicio bajo demanda:** `TrainingSessionExercise` solo incluye series de la sesión actual; para mostrar historial previo bajo demanda en `04.1` sin inventar endpoints, se debe reutilizar el endpoint de progreso/historial existente (o degradar limpiamente a "Sin registros previos" cuando no haya exposiciones).
2. **Deudas deportivas transversales (fuera de alcance de Fase 04, no modificar motores):**
   - `Adaptive Training`: estimaciones de duración (`original ≈ adaptada`), incompatibilidades de equipamiento y `workingExercises.Count == 0` (mitigado en Global Coach; en Live Coach `Apply*Adaptation` sigue dependiendo del motor existente).
   - `Post-Session Coach`: reglas internas de métricas/esfuerzo pendientes de unificación de motor (la UI V2.1 ya separa cumplimiento, esfuerzo y datos insuficientes).
3. **`DEP-05` acotada:** preferencias de voz quedan limitadas al toggle booleano existente por usuario.
4. **Limpieza CSS legacy:** `.training-*` en `frontend/src/app/globals.css` se migrará progresivamente a tokens semánticos durante `04.1`–`04.4` y se retirará cuando alcance `0` usos.

---

## 5. Subfases de implementación (`04.1` – `04.5`) y criterios de aceptación

| Subfase | Alcance concreto | Criterios de aceptación |
|---|---|---|
| **04.1 — Training Console** | Rediseño visual Acero Térmico de `ActiveTrainingContent`, `GuidedTrainingView`, `FreeTrainingView` y `TrainingProgressRail`; formulario unificado de peso/reps/RIR (sin preselección de RIR, valores anteriores editables, controles grandes `>= 48 px`), historial bajo demanda y Demo V2 en `BottomSheet`, guardia `isDirty` en `BottomSheet`. | Lenguaje visual unificado guiado/libre; 0 cambios de contratos API; `check:screen` + tests unitarios de estado/validación; `0` overflow en `320–1440 px`. |
| **04.2 — Rest Experience + ActiveSessionBar** | Temporizador circular **Variante C** (pausa, reanudación, reinicio, `±15 s`, espera explícita en `00:00`, sin auto-avance, avisos discretos), `ActiveTrainingSessionProvider` por timestamps + `sessionStorage` por `userId`/`sessionId` (resuelve `DEP-04`) y `ActiveSessionBar` en `AppShell` (sin superposición inmersiva ni acciones destructivas). | Recuperación tras navegación y recarga de misma pestaña; 0 deriva en segundo plano; `ActiveSessionBar` ausente en rutas inmersivas y limpia al cerrar sesión; tests unitarios de lógica de timestamps/storage + `check:screen`. |
| **04.3 — Live Coach** | Desacople visual de `LiveCoachPrototype` en dock inferior compacto adaptativo + modo inmersivo opcional con contexto de sesión/descanso; adopción de `CoachEyes`, `VoiceMicButton`, `AudioWaveform` con `AnalyserNode` real; retiro de `LiveCoachFace`; preservación intacta de las 8 confirmaciones single-use, stale checks, proactividad y `DEP-05` acotada. | 0 cambios en `/api/coach/live/*` ni cruce con Global Coach; alternativa textual siempre operativa; onda ligada a audio real; 0 referencias a `LiveCoachFace`; `check:screen`. |
| **04.4 — Training Completion** | Estado `Entrenamiento listo` sin cierre automático, `BottomSheet` de revisión para sesión completa o parcial y cancelación separada, limpieza de `ActiveSessionBar`/`sessionStorage` solo tras `success` acreditado y transición limpia a Post-Session Coach V2.1 (`/history/[id]`). | Cero cierre automático; persistencia deportiva desacoplada de devolución; limpieza únicamente tras confirmación exitosa; `check:screen`. |
| **04.5 — Integration & QA** | Validación integral E2E (sesión guiada/libre, registro, descanso Variante C, navegación + `ActiveSessionBar` + recarga, Live Coach dock/inmersivo/STT/TTS/confirmaciones, cierre completo/parcial → Post-Session Coach V2.1), auditoría responsive/a11y/`prefers-reduced-motion` y cierre de Fase 04. | `check:full`, QA automatizado en navegador sobre todos los flujos, `0` regresiones backend/frontend y documentación sincronizada. |
