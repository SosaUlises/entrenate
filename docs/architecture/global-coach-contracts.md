# Entrenate — Global Coach Backend Contracts (Referencia para Fase 03.C)

> **Estado:** Backend validado en entorno de desarrollo y listo para integración frontend (`03.C — Coach Home Integration`). No implica preparación operativa de producción (ver `docs/PROJECT-STATUS.md`).

Todos los endpoints están bajo `/api/coach/global/conversations`, requieren JWT (`Authorization: Bearer <token>`), validan ownership vía `ICurrentUserService` y devuelven timestamps UTC ISO-8601 (`Z`).

---

## 1. Endpoints y límites

| Método y ruta | Rate limit (por usuario, memoria local por instancia) | Códigos HTTP | Descripción |
|---|---|---|---|
| `POST /api/coach/global/conversations` | `coach-global-management` (`60` / `5 min`) | `201`, `401`, `429` | Crea una conversación nueva. |
| `GET /api/coach/global/conversations?limit=20&cursor=&paged=false` | `coach-global-management` (`60` / `5 min`) | `200`, `400`, `401`, `429` | Lista conversaciones recientes del usuario ordenadas por `lastActivityAtUtc DESC, conversationId DESC`. Con `paged=false` (default, compatible) devuelve `GlobalCoachConversationSummaryDto[]` con `firstUserMessage` y cabeceras `X-Has-More` / `X-Next-Cursor`; con `paged=true` devuelve `{ items, hasMore, nextCursor }`. Devuelve `400` ante `limit <= 0` o `cursor` inválido. |
| `GET /api/coach/global/conversations/{conversationId}/turns?pageSize=20&beforeSequence=` | `coach-global-management` (`60` / `5 min`) | `200`, `401`, `404`, `429` | Pagina historial de turnos (`pageSize` máx. `50`, cursor `beforeSequence`). Hidrata estado vivo de propuestas embebidas. |
| `POST /api/coach/global/conversations/{conversationId}/turns` | `coach-global-turns` (`30` / `5 min`) | `200`, `400`, `401`, `404`, `409`, `429`, `503` | Envía turno idempotente (`clientTurnId`, `message` máx. `500` chars). Nunca ejecuta mutaciones deportivas. |
| `DELETE /api/coach/global/conversations/{conversationId}` | `coach-global-management` (`60` / `5 min`) | `204`, `401`, `404`, `409`, `429` | Elimina conversación y sus turnos/propuestas. Devuelve `409` si existe una propuesta en `Confirmando` o `ResultadoIncierto`. Nunca toca registros deportivos. |
| `GET /api/coach/global/conversations/{conversationId}/proposals/{proposalId}` | `coach-global-management` (`60` / `5 min`) | `200`, `401`, `404`, `429` | Recupera detalle revisable completo de una propuesta (`RoutinePlannerProposalDto` o `SessionAdaptationProposalDto`) con estado vivo. |
| `POST /api/coach/global/conversations/{conversationId}/proposals/{proposalId}/confirm` | `coach-global-turns` (`30` / `5 min`) | `200`, `401`, `404`, `409`, `429` | Confirma explícitamente la propuesta persistida. Sin body requerido (el cliente nunca envía hashes ni snapshots). |
| `POST /api/coach/global/conversations/{conversationId}/proposals/{proposalId}/cancel` | `coach-global-turns` (`30` / `5 min`) | `200`, `401`, `404`, `409`, `429` | Cancela una propuesta `PendienteConfirmacion` sin tocar rutinas ni sesiones existentes. |

---

## 2. Contrato tipado de turno (`POST /turns`)

### Request
```json
{
  "clientTurnId": "turn-uuid-generado-por-cliente",
  "message": "Preparame una rutina basada en mi perfil"
}
```
- `clientTurnId`: obligatorio, máx. 128 caracteres. Reenviar mismo `(conversationId, clientTurnId)` + mismo texto devuelve replay (`wasReplayed: true`) con estado vivo de propuesta; mismo `clientTurnId` con distinto texto devuelve `409 Conflict`.
- `message`: obligatorio, máx. `500` caracteres.

### Response (`GlobalCoachTurnResponseDto`)
```json
{
  "conversationId": "a8a117ab-e6d0-400c-8c7f-b64103003c63",
  "turnId": "9f1e...",
  "clientTurnId": "turn-1",
  "sequence": 1,
  "status": 2,
  "answer": "Preparé una propuesta de rutina basada en tu perfil (4 días por semana) para que la revises...",
  "wasReplayed": false,
  "structuredContent": {
    "schemaVersion": 1,
    "kind": "routine_proposal",
    "title": "Propuesta de rutina basada en tu perfil",
    "subtitle": "4 días por semana · pendiente de confirmación",
    "metrics": [
      { "label": "Días", "value": "4" },
      { "label": "Ejercicios", "value": "26" },
      { "label": "Series totales", "value": "64" },
      { "label": "Duración estimada", "value": "~37 min" }
    ],
    "highlights": [
      "Día 1 (Lunes): 7 ejercicios (~42 min estimados)"
    ]
  },
  "clarification": null,
  "handoff": null,
  "proposal": {
    "proposalId": "1143fafe-a981-4885-862d-8e8a320901ad",
    "conversationId": "a8a117ab-e6d0-400c-8c7f-b64103003c63",
    "type": "PlanificacionRutina",
    "status": "PendienteConfirmacion",
    "isFeasible": true,
    "isConfirmable": true,
    "title": "Propuesta de rutina basada en tu perfil",
    "subtitle": "4 días por semana · pendiente de confirmación",
    "metrics": [...],
    "highlights": [...],
    "warnings": ["Se registraron 5 observaciones del planificador para revisar antes de confirmar."],
    "expiresAtUtc": "2026-12-04T00:51:36.657395Z",
    "createdResourceId": null
  },
  "error": null
}
```

