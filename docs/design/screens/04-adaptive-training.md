# Adaptive Training V2 — Especificación de pantalla

- Producto: Entrenate
- Identidad: Inteligencia en movimiento
- Fase: 03.A.2.2
- Rama: `feat/redesign`
- Estado: diseño e interacción aprobados; implementación pendiente
- Base de referencia: cierre de Routine Planner V2 (`4dec2aa`) y auditoría de Adaptive Training.

## 1. Propósito y alcance

Adaptar un día de la rutina activa a las condiciones de hoy antes de comenzar a entrenar. La confirmación crea/inicia una sesión adaptada, no modifica la rutina permanente. La adaptación durante una sesión activa pertenece a Training/Live Coach (Fase 04), no a esta migración.

Principios: Coach First, menos celular y más entrenamiento, reutilización del contexto, transparencia de cambios, autorización explícita. La pantalla será también una vista de revisión útil para futuras propuestas del Coach global. No implementar todavía orquestación global, voz fuera de Training ni refinamiento libre mediante chat.

Ruta existente: `/coach/adaptive-training/[routineId]/[routineDayId]`. Conservar accesos desde el selector de sesiones y detalle de rutina, restricciones de rutina activa, autorización, recuperación y navegación a `/training`. Verificar contratos exactos en la rama local.

## 2. Composición y sistema visual

- Fondo Obsidiana `#101113`, Grafito `#202226`, Interactive `#26292D`, Active `#30343A`, borde discreto `#383C42`, borde definido `#555B63`, borde de controles `#707680`.
- Cerámica `#F3F1EB` para texto principal/CTA/ojos; CTA con foreground Obsidiana. Titanio `#929DA8` para referencia original y metadatos; texto secundario `#B4BBC3`; Térmico `#FF8055` para foco y propuesta adaptada. Semánticos existentes para éxito, advertencia, error e información.
- Márgenes mobile 20 px; columna desktop centrada 600–640 px; padding 16 px; radios 12 px controles, 16 px grupos, 20 px resumen destacado, 24 px BottomSheet. Controles táctiles >=44 px, CTA principal 56 px.
- Space Grotesk para títulos y métricas (hero 32/700, sección 22/600; métricas tabulares); Manrope para UI, cuerpo y conversación (16/400, interlineado 1.6; énfasis 600–700).
- Reutilizar CoachEyes real (size = ancho visible neutral), 128 px en entrada, 32–40 px en intervención compacta y 48 px en encabezado conversacional. Gestos y expresión contextual, no SVG locales, no animación decorativa, glow o gradientes.
- AppShell y navegación existente en configuración y revisión, sin duplicar cabecera/nav. Conversación inmersiva sin barra inferior; Training conserva su navegación actual. Safe areas, foco visible, teclado virtual, reduced motion, scroll único y contenido final no cubierto.

## 3. Condiciones de hoy

Cabecera: regreso funcional, «Adaptar entrenamiento». CoachEyes Atención; saludo «¿Qué cambia hoy?», subtítulo «Contame qué necesitás y adaptemos tu entrenamiento.»

Resumen compacto de sesión original: nombre real del día, ocurrencias de ejercicios, series y duración estimada cuando exista fuente confiable. No usar duración disponible del perfil como duración estimada original.

Controles principales visibles:
- «¿Cuánto tiempo tenés?» presets de referencia 30/40/45/60/90 min, «Otro» con campo numérico validado 15–240 min, y «Sin límite adicional de tiempo». Conservar el default real sin restricción adicional; no preseleccionar 40 min por el mock. No convertir vacío a cero. Distinguir `null` de un límite explícito.
- «¿Cómo querés entrenar?» SegmentedControl Normal / Más liviano (`Normal` / `Lighter`), default Normal. Copy explica que el motor ajusta esfuerzo/volumen cuando corresponda; no prometer reducción de carga si el contrato no la prescribe.

Condiciones adicionales, expandibles con resumen y selección accesible:
- Equipamiento disponible: tres modos explícitos (`Usar equipamiento habitual` → `null`, `Personalizar disponibilidad` → chips individuales del perfil con `Seleccionar todos` / `Deseleccionar todos` y aviso si queda vacío, `Sin equipamiento` → `[]`). No ampliar equipamiento fuera del perfil ni persistir cambios en él. Conservar validaciones y casos límite reales.
- Ejercicios que prefiero evitar: seleccionar IDs de los ejercicios del día original; resumen «Ninguno excluido» o cantidad real. No excluir arbitrariamente ni editar la rutina.

