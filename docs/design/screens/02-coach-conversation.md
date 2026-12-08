# Coach Conversation — V1

**Producto:** Entrenate  
**Identidad:** Inteligencia en movimiento  
**Rama de migración:** `feat/redesign`  
**Estado:** primitivas compartidas (`03.A.1`–`03.A.2.3`) y conversación global inmersiva (`/coach/c/[conversationId]`, `03.C.2`) cerradas; **Structured Responses V1 (`03.C.3`)** implementadas para los 7 `kind` reales (`training_profile`, `routine_summary`, `recent_history`, `exercise_progress` sin gráficos ficticios, `post_session_summary`, `routine_proposal` y `session_adaptation_proposal` en modo informativo con los 8 estados reales y sin confirmación/cancelación todavía), pendientes de revisión visual y commit.
**Ubicación en repositorio:** `docs/design/screens/02-coach-conversation.md`

## 1. Propósito y alcance

El Coach es la interfaz inteligente de Entrenate, no un chatbot genérico ni un menú de herramientas. El usuario expresa una necesidad; el sistema interpreta el contexto, consulta datos autorizados, prepara propuestas y presenta resultados verificables. North Star: **Menos celular. Más entrenamiento.** El Coach no tiene avatar: tiene presencia.

Este documento especifica la experiencia objetivo y las restricciones para su incorporación progresiva. Se complementa con `DESIGN.md`, `docs/design-system.md`, `PRODUCT.md`, `docs/coach.md`, `docs/frontend-architecture.md`, `docs/design-migration.md`, `docs/agent-workflow.md` y las especificaciones 00 (AppShell) y 01 (Coach Home). No reemplaza contratos de dominio, seguridad ni API. Si existen contradicciones, documentarlas y resolverlas explícitamente; no asumir que la visión objetivo ya está implementada.

### Fases

| Fase | Alcance |
|---|---|
| 03.A.1 | Primitivas conversacionales compartidas y primera integración real con Progress Coach, texto únicamente. |
| 03.A.2 | Reutilización en Routine Planner, Adaptive Training y Post-Session Coach, respetando sus contratos. |
| 03.B | Orquestador global: arquitectura y desarrollo backend sujetos a especificación funcional separada. |
| 03.C | Compositor de texto real en Home, transición de presencia e integración con el orquestador. |
| 03.D | Voz global: adaptación segura de STT/TTS y sus límites. |
| 03.E | QA integral visual, funcional, accesibilidad, seguridad y rendimiento. |

En 03.A.1 no se habilita conversación libre desde Home, voz global ni memoria del servidor. No crear botones inertes, datos de ejemplo o respuestas simuladas en producción. Las conversaciones especializadas existentes están ligadas a recursos concretos y sus turnos no equivalen a memoria global.

## 2. Composición visual

| Elemento | Contrato |
|---|---|
| Fondo | Obsidiana `#101113` |
| Encabezado | Atrás/cerrar según el contexto, CoachEyes centrado de 48 px visibles; opciones solo si existen acciones reales |
| Presencia en respuestas | CoachEyes 32–40 px visibles, al inicio de una intervención cuando aporte significado |
| Mensaje del usuario | Alineado a derecha, máximo 85% del ancho disponible, Interactive `#26292D`, radio 16 px |
| Respuesta del Coach | Abierta sobre Obsidiana, alineación izquierda, sin burbuja envolvente |
| Texto conversacional | Manrope 16 px/400 (énfasis 600–700), interlineado 1.6, párrafos y listas legibles |
| Metadatos | Manrope 13 px/500, Titanio `#929DA8` |
| Títulos y métricas | Space Grotesk, escala canónica, cifras tabulares, es-AR |
| Separación entre turnos | 24 px de referencia |
| Tarjetas funcionales | Grafito `#202226`, radio 16 px, borde discreto, padding 16 px |
| Compositor | Grafito, radio 20 px, borde definido, foco térmico `#FF8055` |
| Control de envío/voz | Área táctil 44 px como mínimo; VoiceMicButton de 44 px cuando voz exista |
| Márgenes mobile | 20 px, reducir espaciado antes de reducir áreas táctiles |
| Desktop | Columna centrada 600–640 px de referencia, sin dashboard ni sidebar nuevo |

