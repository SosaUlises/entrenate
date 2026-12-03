# Entrenate — Post-Session Coach V2.1 (`Information Simplification`)

**Sistema visual:** Inteligencia en movimiento (`DESIGN.md`, `docs/design-system.md`)
**Sistema conversacional:** `docs/design/screens/02-coach-conversation.md` (`frontend/src/components/conversation/`)
**Ruta:** `/history/[id]` (únicamente sesiones en estado `Completada`; las sesiones canceladas o en curso preservan la vista tradicional de `HistoryDetailContent`)
**Implementación:**
- `frontend/src/features/history/components/history-detail-content.tsx`
- `frontend/src/features/history/components/post-session-coach-summary.tsx`
- `frontend/src/features/history/components/post-session-detail-sections.tsx`

---

## 1. Principios y arquitectura de información (V2.1)

Post-Session Coach V2.1 consolida el detalle de sesión completada en **una única experiencia Coach First** con **3 niveles claros de lectura** para reducir la densidad móvil sin eliminar ningún dato ni acción real:

### Nivel 1 — Entender (visible de inmediato)
1. **Encabezado unificado + presencia del Coach sobre Obsidiana** (sin tarjeta envolvente y sin duplicar el encabezado tradicional de Historial ni badges redundantes):
   - Enlace de vuelta `Historial` (`/history`).
   - `CoachEyes` centrado de `112 px` con expresión contextual (`joy` calma si hay cumplimiento demostrado sin desvíos —sin gesto de celebración en sesiones históricas—, `curiosity` ante datos insuficientes, `concentration` mientras carga o consulta, `neutral` en el resto).
   - Título `Entrenamiento completado.` en Space Grotesk (`28–32 px`).
   - Metadato discreto de fecha completa (con año, sin ambigüedad) y hora.
2. **Tarjeta única de resumen deportivo protagonista** (Grafito `#202226`, `rounded-container` `20 px`, `p-4`/`p-5`):
   - 3 métricas en Space Grotesk tabular: `Duración` (de `TrainingSession`), `Ejercicios` (`completedExercises/totalExercises`, con fallback a ejercicios planificados si el resumen del Coach falla o carga) y `Series` (`completedSets`, con fallback a series registradas).
   - **Una única línea de observación contextual** debajo, sin barra de progreso redundante ni repetición de fracción + explicación. Solo afirma *"Completaste todos los ejercicios previstos."* cuando `completedExercises === totalExercises && totalExercises > 0 && omittedExercises === 0`.
3. **Conclusión abierta del Coach (`Mi análisis de tu sesión`) directamente sobre Obsidiana** (sin tarjeta envolvente):
   - 1–2 párrafos determinísticos breves en Manrope `16 px / 400` (`leading-[1.6]`) derivados estrictamente de los datos estructurados del DTO `PostSessionCoachSummary` (sin LLM adicional ni peticiones nuevas).
   - **Indicadores compactos inline** (ícono + texto, sin tarjetas individuales) que distinguen explícitamente:
     - Series en rango de reps (verde).
     - Series por debajo del mínimo de reps (ámbar, cuando `underperformanceEvents > 0`).
     - Series con esfuerzo por encima del RIR previsto (ámbar, cuando `excessiveEffortEvents > 0`).
     - Nota discreta de posible superposición cuando ambos eventos están presentes, sin sumar eventos superpuestos ni usar etiquetas ambiguas como *"Series con desvíos"*.
   - Mensaje sobrio ante `assessedSets === 0` (datos insuficientes).

### Nivel 2 — Consultar (inmediatamente después de la conclusión)
- Título: **`¿Qué querés revisar?`**
- 3 `Chip` (`variant="suggestion"`) iniciales + botón **`Más preguntas`** que revela las 3 restantes (cubriendo las 6 intenciones determinísticas reales de `PostSessionCoachAnswerResolver.cs`):
  1. `¿Cómo me fue?` → payload `¿Cómo me fue hoy?`
  2. `¿Qué puedo mejorar?` → payload `¿Qué debería mirar la próxima vez?`
  3. `¿Cuál fue mi mejor serie?` → payload `¿Cuál fue mi mejor serie?`
  4. `¿Qué salió bien?` → payload `¿Qué salió bien?`
  5. `¿Dónde rendí peor?` → payload `¿Dónde rendí peor?`
  6. `¿Qué adaptaciones hicimos?` → payload `¿Qué adaptaciones hicimos?`