### Valores de `structuredContent.kind`
- `training_profile` (perfil deportivo)
- `routine_summary` (rutina activa / planificación semanal)
- `recent_history` (historial reciente acotado)
- `exercise_progress` (progreso por ejercicio)
- `post_session_summary` (resumen post-sesión)
- `routine_proposal` (tarjeta resumen de propuesta de rutina)
- `session_adaptation_proposal` (tarjeta resumen de propuesta de adaptación)

### Valores de `clarification.code`
- `select_exercise` (ambigüedad de ejercicio; `options` priorizadas por contexto y rutina activa)
- `select_routine_day` (ambigüedad de día de rutina para adaptación)
- `select_adaptation_minutes` (solicitud de adaptación con restricción horaria sin minutos explícitos; ofrece opciones rápidas como `30`/`45`/`60` minutos)
- `clarify_excluded_exercise` (exclusión de ejercicio solicitada en adaptación no encontrada o ambigua dentro del día resuelto; bloquea propuesta hasta confirmar)
- `clarify_routine_focus` (solicitud ambigua de grupo muscular en planificación de rutina; distingue entrenar hoy vs. priorizar en rutina semanal preservando `PendingMuscleFocus`)
- `confirm_routine_with_current_profile` (solicitud contradice perfil guardado)
- `invalid_minutes` (tiempo fuera de `15..240`)
- `explicit_confirmation_required` (intento de confirmación verbal)
- `clarify_intent` (intención ambigua)

---

## 3. Rutas de `handoff` y `confirm.route` verificadas contra `frontend/src/app/`

| Ruta emitida por backend | Archivo Next.js existente (inspección solo lectura) |
|---|---|
| `/profile` | `frontend/src/app/(app)/profile/page.tsx` |
| `/routines` | `frontend/src/app/(app)/routines/page.tsx` |
| `/routines/{routineId}` | `frontend/src/app/(app)/routines/[id]/page.tsx` |
| `/coach/routines` | `frontend/src/app/(app)/coach/routines/page.tsx` |
| `/training` | `frontend/src/app/(app)/training/page.tsx` |
| `/history` | `frontend/src/app/(app)/history/page.tsx` |
| `/history/{sessionId}` | `frontend/src/app/(app)/history/[id]/page.tsx` |

El frontend nunca debe inferir acciones ni estados a partir del texto `answer`: debe basarse exclusivamente en `proposal.status`, `proposal.isConfirmable`, `proposal.createdResourceId`, `clarification`, `handoff` y `structuredContent`. Adicionalmente, desde `03.E.2`, las advertencias obligatorias de propuestas y diagnósticos relevantes de adaptación se incluyen también en `turn.answer` para garantizar coherencia entre lectura textual, tarjetas y voz (`MaxSpokenChars = 600`).

---

## 4. Ciclo de vida y acciones de propuestas

- **Estados posibles (`proposal.status`):** `PendienteConfirmacion`, `Confirmando`, `Ejecutada`, `Cancelada`, `Reemplazada`, `Desactualizada`, `Expirada`, `ResultadoIncierto`.
- **Acciones habilitadas en UI:**
  - Mostrar botón **Confirmar** y **Cancelar** únicamente cuando `proposal.isConfirmable === true` (`status === "PendienteConfirmacion"` && `isFeasible === true` && `expiresAtUtc > now`).
  - Mostrar enlace al recurso creado (`route` / `createdResourceId`) únicamente cuando `status === "Ejecutada"`.
  - Ante `status === "ResultadoIncierto"`: ofrecer botón **Reintentar verificación** que vuelve a llamar `POST .../confirm` (el backend reconcilia antes de re-ejecutar, sin duplicar).
  - Ante `409` en confirmación (`Desactualizada`, `Expirada`, `Reemplazada`, `Cancelada`): refrescar detalle (`GET .../proposals/{id}`) y ofrecer generar una nueva propuesta.

### Respuesta de confirmación (`POST .../confirm`)
```json
{
  "proposalId": "1143fafe-a981-4885-862d-8e8a320901ad",
  "conversationId": "a8a117ab-e6d0-400c-8c7f-b64103003c63",
  "type": "PlanificacionRutina",
  "status": "Ejecutada",
  "wasReplayed": false,
  "createdResourceId": "01a23e6d-b4fd-73f9-af13-93f54d9e7c24",
  "resourceKind": "routine",
  "route": "/routines/01a23e6d-b4fd-73f9-af13-93f54d9e7c24",
  "summary": "Rutina creada y activada a partir de la propuesta confirmada."
}
```

### Errores consistentes
- `401 Unauthorized`: JWT ausente o inválido.
- `404 Not Found`: conversación o propuesta inexistente, de otro usuario o perteneciente a otra conversación del mismo usuario.
- `409 Conflict`: conflicto de idempotencia, turno en procesamiento, propuesta expirada/desactualizada/cancelada/reemplazada/no factible/en confirmación, o intento de eliminar conversación con propuesta en `Confirmando`/`ResultadoIncierto`.
- `429 Too Many Requests`: límite HTTP (`coach-global-turns` o `coach-global-management`) con cabecera `Retry-After` cuando aplica.
- `503 Service Unavailable`: límite o indisponibilidad temporal del proveedor LLM (`ProviderRateLimited`, `ProviderTimeout`, `ProviderUnavailable`).