Reutilizar tokens, Button, Input/FormField cuando proceda, Chip, BottomSheet, Alert, Spinner, Skeleton, CoachEyes, VoiceMicButton y AudioWaveform según disponibilidad funcional. No recrear SVG de identidad ni animaciones locales para sustituir CoachEyes. No modificar el motor geométrico aprobado. No glow, sombras decorativas, degradados, etiquetas de IA redundantes ni burbujas para cada respuesta. Evitar cards anidadas. Las métricas y el contenido textual mantienen jerarquía y contraste.

## 3. Transición de Home a conversación (objetivo 03.C)

Home, envío y conversación son momentos de una misma experiencia. Al enviar texto o completar una captura voluntaria, los ojos pasan de la presencia de 128 px visibles en Home a 48 px en el encabezado conversacional. Saludo, tarjeta deportiva y sugerencias dan lugar al hilo. Usar transición de presencia orgánica de referencia 320 ms, interrumpible, sin retrasar el envío, lectura ni acciones. Mantener compositor en región inferior; el ajuste de posición al ocultar navegación no debe ocasionar saltos del control principal. Con movimiento reducido, cambiar de composición sin traslado animado.

La conversación es inmersiva: no mostrar navegación inferior dentro de su presentación activa. Atrás/cerrar vuelve al contexto de origen conservando hilo y borrador mientras el contexto siga disponible. No prometer persistencia tras recarga, expiración, reinicio o cambio de dispositivo si no existe. En 03.A.1 conservar el mecanismo de apertura/cierre y el recurso de origen existentes; se puede usar una presentación inmersiva sobre el detalle de progreso sin crear una ruta global. No modificar AppShell ni Home para simular la transición objetivo.

## 4. Primitivas conversacionales

Los nombres de componentes son orientativos: inspeccionar la arquitectura real y seguir convenciones locales. Separar presentación compartida del controlador especializado y de los servicios/acciones de dominio.

- Contenedor conversacional: encabezado, contexto de recurso opcional, región de mensajes con scroll independiente, compositor inferior y estados. No introduce dependencias de servicios.
- Mensaje de usuario: texto exacto enviado, orden estable, estado de envío/error cuando corresponda. No crear duplicados por reintento.
- Intervención del Coach: texto abierto, CoachEyes compacto cuando corresponda, renderer Markdown existente seguro; mantener traducción de códigos internos y sanitización. Nunca renderizar HTML/JS arbitrario generado por IA.
- Compositor controlado: texto, callbacks, límites, estado operativo y mensajes accesibles. Reutilizable sin voz (03.A) y con voz (03.D); no mostrar control de voz si no existe capacidad.
- Estado de procesamiento, error/reintento y vacío: componentes reutilizables, con mensajes concretos y sin demoras ficticias.
- Región de contenido estructurado: admite tarjetas o contenido proporcionado por un consumidor autorizado. No crear un protocolo dinámico de UI/acciones interpretando Markdown libre.

## 5. Patrones de respuesta

1. **Directa:** texto sin contenedor adicional.
2. **Métrica:** valor, unidad, período y contexto real; carga/repeticiones/series/RIR cuando disponibles. No convertir dato ausente en cero.
3. **Analítica:** comparación o evolución de registros compatibles, con escala, unidades, período y fuente real; un solo punto es referencia, no tendencia. Reutilizar gráficos/formatters existentes cuando tengan datos adecuados.
4. **Propuesta:** resumen de rutina o adaptación con estado pendiente, alcance, detalles y acceso a revisión. No presentar como aplicada.
5. **Aclaración:** pregunta concreta y opciones válidas si el contrato las proporciona; permitir texto cuando corresponda. No inventar identificadores ni recursos.
6. **Confirmación:** revisar operación exacta, ámbito, cambios y consecuencias; confirmar/cancelar explícitamente. Mantener ownership, hash, expiración, idempotencia y validaciones de dominio existentes.
7. **Resultado:** comunicar únicamente lo confirmado por el servidor. Alegría breve tras éxito real, no repetitiva. Manejar propuesta vencida, conflicto y resultado incierto sin afirmar éxito.