CTA «Preparar adaptación»; apoyo «Tu rutina original no se modificará». Deshabilitar ante inputs inválidos o petición activa. Mantener valores al volver desde revisión y errores recuperables. Conservar controles de selección existentes que sean funcionalmente relevantes.

## 4. Generación

CoachEyes Concentración + estado accesible durante solicitud real. Título «Adaptando tu entrenamiento...» y apoyo «Estoy revisando tu sesión y las condiciones de hoy.» Sin temporizadores ficticios, porcentajes o streaming simulado. Mantener prevención de duplicados y descarte de respuestas obsoletas. Distinguir cancelar espera local de cancelar operación remota.

## 5. Propuesta: revisión y comparación

Encabezado «Propuesta de adaptación». Presencia compacta, título «Ya adapté tu sesión» si hay cambios, «Tu sesión está lista» si no los hay, «Necesitamos hacer un ajuste» si no es viable. No inferir existencia de cambios solo a partir de copy generado.

Tarjeta protagonista Grafito, radio 20 px:
- Estado de factibilidad real (`Feasible` positivo, `FeasibleWithChanges` térmico neutral «Adaptada para hoy» salvo advertencia real en amarillo, `NotFeasible` error/bloqueo), icono + texto; título de sesión.
- Comparación original/adaptada de duración estimada con valores reales de `originalDurationSeconds` y `adaptedDurationSeconds`. Mostrar minutos y segundos cuando aporten precisión. Barras con escala común basada en el máximo de ambos valores, cero como cero, ausente como no disponible; evitar división por cero. Titanio original, Térmico adaptada; no codificar reducción como éxito o empeoramiento. Si no hay cambios, tratamiento neutral sin dramatizar.
- Comparación de cantidad de ejercicios y series (original → adaptada), Space Grotesk, números tabulares. Derivar de listas estructuradas, no de texto IA. Diferencia de duración solo si ambos valores son válidos; identificarla como estimada.
- Si no viable, mostrar restricciones bloqueantes visibles y no presentar una sesión incompleta como lista para comenzar.

«Qué cambié y por qué»: lista compacta agrupada de `changes[]` por tipo, motivo y valores equivalentes (con expansión accesible para ver todos los ejercicios afectados; sustituciones individuales y restricciones bloqueantes separadas). Explicar RIR como repeticiones en reserva cuando aporte claridad. Evitar duplicar textualmente en alertas diagnósticos ya detallados en la lista de cambios sin ocultar bloqueos ni diagnósticos únicos. Tipos conocidos: `ExerciseSubstituted` (equipo no disponible o exclusión), `OptionalAccessoryRemovedNoSubstitute`, `RequiredExerciseUnavailable`, `ExerciseSetsReducedForTime`, `OptionalAccessoryRemovedForTime`, `RirIncreased`, `OptionalAccessorySetsReducedForLighter`. No confundir ejercicio requerido no disponible con eliminación opcional. Mostrar diagnósticos relevantes (`code`, `message`, `severity`) sin exponer identificadores técnicos. Advertencias visibles, no escondidas en acordeones. No inferir beneficios o prioridades no respaldados.

«Tu entrenamiento»: SegmentedControl Adaptado / Original (adaptado por defecto si viable); listas legibles, orden real, patrón compacto de Routine Planner: nombre, `series × reps`, rango RIR y descanso. No inventar cargas ni imágenes, valores ausentes distintos de cero. Preservar información y posición de lectura al abrir/cerrar conversación. No permitir edición libre de ejercicios si no soportada.

Acciones: «Usar sesión adaptada» (o «Usar esta sesión» si no cambió), «Consultar al Coach» si la propuesta admite consulta, «Cambiar condiciones de hoy». Para propuesta bloqueada, CTA «Revisar condiciones», sin inicio. Apoyo «Todavía no se inició el entrenamiento» solo mientras ese hecho esté confirmado. Cambiar condiciones invalida la propuesta anterior cuando corresponda; conservar snapshot exacto de parámetros asociado a ID/hash.

## 6. Conversación explicativa

Migrar AdaptiveTrainingConversationSheet a primitivas `components/conversation/` aprobadas. Modal inmersivo, encabezado CoachEyes 48 px, contexto «Tu sesión adaptada», mensajes del usuario derecha (Interactive, radio 16, max 85%), Coach abierto sobre fondo, Manrope 16/400 y 1.6. Compositor textual compartido, límite real 500 caracteres, contador contextual y sugerencias compatibles (por qué un cambio, volumen, esfuerzo). Sin micrófono ni refinamiento de propuesta mediante chat.

