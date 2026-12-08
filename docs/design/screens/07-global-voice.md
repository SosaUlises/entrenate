# Screen 07 — Global Coach · Global Voice V1 (Especificación de diseño e integración)

**Estado:** **Cerrada y aprobada visual y funcionalmente (`03.D.3`; `NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED=false` y `GlobalCoachVoice:Enabled=false` por defecto en configuración versionada).**
- Rutas implementadas: `/coach/voice` y `/coach/c/[conversationId]/voice` (inmersivas sin Bottom Nav bajo sección `coach`, protegidas por `TrainingProfileGate`).
- Componentes implementados: `GlobalVoiceView`, `GlobalVoiceComposerLink` (integrado en `ConversationComposer.trailingSlot` en Home, conversación existente y nueva conversación cuando el input está vacío y el flag de voz está activo) y mapeador puro `getGlobalVoiceVisualPresentation` (`global-coach-voice-ui.ts`).
**Identidad:** Acero Térmico / Inteligencia en movimiento (`DESIGN.md`, `docs/design-system.md`).

---

## 1. Decisión de rutas y navegación

- **Rutas seleccionadas:**
  - `/coach/voice` — entrada desde Coach Home o nueva conversación (creación diferida: **no** persiste `ConversationId` hasta enviar el primer mensaje válido).
  - `/coach/c/[conversationId]/voice` — entrada desde una conversación global existente (continúa exactamente el mismo `ConversationId`).
- **Alternativa descartada:** overlay modal sin ruta propia, descartado porque complica navegación atrás/adelante, recarga segura, validación de `conversationId` y liberación determinística de `MediaStream`/`AudioContext`.
- **Reglas de privacidad y navegación:** nunca colocar audio ni transcripciones en query params; ambas rutas son inmersivas (sin Bottom Nav, sección `"coach"`, protegidas por `TrainingProfileGate` y por `NEXT_PUBLIC_GLOBAL_COACH_ENABLED && NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED`).

---

## 2. Acceso desde `ConversationComposer`

- **Composer vacío** (`value.trim().length === 0`) y Global Voice habilitado/compatible: muestra icono de micrófono (`44×44 px`, `aria-label="Hablar con Coach"`) en `trailingSlot`, manteniendo altura compacta (`50–54 px`) y geometría cápsula aprobada.
- **Composer con texto:** muestra el botón de envío habitual (`ArrowUp`) sin competir con el micrófono.
- **Borradores:** si el usuario tiene un borrador no enviado y decide ir a voz (o volver de voz a texto), el borrador se conserva aislado por `(userScope, conversationKey)` y nunca se mezcla con la transcripción.

---

## 3. Composición de la pantalla inmersiva

- **Header discreto:** botón volver/cerrar (`44×44 px`, libera recursos multimedia y regresa a la conversación o a `/home`), etiqueta contextual «Coach» y acción rápida a teclado («Escribir») que navega a `/coach/c/[conversationId]` (o `/coach/new` si aún no hay hilo).
- **Centro protagonista:** `CoachEyes` (escala hero/medium) directamente sobre Obsidiana + `AudioWaveform` debajo (alimentada exclusivamente por energía real del micrófono durante `Recording` o salida real durante `Speaking`; oculta o en reposo sin energía falsa en el resto de los estados).
- **Área de contenido conversacional:**
  - **Respuestas breves** (`<= 220` caracteres, párrafo único, sin bloque estructurado/aclaración/propuesta): composición centrada verticalmente (`my-auto`), `CoachEyes` a `108 px` (`100 px` en alturas compactas), omisión del encabezado redundante «Listo para seguir», frase del usuario discreta, respuesta del Coach protagónica y botón «Escuchar de nuevo» junto a la respuesta cuando `canReplayAudio`.
  - **Respuestas extensas o estructuradas:** alineación superior con scroll interno fluido (`h-[100dvh] overflow-hidden` en el shell + `min-h-0 flex-1 overflow-y-auto` en `<main>`) para mantener el dock inferior fijo sin recortes sobre métricas, aclaraciones o CTA de Proposal Experience («Revisar rutina →» / «Revisar adaptación →»).
  - **Aclaraciones pendientes:** la etiqueta del dock inferior cambia a «Tocá para responder».
- **Zona de controles inferiores:**
  - `VoiceMicButton` (`size="immersive"`, `76 px`) centrado como acción principal:
    - En `Idle` / `ResponseReady`: inicia grabación explícita (nunca auto-graba al entrar).
    - En `Recording`: finaliza y **envía** (flujo principal), acompañado a los costados por dos controles explícitos y separados (`>= 44 px`): **Cancelar** (`X`, descarta grabación) y **Revisar** (`Pencil` / «Revisar texto», revisión opcional aprobada en V1 que pasa a `TranscriptReview` sin enviar). Si se alcanza automáticamente el límite de grabación (`30 s`), finaliza la captura y presenta obligatoriamente la transcripción en `TranscriptReview` antes de enviar.
    - En `Speaking` / `PreparingSpeech`: detiene la reproducción sin afectar el turno persistido.
  - En `TranscriptReview`: muestra campo editable con contador (máx. 500 chars), CTA cerámico **Enviar** y acción secundaria **Descartar**.

---

## 4. Correspondencia `CoachEyes` y `AudioWaveform`

| Estado | `CoachEyes` (`expression` / `operationalState`) | `AudioWaveform` (`variant`) |
|---|---|---|
| `Idle` / `ResponseReady` / `Interrupted` | `neutral` / `available` | Oculta (`hideWhenIdle`) |
| `RequestingPermission` | `attention` / `available` | Oculta |
| `Recording` | `attention` / `listening` | `listening` (nivel real `AnalyserNode` del micrófono) |
| `Transcribing` / `SendingTurn` | `concentration` / `processing` | Oculta (estado textual sobrio) |
| `TranscriptReview` | `neutral` / `available` | Oculta |
| `PreparingSpeech` / `Speaking` | `neutral` / `responding` | `responding` (nivel real de salida si viable; si no, indicador discreto sin onda falsa) |
| `Error` / `RecoveringTurn` | `concern` / `available` | Oculta |

> **Regla semántica:** generar una propuesta deportiva **no** muestra expresión de celebración ni éxito deportivo; la confirmación sigue ocurriendo en Proposal Experience.

---

## 5. Aclaraciones y Propuestas deportivas

- **Aclaraciones:** el usuario puede responder hablando (nuevo turno sobre el mismo `ConversationId`), tocando un chip autorizado o pasando a teclado.
- **Propuestas:** se muestra la respuesta textual + tarjeta estructurada con acceso a `/coach/c/[conversationId]/proposals/[proposalId]`. **Prohibido confirmar o cancelar propuestas mediante voz.**