- Intercambio único visible (`UserMessage` + `CoachMessage` en Manrope `16/400` `leading-[1.6]`, `ConversationProcessing`, `ConversationError` con reintento) que reemplaza al anterior al elegir otra consulta.
- Nota discreta única: *"Análisis basado exclusivamente en esta sesión."*
- **Sin `ConversationComposer`, sin texto libre y sin voz.**

### Nivel 3 — Investigar (`Detalle del entrenamiento`, 4 filas colapsables cerradas inicialmente)
Todas las filas comparten superficie `#191B1E` (`bg-surface`), borde `#383C42` (`border-border`), `rounded-card` (`16 px`), altura mínima `64 px`, ícono Titanio, título semibold, metadato secundario `13 px`, chevron y control accesible `<button aria-expanded>` con estado preservado dentro de la sesión y reinicio limpio al cambiar de `sessionId`:
1. **`Rendimiento por ejercicio`**: cumplimiento por ejercicio, desvíos explícitos de reps y RIR, estado omitido o sin objetivos evaluables, más `notableObservations`.
2. **`Series destacadas`**: consolidación de `bestSets` preservando todos los criterios backend (`Volume`, `Weight`, `Repetitions`), valores en Space Grotesk tabular y cero afirmaciones de PR históricos.
3. **`Adaptaciones registradas`**: lista de `adaptationsApplied` (`label`, `detail`) sin inventar origen temporal; se omite cuando no hay ajustes (`0`).
4. **`Registro de series`**: tabla completa de ejercicios y series de `HistoryDetailContent` (prescripción, descansos, notas, peso, reps, RIR, objetivos, valores faltantes como `—` vs `0` y enlaces `Ver progreso`).

---

## 2. Resiliencia y alcance determinístico

- Si falla `GET /api/coach/live/sessions/{sessionId}/summary` o está cargando, `/history/[id]` **nunca se bloquea**: muestra los datos básicos reales de `TrainingSession` en la tarjeta resumen, error contextual + reintento en `Mi análisis de tu sesión`, y mantiene accesible `Registro de series` y `Ver progreso`.
- El motor Post-Session Coach es **100 % determinístico** (`GET /api/coach/live/sessions/{sessionId}/summary` y `POST /api/coach/live/sessions/{sessionId}/summary/respond`). No utiliza LLM, no compara contra otras sesiones, no inventa PRs históricos ni puntajes arbitrarios, y no atribuye errores a proveedores de IA.

---

## 3. Semántica deportiva y separación Rendimiento vs. Esfuerzo (Performance Semantics Polish)

Post-Session Coach separa explícitamente:
- **Cumplimiento de repeticiones:** *«Repeticiones dentro del objetivo»* / *«Repeticiones por debajo del objetivo»*.
- **Esfuerzo registrado (RIR):** un RIR inferior al objetivo indica mayor proximidad al fallo (*«Mayor esfuerzo del previsto (RIR por debajo del objetivo)»*) y **no equivale automáticamente a bajo rendimiento, pérdida de fuerza ni necesidad de reducir carga**.
- **Datos insuficientes:** distingue estrictamente `RIR 0` (esfuerzo máximo registrado), `RIR null` (*«Esfuerzo no registrado»*), ausencia de objetivo RIR y series evaluables para repeticiones vs. series evaluables para esfuerzo (*«Repeticiones dentro del objetivo · esfuerzo no evaluable»* en lugar de afirmar *«sin desvíos»* cuando el esfuerzo no fue evaluable).
- **Consultas determinísticas (`PostSessionCoachAnswerResolver`):** ante sesiones con repeticiones cumplidas y RIR por debajo del objetivo, reconoce primero el cumplimiento de repeticiones y aclara que entrenar más cerca del fallo no equivale necesariamente a bajo rendimiento.

### Pendientes funcionales futuros (revisión deportiva específica, fuera de esta fase)
- Selección del RIR objetivo según experiencia y ejercicio.
- Interpretación de proximidad al fallo según contexto.
- Relación entre rendimiento, esfuerzo y recuperación.
- Comparaciones históricas bajo condiciones equivalentes.
- Recomendaciones de progresión contextualizadas.
- Consistencia semántica entre Progress Coach, Adaptive Training, Live Coach y Global Coach.
