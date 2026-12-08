# Routine Planner V2 — Especificación de pantalla

- Producto: Entrenate
- Identidad: Inteligencia en movimiento
- Fase: 03.A.2.1
- Rama: `feat/redesign`
- Estado: diseño aprobado; implementación pendiente
- Referencias: `DESIGN.md`, `docs/design-system.md`, `docs/design/screens/02-coach-conversation.md`

## 1. Propósito y alcance

El Coach prepara una rutina a partir del perfil de entrenamiento existente. El usuario comprende, revisa, consulta y autoriza la creación y activación de una rutina nueva. No se vuelve a solicitar información ya conocida. El flujo es especializado, no un chat libre de generación.

Conservar las rutas `/coach/routines` y `/coach/routines/proposal`, verificándolas contra la rama local. Mantener motor, servicios, acciones, contratos, reglas de negocio, almacenamiento temporal y recuperación existentes. Los contratos reales determinan qué información y operaciones pueden ofrecerse. No implementar refinamiento conversacional, edición previa al guardado, memoria global, voz ni orquestación global.

## 2. Lenguaje visual y layout

- Obsidiana `#101113` como fondo; Grafito `#202226` para bloques funcionales; Surface `#191B1E` para agrupaciones; Interactive `#26292D` para mensajes del usuario; Active `#30343A`.
- Cerámica `#F3F1EB` para texto principal, ojos y CTA; Térmico `#FF8055` para señal y foco; texto secundario `#B4BBC3`; Titanio `#929DA8`; bordes `#383C42`, definidos `#555B63`, controles `#707680`.
- Éxito `#62C98A`, advertencia `#E8B95B`, error `#F07178`, información `#82AFC5`: siempre acompañados de texto o icono.
- Space Grotesk: saludo 32/700, título de página 28/600, sección 22/600, métricas con números tabulares. Manrope: conversación 16/400 con interlineado 1.6, énfasis 600–700, cuerpo 15, metadatos 13, botones 15/600. Formato es-AR.
- Márgenes móviles 20 px; padding de tarjetas 16 px; radios resumen 20, días 16, controles 12, overlays 24 px. CTA principal 56 px; acciones secundarias y táctiles mínimo 44 px.
- Experiencia enfocada con regreso al contexto anterior, sin duplicar AppShell. Conversación y confirmación inmersivas sin navegación inferior superpuesta. Auditar integración real de rutas para preservar accesos y estado; no alterar navegación global por esta pantalla.
- Desktop: columna centrada de referencia 600–640 px, sin dashboard adicional. Mobile: 320 px de ancho y 390×667/844, safe areas, scroll sin solapamiento, acciones accesibles. No imponer alturas fijas que recorten contenido.
- Reutilizar CoachEyes, Button, Alert, Skeleton, Spinner, BottomSheet y las primitivas de `components/conversation/`. No recrear ojos ni agregar dependencias. Motion tokens existentes, reduced motion, sin animación decorativa o demoras artificiales.

## 3. Entrada: perfil conocido

Cabecera con volver y título contextual «Tu rutina». CoachEyes neutral, 128 px de ancho visible, directamente sobre fondo. Saludo «Construyamos tu rutina.»; subtítulo «Voy a preparar una planificación según tus objetivos y preferencias.»

Una tarjeta «Tu perfil de entrenamiento» muestra únicamente datos reales: objetivo, nivel de experiencia, frecuencia, duración, equipamiento y otros datos relevantes si están disponibles. Mostrar cantidades y valores con semántica correcta; no convertir ausencia en cero. CTA secundario «Editar mi perfil» enlaza al editor existente, con retorno coherente y actualización de datos. No crear un segundo editor ni modificar el perfil implícitamente.

CTA «Preparar mi rutina». Texto de apoyo «Vamos a revisar la propuesta antes de guardarla.» Solo habilitar si el contexto requerido está disponible. Preservar gate, carga, error, reintento y requisitos de perfil actuales.

## 4. Generación y estados de carga