Estos patrones son el catálogo objetivo. En 03.A.1 solo implementar los respaldados por Progress Coach: texto y datos de progreso ya disponibles cuando sea apropiado. No deducir tarjetas, números, aclaraciones estructuradas, acciones o mutaciones a partir de texto libre. Si el endpoint devuelve únicamente texto, presentar texto seguro; no cambiar contratos para obtener tarjetas en esta tarea. No duplicar todo el análisis existente dentro del hilo.

## 6. Compositor y estados

Disponible: campo de texto funcional; placeholder contextual. En objetivo global: teclado a la izquierda, texto y micrófono cerámico a la derecha. En primera integración textual: campo y enviar, sin botón de micrófono. Al escribir, permitir crecimiento acotado del textarea, scroll interno si corresponde, conservar texto y foco, botón de enviar claramente habilitado cuando haya consulta válida. Respetar límite de 500 caracteres si se confirma en el contrato actual; mostrar feedback de límite. Enter/envío y Shift+Enter/nueva línea si es compatible con UX existente; no enviar durante composición IME. El botón enviar debe funcionar también por toque. No borrar consulta ante fallo.

Procesando: indicar únicamente una petición real en curso. Evitar múltiples envíos concurrentes en el mismo hilo, conservar mensajes, controlar cancelación y respuestas tardías mediante mecanismos existentes (`requestEpochRef` u otro equivalente). Cancelar la espera local no implica cancelar trabajo remoto ni mutaciones. Reintentar la misma consulta sin duplicar mensajes ni reenviar operaciones confirmadas.

Voz (objetivo 03.D): tap para iniciar, tap para detener y enviar para transcripción; cancelar descarta únicamente captura. Escucha térmica con señal de audio real y estado textual. Procesamiento con micrófono cerrado. Respuesta hablada cerámica con stop playback. Interrumpir voz no cancela operación de negocio. Micrófono no equivale a confirmación. No iniciar captura automática. Sin señal disponible, indicador estático o ausencia de waveform; no amplitudes inventadas. Preservar borrador de texto al cancelar audio, permiso denegado, error de red o interrupción. Entrada textual siempre disponible cuando corresponda. No prometer funcionamiento offline.

Esperando aclaración/confirmación: distinguir estado explícito de ejecución. Confirmar solo con acción inequívoca sobre propuesta válida; no aceptar inferencias como autorización. Ejecutando: impedir duplicados, informar incertidumbre cuando corresponda. Error: preservar consulta y mostrar reintento real cuando sea seguro; respetar 429/Retry-After y límites existentes, sin reintentos automáticos agresivos.

## 7. Presencia y motion

Expresiones contextuales preferidas, independientes del estado operativo: Neutral (disponible/confirmación), Atención (escucha), Concentración (procesamiento real), Curiosidad (aclaración), Alegría breve (éxito confirmado), Preocupación contenida (cuando el contexto lo justifique). No animar todos los mensajes históricos; los ojos del encabezado son la presencia activa, los de respuestas pueden ser estáticos. No repetir celebraciones al reabrir el hilo. Reutilizar motion tokens y soporte reduced motion. Pausar movimiento ambiental fuera de viewport y cuando documento oculto mediante comportamiento compartido. No simular streaming de texto si el endpoint no lo soporta; mostrar la respuesta al estar disponible.

## 8. Scroll, responsive y accesibilidad

- Referencias: 390×844, 390×667, 320 px de ancho y desktop. Contemplar teclado virtual y safe areas; evitar contenido tapado, scroll duplicado y overflow horizontal.
- Encabezado/compositor estables; región central desplazable. Scroll al último turno si usuario sigue al final, no forzar si lee mensajes anteriores. Dar acceso funcional al último mensaje cuando sea necesario.
- Preservar posición al volver dentro del contexto soportado y mantener borrador al cerrar/reabrir si el recurso sigue montado y autorizado. No mezclar conversaciones de ejercicios/propuestas/usuarios distintos. No cambiar semántica de retención sin documentarlo.
- Foco inicial contextual, retorno al disparador al cerrar, Escape cuando corresponde, focus visible, nombres accesibles y orden de tabulación. Si modal, usar semántica de diálogo, focus trap y bloqueo de scroll de fondo; no reconstruir mecanismos ya disponibles sin razón.
- Anunciar estado de consulta y error de forma accesible sin repetir anuncios por gestos. No depender solo del color. Estado estático equivalente con prefers-reduced-motion.

