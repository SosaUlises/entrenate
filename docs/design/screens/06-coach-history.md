# Screen 06 — Global Coach · Conversation History V1

**Rutas implementadas:** `/coach/history` y `/coach/new` (inmersivas bajo `(app)` con `TrainingProfileGate`, sin Bottom Nav y respetando `NEXT_PUBLIC_GLOBAL_COACH_ENABLED`).

## 1. Accesos

- **Coach Home (`/home`):** botón `History` (`44×44 px`, `aria-label="Conversaciones anteriores"`) a la derecha del header junto al menú de cuenta (wordmark a la izquierda; solo visible con `NEXT_PUBLIC_GLOBAL_COACH_ENABLED=true`). Enlaza a `/coach/history?from=%2Fhome`.
- **Global Conversation (`/coach/c/[conversationId]`):** botón `History` (`44×44 px`) en el slot derecho de `ConversationHeader`, preservando el centrado real de `CoachEyes` + «Coach». No se agrega a conversaciones especializadas fuera de Global Coach. Enlaza a `/coach/history?from=/coach/c/{id}&active={id}` (rutas de retorno estrictamente validadas con allowlist `isAllowedHistoryReturnRoute`).

## 2. Estructura visual (Acero Térmico / Inteligencia en movimiento)

- **Header:** botón volver (`44×44 px`) + título «Conversaciones» (`Space Grotesk`).
- **CTA principal:** botón cerámico ancho completo (`min-h-[50px]`) **Nueva conversación** → `/coach/new`.
- **Agrupación temporal local (`es-AR`):** estrictamente **Hoy** y **Anteriores**, calculados con la fecha calendario local del navegador (nunca fecha UTC).
- **Filas abiertas:** separadores discretos (`border-border/60`), icono `MessageSquare`, título en texto plano (`firstUserMessage`, máx. 2 líneas, fallback «Nueva conversación», nunca `activeIntent` ni HTML/Markdown), horario/fecha local (`HH:mm` hoy, `d MMM` año actual, `d MMM yyyy` años previos), realce neutral discreto si coincide con `activeConversationId`, y botón independiente `Trash2` (`44×44 px`).
- **Paginación explícita:** botón neutral **Cargar más conversaciones** cuando `hasMore === true` (deduplicación por `conversationId`).
- **Retención:** pie discreto: *«Tus conversaciones se conservan durante 90 días de inactividad, salvo operaciones pendientes de resolución.»*

## 3. Nueva conversación (`/coach/new`) — Creación diferida

- Renderiza `ConversationShell mode="page"`, `ConversationHeader` (con acceso a historial), `CoachEyes`, *«¿En qué te ayudo?»*, *«Contame qué necesitás para tu entrenamiento»* y `ConversationComposer`.
- Reutiliza `useGlobalCoachStarter`: no crea ningún hilo vacío al abrir y salir; persiste la conversación únicamente al enviar el primer mensaje válido y redirige a `/coach/c/[conversationId]`. Aislamiento total de estado conversacional respecto de otros hilos, compartiendo únicamente el contexto deportivo actualizado del usuario.

## 4. Recuperación, propuestas históricas y aclaraciones

- Al abrir una fila se navega a `/coach/c/[conversationId]` y se recuperan los turnos paginados (`beforeSequence`) con hidratación viva de propuestas (`RefreshProposalSummaryAsync`), preservando Structured Responses, Proposal Experience y Unsupported Routine Constraints Guard.
- Los chips de aclaraciones históricas permanecen no interactivos; la paginación **Cargar mensajes anteriores** preserva el orden cronológico, deduplica turnos y evita saltos abruptos de scroll.

## 5. Eliminación explícita y estados bloqueados

- La papelera nunca elimina directamente: abre `BottomSheet` compartido con título *«¿Eliminar esta conversación?»*, explicación explícita de preservación de rutinas y entrenamientos, *«Esta acción no se puede deshacer»* y botones *«Eliminar conversación»* (destructivo) / *«Conservar conversación»* (neutral).
- Llama exclusivamente a `DELETE /api/coach/global/conversations/{conversationId}`. Ante `409 Conflict` (`Confirmando` o `ResultadoIncierto`), conserva la fila visible, informa *«Todavía estamos verificando el resultado de una propuesta de esta conversación. Podrás eliminarla cuando se resuelva.»* y ofrece acceso directo *«Abrir conversación»*.
- Ante pérdida de respuesta de red durante la eliminación, verifica autoritativamente por `conversationId` mediante `GET /api/coach/global/conversations/{id}/turns?pageSize=1` (`404` confirma eliminación; `200` confirma que sigue existiendo) antes de reportar éxito o error, evitando falsos positivos para conversaciones fuera de la primera página.

## 6. Limitaciones conocidas aceptadas para V1 (pendientes de Integration QA `03.C.6`)

- Sin búsqueda avanzada, carpetas, favoritos, edición de títulos, títulos generados por IA, eliminación masiva, exportación ni sidebar desktop.
- Los borradores locales no enviados del `ConversationComposer` no se transfieren entre conversaciones ni se persisten en almacenamiento permanente al cambiar de pantalla.
- La resolución definitiva de propuestas que permanezcan indefinidamente en `ResultadoIncierto` y la validación en dispositivos físicos quedan registradas como pendientes de Integration QA / Production Readiness.