CoachEyes en Concentración mientras exista una operación real. «Preparando tu rutina...» y texto breve acerca de la planificación. Spinner accesible o indicador real; no porcentajes ficticios, pasos temporizados ni streaming simulado. Prevenir duplicados, mantener errores/límites del proveedor y descartar respuestas obsoletas según mecanismos existentes. No afirmar que se cancela el trabajo remoto si solo se cancela la espera local.

## 5. Propuesta: revisión progresiva

Encabezado contextual con ojos compactos (32–40 px visibles). «Tu propuesta está lista.» o mensaje acorde con la factibilidad. Una tarjeta de resumen Grafito con nombre real si disponible, cantidad de días, ocurrencias de ejercicios y total de series derivados de la propuesta, sin confundir ejercicios únicos ni series efectivas por músculo. No inventar nombre, duración ni cifras faltantes.

### Distribución semanal

Secciones expandibles por día, con nombre real, enfoque si existe, día de semana solo cuando está asignado realmente y duración estimada identificada como tal. Por defecto mantener revisión compacta (primer día expandido como referencia, resto colapsado), conservando estado al consultar al Coach. Al expandir: nombre de ejercicio, series × repeticiones destacadas con Space Grotesk y números tabulares, RIR y descanso cuando los contratos lo proporcionan. Representar rango o valor exacto según DTO, sin inventar rangos. Separadores discretos, sin imágenes masivas ni tarjetas anidadas por ejercicio. Controles accesibles con estado expandido explícito.

### Análisis y diagnósticos

Mostrar factibilidad, advertencias y restricciones reales, con traducción comprensible de códigos mediante mecanismos existentes. Preservar detalles relevantes; no ocultar bloqueos detrás de secciones cerradas. Volumen muscular semanal como sección expandible, con valores estructurados reales y etiquetas que respeten la metodología del motor (series directas, efectivas o equivalente según contrato). Barras neutrales en Titanio con escala común y números visibles, aclarando explícitamente que representan una comparación relativa entre grupos musculares de la propuesta y no un porcentaje de cumplimiento; no sumar volumen por músculo como total de series de sesión. No representar porcentajes o valoraciones sin base contractual.

### Acciones

«Consultar al Coach» como secundaria, «Usar esta rutina» como CTA primario cuando confirmable. «Todavía no se guardaron cambios.» mientras sea cierto. Preservar regeneración, salida y recuperación existentes. No ofrecer edición previa al guardado ni sustitución conversacional si no existe soporte real.

## 6. Factibilidad y vigencia

| Estado de referencia | Tratamiento |
|---|---|
| `Feasible` | Permitir revisión y confirmación cuando sea válida. |
| `FeasibleWithWarnings` | Mostrar observaciones reales y permitir confirmar según reglas existentes. |
| `NotFeasible` | Bloquear confirmación; explicar motivo y ofrecer salida o ajuste de perfil pertinente. |
| Propuesta desactualizada (409 correspondiente) | Invalidar la propuesta afectada y ofrecer regeneración real. |

Verificar identificadores exactos y condiciones en DTO/caso de uso local. No interpretar todo 409 como desactualización. No derivar autorizaciones de texto generado. Nunca degradar restricciones actuales por razones visuales. Distinguir error de generación, consulta, confirmación y resultado incierto.

## 7. Conversación explicativa

Reutilizar el sistema compartido de Progress Coach: ConversationShell, Header, Thread, UserMessage, CoachMessage, Composer, Processing, Error y estado vacío según contratos reales. Encabezado con volver, ojos de 48 px, contexto de propuesta y limpiar cuando exista contenido, con confirmación destructiva compartida. Mensajes del usuario a la derecha, hasta 85%, radio 16; respuesta abierta en Manrope 16/400, énfasis 700, interlineado 1.6.

Contexto «Tu propuesta de rutina». Si las preguntas son independientes, mostrar «Conversación temporal. Cada consulta se responde de forma independiente.» Explicar que las consultas no modifican la propuesta. Sugerencias como «¿Por qué esta distribución?» y «¿Cómo interpreto el RIR?», respaldadas por el endpoint. Completar borrador según patrón aprobado. Utilizar renderer Markdown seguro y manejo de errores del proveedor existente.