## 9. Primera integración real: Progress Coach (03.A.1)

Punto de partida: `progress-coach-conversation-sheet.tsx`, `coach-progress.service.ts`, `get-coach-progress.action.ts`, `ask-coach-progress-question.action.ts`, `coach-response-markdown.tsx`, `coach-provider-errors.ts` y sus consumidores reales. Verificar nombres y contratos en la rama local antes de editar. Según auditoría de cierre 02.B, existe `GET /api/coach/progress/exercises/{exerciseId}` y `POST .../exercises/{exerciseId}/conversation`; el hilo del cliente es efímero y no garantiza contexto multi-turn en backend.

Preservar exerciseId y datos de análisis reales, ownership, límites, manejo de errores, cancellation/epochs y acceso desde pantalla de progreso. Mostrar nombre de ejercicio como contexto cuando esté disponible. No cambiar la página de progreso subyacente ni los otros módulos. No agregar memoria artificial concatenando todo el historial a una pregunta ni prometer que el modelo recuerda turnos anteriores si el servicio no lo soporta. Si el contrato es single-turn, mantener esa semántica aunque la UI muestre intercambios locales. No reutilizar transcripciones o audio de Live Coach.

Primera versión: encabezado con ojos y acción real de volver/cerrar, contexto del ejercicio, estado vacío útil, mensajes, respuesta Markdown segura, procesamiento real, reintento, compositor textual. Chips de consultas solo cuando el consumidor pueda enviar la pregunta al endpoint real; no añadir opciones sin destino. El estado visual puede validarse con datos reales de una cuenta de desarrollo; fixtures estáticos únicamente en un laboratorio de desarrollo claramente marcado si resultan necesarios, no nuevo laboratorio obligatorio.

## 10. Dependencias futuras y límites de seguridad

La auditoría 02.B identifica herramientas especializadas de Routine Planner, Adaptive Training, Progress y Live/Post-Session. El orquestador global no existe todavía. La memoria efímera de Live Coach y la cache TTS están asociadas al proceso y a respuestas específicas; no reutilizarlas de forma insegura. La estrategia propuesta de hilos efímeros de servidor con ownership/TTL, políticas de privacidad y eventual historial persistente requiere diseño funcional antes de 03.B. El modelo puede ayudar a interpretar intenciones; el backend resuelve recursos, permisos y reglas de negocio, y controla mutaciones. Los presupuestos de proveedor compartidos requieren coordinación para no perjudicar Live Coach. No implementar esos cambios en 03.A.

## 11. Criterios de aceptación 03.A.1

- Primitivas visuales compartidas, independientes de Progress y de los proveedores, integradas de verdad en Progress Coach.
- Composición fiel al diseño aprobado, teclado/foco, scroll, estados, responsive, movimiento reducido.
- El endpoint actual responde a consultas reales; sin falsas métricas, voz ficticia ni memoria inexistente.
- Reintentos, cancelación, cambios de recurso, cierre y respuestas tardías no producen turnos duplicados, pérdida de borrador innecesaria ni cruces de contexto.
- Markdown seguro y errores del proveedor preservados; sin modificar seguridad ni contratos.
- Home, AppShell, Training, Routine Planner, Adaptive Training y Post-Session mantienen sus capacidades existentes.
- Ejecutar checks del workflow (`check:screen` según contrato vigente, lint/typecheck y build cuando corresponda, diff check, verificador geométrico si afecta CoachEyes, smoke HTTP y auditoría Impeccable de cierre). Registrar solo resultados reales y separar QA de navegador no ejecutado.
- Actualizar `docs/design-migration.md` y `docs/PROJECT-STATUS.md` con estado real.
- En Global Coach (`03.C.5`), `GlobalCoachConversationView` incorpora acceso `History` (`44×44 px`) en el slot derecho de `ConversationHeader` preservando el centrado real de `CoachEyes` + «Coach» (sin agregarlo a conversaciones especializadas fuera de Global Coach). Ver [`06-coach-history.md`](06-coach-history.md).