Aviso: «Conversación temporal. Cada consulta se responde de forma independiente.» Explicar que las consultas no modifican la propuesta. Reutilizar renderer Markdown seguro, `sensitiveValues` completos, errores del proveedor, reintentos, request epoch y limpieza confirmada si existe contenido. Aislar hilo y borrador por usuario, propuesta y hash; invalidar ante regeneración, cambio de contexto o stale. Preservar datos locales solo durante vida soportada, sin prometer persistencia tras recarga. Enviar snapshot original de `SessionAdaptationRequest` + `proposalHash`; no usar parámetros modificados posteriormente.

## 7. Confirmación e inicio

CTA de revisión abre BottomSheet compartido, radio 24 px. Título «¿Empezamos a entrenar?». Mostrar nombre de día/sesión y resumen real de duración estimada, ejercicios y series adaptados. Mostrar advertencias pertinentes sin afirmar que fueron leídas. Copy: «Se iniciará un entrenamiento con esta planificación. Los cambios se aplicarán únicamente a esta sesión. Tu rutina original se conservará intacta.»

Acción primaria «Confirmar e iniciar» (Play, cerámica, 56 px), secundaria «Volver a revisar». No confirmar mediante selección, chat o cierre. Bloquear dobles envíos y cierres accidentales durante operación crítica. Reutilizar hash, proposalId, parámetros exactos, autorización, validación y persistencia idempotente. `NotFeasible` no confirmable. Mantener coherencia entre vista revisada y payload confirmado.

Resultado real `{ sessionId, proposalId, createdNow }`: redirigir directamente a `/training` mediante mecanismo existente, sin pantalla extra ni espera de celebración. Distinguir resultado idempotente y creación nueva; no iniciar otra sesión ni afirmar éxito sin respaldo. Si resultado incierto, reconciliar según flujo existente antes de ofrecer reintento o afirmar que no hubo mutación.

## 8. Recuperación y errores

- `Feasible` y `FeasibleWithChanges`: confirmación permitida según validación real; `NotFeasible`: restricciones y retorno a condiciones.
- Stale en conversación o confirmación: invalidar la propuesta, bloquear confirmación anterior, ofrecer regenerar con condiciones vigentes, sin perder datos útiles; revisar nueva propuesta explícitamente.
- HTTP 409 de confirmación: preservar distinción existente mediante consulta de sesión activa. Si existe, abrir `ActiveSessionRecoveryDialog`; si búsqueda devuelve 404, tratar como stale según contrato. Si falla la verificación, no asumir ausencia de sesión ni clasificar automáticamente como stale. Mantener recuperación y cancelación explícita existentes, no cancelar sesiones automáticamente.
- Carga, error de generación, proveedor, red y autorización: copy honesto, reintento seguro, no perder borrador o propuesta válida; no mostrar éxito ficticio.

## 9. Reutilización, límites y aceptación

Reutilizar Button, Chip, SegmentedControl, Input, Alert, Skeleton, Spinner, BottomSheet, CoachEyes, formateadores, primitives conversacionales y patrón de prescripción Routine Planner. Extraer componentes solo con responsabilidad concreta; dividir `adaptive-training-setup.tsx` donde reduzca complejidad sin cambiar reglas ni contratos. No crear framework nuevo.

Sin cambios de backend, APIs, proveedor IA/voz, dependencias, assets, Home/AppShell, Training/Live Coach, otras conversaciones o motor de adaptación. Preservar accesos y rutina activa. No implementar edición manual libre, memoria multi-turn, voz global, refinamiento por chat ni borradores persistentes.

Validar según `docs/agent-workflow.md`: lint, tipado, diff completo (staged, unstaged, untracked), check de pantalla, build, smoke HTTP, aislamiento del lab en producción, Impeccable al cierre y geometría si corresponde. Pruebas reales autenticadas cuando estén disponibles: configuración incluyendo null/vacío y límites, generación, comparación, todos los cambios y diagnósticos, factibilidad, chat y stale, modal y foco, confirmación idempotente, conflicto 409 y fallo de verificación, redirección Training y rutina original intacta. Mobile 320 px, 390×667, 390×844 y desktop; teclado, reduced motion, navegación y scroll. No confundir HTTP 200 con prueba funcional autenticada. No declarar pruebas no realizadas.

Actualizar `docs/design-migration.md` y `docs/PROJECT-STATUS.md` como implementada pendiente de revisión. Detenerse antes de Post-Session Coach. Los prototipos son referencias de composición, no datos ni resultados del motor.