Compositor de texto, contador contextual y límite real de este endpoint (no asumir 500 sin verificar). Sin micrófono. Conservar hilo y borrador durante contexto válido según lifecycle existente, sin mezclar propuestas o usuarios. Invalidar respuestas tardías al cambiar/regenerar propuesta, cerrar contexto o desmontar. No simular memoria, respuestas, mutaciones o tarjetas a partir de texto libre. No cambiar Progress Coach salvo corrección compartida imprescindible y justificada.

## 8. Confirmación: guardar y activar

«Usar esta rutina» abre BottomSheet con radio 24 px, nombre y resumen de la propuesta vigente. Título «¿Guardamos tu rutina?»; explicar «Se creará una rutina nueva y quedará activa». Si hay rutina activa anterior, indicar que se conserva pero queda desactivada. Si no se conoce su existencia, comunicar la consecuencia condicional sin afirmar que existe. Mostrar advertencias de factibilidad relevantes. «Podés editar la rutina después de guardarla» solo mediante el flujo existente.

CTA «Guardar y activar rutina» de 56 px; acción «Volver a revisar». El usuario debe autorizar explícitamente. No modificar payload, hash, ownership, idempotencia ni reglas del servidor. No usar cierre del sheet, selección de día o consulta como autorización. Validar la vigencia y elegibilidad de la propuesta según el contrato. Proteger contra envío duplicado y cierres accidentales durante una operación crítica, sin impedir recuperación accesible. Preservar foco, Escape, backdrop, scroll interno, safe area y retorno al disparador cuando corresponda. En errores, conservar propuesta cuando siga válida; si resultado incierto, reconciliar mediante el mecanismo existente antes de afirmar que no se guardó.

## 9. Resultado

Mostrar únicamente hechos respaldados por el resultado del servidor. Interpretar `createdNow` e `isActive` si están presentes, según su semántica real. Distinguir creación nueva, confirmación idempotente de una rutina existente y estado activo/inactivo. No celebrar una creación repetida ni afirmar activación no verificada. Alegría o celebración breve solo ante logro nuevo confirmado, sin bloquear la siguiente acción. CTA «Ver mi rutina» al ID real o destino funcional equivalente, preservando actualización de Home y Rutinas por los mecanismos existentes.

## 10. Criterios de aceptación y QA

- Flujo de entrada, generación, revisión, consulta, confirmación, resultado y recuperación funcional con datos reales; no mocks en producción.
- No repetir onboarding, no crear capacidades de edición, conversación global ni voz.
- Confirmación comunica el efecto de activar la nueva rutina y conserva garantías de seguridad/idempotencia.
- Diagnósticos, duración y volumen proceden de datos estructurados; estados no viables no se guardan.
- Hilo explicativo aislado por propuesta y usuario; errores/reintentos sin duplicados; navegación y estado preservados según contrato.
- Responsive, teclado, foco, scroll, modal anidado si existe, movimiento reducido, lectura de mensajes largos y ausencia de overflow.
- Ejecutar workflow de pantalla según `docs/agent-workflow.md`: lint, TypeScript, diff check (incluidos cambios sin commit y archivos nuevos), build y smoke tests; verificador geométrico si aplica; Impeccable según workflow; comprobar laboratorio 404 en producción.
- Registrar pruebas reales y pendientes de navegador/autenticación. No afirmar pruebas no ejecutadas.
- No modificar backend, API, proveedores, dependencias, assets oficiales, Home, Training, Adaptive Training ni Post-Session Coach. No iniciar 03.A.2.2.

## 11. Cierre

Actualizar `docs/design-migration.md` y `docs/PROJECT-STATUS.md` con estado implementado pendiente de revisión visual y funcional, archivos modificados, capacidades preservadas, limitaciones y validaciones. No declarar cerrada la fase antes de aprobación. Preservar cambios ajenos. La especificación representa el diseño aprobado; los prototipos previos contienen datos ilustrativos y no son fuentes de datos reales.
