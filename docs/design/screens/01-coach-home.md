# Entrenate — Coach Home V2

- Identidad: Inteligencia en movimiento
- North Star: Menos celular. Más entrenamiento.
- Rama: `feat/redesign`
- Fase: 02.B (cerrada) → 03.C.2 + Final Experience Polish (implementada y habilitada en dev local con `NEXT_PUBLIC_GLOBAL_COACH_ENABLED=true`, pendiente de revisión final y commit).
- Estado: composición V2 refinada (ritmo vertical compacto con `ResizeObserver` en `AppShell`, 3 sugerencias educativas visibles sobre el composer en `390×844` y `1440×900`, CTA principal visible desde `320×568`, título «Series completadas» en `readyToFinish` y preservación íntegra de `02.B` con flag deshabilitado).
- Autoridad: `DESIGN.md`, `docs/design-system.md`, `00-app-shell.md`.

## 1. Intención de producto

La Home es el Coach, no un dashboard con acceso a IA. Debe comunicar qué puede hacer el usuario ahora, cómo puede ayudarlo el Coach y cómo comenzar/retomar entrenamiento. Una presencia viva, una tarjeta deportiva contextual y dos o tres sugerencias; no estadísticas agregadas, gráficos, banners comerciales permanentes, menú de IA, cards anidadas, etiquetas redundantes ni decoraciones. La conversación se adapta al entrenamiento, no al revés.

## 2. Implementación inicial vs. visión objetivo

| Inicial (02.B) | Objetivo (03 y dependencias funcionales) |
|---|---|
| CoachEyes real y saludo basado en estado disponible | Presencia contextual también vinculada a conversación y voz |
| Selector de rutina/día y recuperación de sesión actuales | Próxima sesión automáticamente determinada por planificación confiable |
| Accesos directos y honestos a herramientas especializadas existentes | Sugerencias que abren una conversación global con contexto |
| Sin compositor visible si no existe conversación global funcional | Compositor de texto y voz anclado sobre navegación |
| Retomar mediante flujo existente | Continuidad de sesión/temporizador fuera de Training, si se implementa y valida |

No inventar datos, recomendaciones, fechas, próximas sesiones, estado de audio o respuesta. No utilizar el prototipo como una fuente de datos. No presentar elementos inertes como acciones disponibles. No mostrar un micrófono inactivo a modo de promesa. Conservar capacidades reales de creación de rutinas, análisis de progreso y adaptación mediante sus rutas/handlers actuales, según precondiciones. La ausencia temporal del compositor no es un cambio de la visión aprobada.

## 3. Anatomía visual

Orden de arriba abajo:

1. Cabecera: asset oficial del wordmark y cuenta.
2. Presencia del Coach: ojos libres sobre fondo, saludo y subtítulo.
3. Una tarjeta deportiva contextual.
4. Sugerencias compactas (máximo tres).
5. Región inferior: navegación integrada; compositor solo en versión objetivo.

```
┌─────────────────────────────────┐
│ ENTRENATE                     U │
│                                 │
│             ●   ●               │
│       ¿Entrenamos hoy?          │
│  Elegí cómo querés entrenar hoy. │
│ ┌─────────────────────────────┐ │
│ │ Tu entrenamiento            │ │
│ │ Torso / Pierna              │ │
│ │ 4 días de entrenamiento     │ │
│ │     [ Elegir sesión ]       │ │
│ │       Ver mis rutinas →     │ │
│ └─────────────────────────────┘ │
│ Herramientas del Coach          │
│ [Generar rutina] [Ver progreso] │
│ [Adaptar entrenamiento]         │
│                                 │
│ ─────────────────────────────── │
│ Entrenar    Coach   Mi actividad│
└─────────────────────────────────┘
```

Esquema inicial, no datos reales. En versión objetivo, la región sobre navegación contiene el compositor y la tarjeta podrá indicar una próxima sesión concreta, solo si se conoce realmente.

### Medidas de referencia (CSS px)

| Elemento | Valor |
|---|---|
| Viewport de diseño | 390 × 844; también 390 × 667 y 320 px de ancho |
| Márgenes laterales | 20; 16 en ancho estrecho si hace falta |
| Wordmark | 140–150 ancho, aspect ratio original |
| Cuenta | 44 × 44, circular |
| CoachEyes | 128 ancho visible neutral; 112 en baja altura |
| Canvas de ojos | dimensionado por componente; con 128 visibles aprox. 162 × 103 según viewBox actual |
| Saludo | Space Grotesk 32/700, line-height 1.14–1.2; 28 en baja altura |
| Subtítulo | Manrope 15/500, line-height aprox. 1.5 |
| Separación entre regiones | 24; 16 en baja altura |
| Tarjeta | Grafito, borde sutil, radio 20, padding 16 |
| Etiqueta contextual | Manrope 13/600, Térmico o semántico según estado |
| Título tarjeta | Space Grotesk 22–23/600 |
| Metadata | Manrope 13–14, texto secundario |
| CTA principal | Button primario Cerámica, 56 alto, radio 12; ícono contextual Lucide (calendario para Elegir sesión, play para Empezar/Retomar entrenamiento) |
| Acción secundaria | Manrope 13–15/600, target 44 mínimo |
| Sugerencias | Chip, mínimo 44 alto, gap 8, wrap |
| Compositor objetivo | Radio 20, altura inicial aprox. 64, mic 44 |
| Desktop Coach | Columna centrada 560–640, referencia 600 |

Usar tokens y primitivas reales. Las cifras son referencias de composición aprobadas, no un motivo para forzar un layout rígido. Evitar texto cortado, tarjetas excesivamente altas y padding destinado únicamente a llenar espacio. Dejar aire flexible entre contenido y pie, sin crear huecos forzados.

## 4. Identidad, color y motion

- Obsidiana `#101113`, Grafito `#202226`, Cerámica `#F3F1EB`, Térmico `#FF8055`, Titanio `#929DA8`, texto secundario `#B4BBC3`; utilizar variables del proyecto.
- Una sola acción deportiva primaria en tarjeta; CTA cerámico con texto obsidiana. El térmico no es un segundo CTA sólido.
- Usar `CoachEyes` real, sin etiqueta Coach, En línea o IA debajo. No replicar el SVG ni el morph en Home. Presencia neutral con parpadeos variables y gestos contextuales breves; respetar reduced motion, visibility y viewport.
- Saludo y expresión acompañan el estado real. Alegría no significa éxito de una operación pendiente. No disparar celebración en cada render ni reiniciar animación al cambiar datos no relevantes.
- Sin imágenes de stock, mascot, glow, gradientes, glassmorphism ni efectos adicionales. Mantener wordmark oficial intacto.

## 5. Estados y prioridad de la tarjeta

La siguiente tabla fija composición y copy de referencia. Codex debe mapear los estados a contratos reales tras inspeccionar el código; no agregar estados de negocio ni umbrales de antigüedad nuevos. Una sesión que requiera cierre o recuperación tiene precedencia sobre disponibilidad de rutina. Diferenciar correctamente sesión activa, recuperable y con objetivos cumplidos pero no finalizada usando el modelo existente.

| Estado | Saludo / subtítulo | Tarjeta y acción principal | Expresión |
|---|---|---|---|
| Cargando o resolviendo sesión | Presencia tranquila / Cargando tu entrenamiento… | Skeleton de estructura estable; sin iniciar sesión | Neutral |
| Error de estado activo | No pude cargar tu entrenamiento / Volvé a intentar | Error contextual y Reintentar; no iniciar otra sesión si el estado es desconocido | Neutral o preocupación contenida |
| Sesión con objetivos cumplidos, pendiente de cierre | ¡Gran trabajo! / Completaste las series previstas | Listo para finalizar; datos confirmados; Continuar al cierre | Alegría breve |
| Sesión recuperable pendiente | Tenemos algo pendiente / Tu entrenamiento sigue guardado | Sesión pendiente; datos registrados; Continuar entrenamiento | Neutral |
| Sesión activa | Sigamos entrenando / Retomemos donde quedamos | Entrenamiento en curso; ejercicio/serie actuales si disponibles; Retomar entrenamiento | Atención |
| Sin rutinas (confirmado) | Empecemos juntos / Vamos a encontrar tu forma de entrenar | Tu punto de partida; Creemos tu primera rutina; Crear mi rutina con el Coach | Neutral |
| Una o más rutinas, sin sesión activa | ¿Entrenamos hoy? / Elegí cómo querés entrenar hoy | Tu entrenamiento; rutina real o elegí una rutina; Elegir sesión | Neutral |
| Próxima sesión confiable (objetivo) | ¿Entrenamos hoy? / Contame qué tenés en mente | Tu próxima sesión; nombre, cantidad real de ejercicios/series; Empezar a entrenar | Neutral |
| Descanso planificado confiable (objetivo) | Hoy toca recuperar / El descanso también es parte del progreso | Tu planificación; próxima sesión real; Ver próxima sesión | Relajado |

Reglas:
- No confundir sesión completa en términos de objetivos con sesión finalizada/persistida. No iniciar otra sesión por defecto ante una pendiente.
- La distinción entre activa y pendiente debe provenir de la lógica existente, no de un criterio inventado.
- Sin rutinas solo si la carga fue exitosa y la colección es realmente vacía. Manejar por separado error de rutinas, error de sesión y datos parciales; mostrar lo conocido sin afirmar lo desconocido.
- Con varias rutinas no seleccionar una arbitrariamente. Una única rutina puede aparecer por su nombre sin ser llamada próxima sesión.
- Para rutinas vacías, días no entrenables o sin ejercicios válidos, respetar validaciones existentes y ofrecer acceso a edición/selección según corresponda.
- Metadata, denominadores, cantidades, barra de progreso y ejercicio actual solo con datos reales; usar fallback textual si faltan. No confundir ordinal del ejercicio con ejercicios completados.
- Cancelar sesión requiere el flujo de confirmación existente y feedback real; no se ejecuta al tocar un acceso secundario sin confirmación.
- Estados de carga y error incluyen reintento accesible, previenen doble envío y conservan navegación disponible cuando sea seguro.

## 6. Tarjeta deportiva y selector

- La tarjeta es la única superficie deportiva protagonista; sin card dentro de card.
- Sin rutina: CTA asistido a creación real del Coach, alternativa manual visible. Si alguna capacidad no está habilitada, mostrar solo acciones válidas, priorizando el flujo funcional.
- Con rutina: reutilizar flujo existente de selección de rutina/día. Usar BottomSheet cuando sea compatible con su contrato; preservar selección de modo guiado/libre, precondiciones, feedback y prevención de sesiones duplicadas. Si hay un paso adicional real, no eliminarlo por simplificar visualmente.
- Sheet de selección: título “¿Qué entrenamos hoy?”, contexto de rutina, filas con nombre de día y metadata real, marca de selección, CTA 56 px que confirma la elección o continúa al paso real siguiente. Si hay varias rutinas, permitir elegir primero la rutina o utilizar el selector existente. Sin selección implícita que pueda disparar una sesión.
- Sesión activa: mostrar datos compactos, no repetir la pantalla Training. CTA retomar invoca recuperación actual; no recalcular temporizador ni crear sesión nueva.
- Cierre pendiente: llevar al cierre real, no simular éxito ni celebrar un nuevo récord no comprobado.

## 7. Sugerencias y compositor

### Primera implementación

Mostrar dos o tres accesos a capacidades existentes, según disponibilidad y precondiciones: Generar una rutina, Analizar mi progreso, Adaptar un entrenamiento. Texto y marca de enlace deben dejar claro que abren herramientas especializadas. Mantener acceso al hub y a todos los módulos reales. Evitar duplicar sin propósito el CTA principal; seleccionar sugerencias útiles para el estado del usuario. No convertirlas en prompts conversacionales si todavía no existe orquestador.

### Objetivo (no implementar en 02.B)

Sugerencias contextuales como “Organizá mi semana”, “¿Cómo vengo progresando?”, “Adaptá mi sesión”. Al seleccionar, iniciar conversación mediante contrato real. Compositor anclado sobre navegación, radio 20, icono teclado, texto “Decime qué necesitás…”, `VoiceMicButton` compacto 44. Texto editable y voz son alternativas equivalentes. Gestionar teclado virtual y safe areas; al enviar, transición de presencia hacia encabezado conversacional. Voz solo tras autorización explícita; sin escucha automática. Reutilizar `AudioWaveform` y estados operativos; confirmar mutaciones explícitamente. Especificar los detalles funcionales en Fase 03. No implementar grabación, servicio, memoria, orquestación ni datos ficticios en 02.B.

## 8. Responsive y scroll

Mobile-first: header y pie no deben ocultar contenido. La región central puede desplazarse de forma natural; reducir espacios y tamaño de ojos/saludo en 667 de altura sin reducir objetivos táctiles. Usar altura dinámica disponible y safe areas; evitar 100vh rígido, doble scroll o recorte de overlays. En desktop conservar composición centrada de 600 px aprox., sugerencias en wrap y sin dashboard/sidebars adicionales. No afectar ancho de otras features.

## 9. Implementación y QA

Inspeccionar `HomeContent`, `getHomeStateAction`, `CoachHubContent`, AppShell y contratos reales en la rama local. Reutilizar lógica y handlers existentes; extraer únicamente composición/presentación cuando sea necesario. Reutilizar Button, Chip, BottomSheet, Skeleton, Alert y CoachEyes. No recrear primitivas en Home. No introducir endpoint, regla de negocio, proveedor, dependencia, asset ni cambio de backend.

Criterios de aceptación:
- Fidelidad a la V2 en 390×844, 390×667, 320 px y desktop; ojos 128/112 visibles, tarjeta única, tipografía y navegación aprobadas.
- Verificar estados reales: loading, error, cero/una/múltiples rutinas, activa, recuperable, cierre pendiente y selección de modo/día. Datos parciales no producen afirmaciones inventadas.
- Retomar, cancelar con confirmación, iniciar y navegar a herramientas existentes funcionan sin regresiones. Evitar sesiones duplicadas y dobles envíos.
- Foco, teclado, reduced motion, scroll/safe areas, ausencia de overflow y recuperación tras error; no micrófono ni input global falso.
- Lint, typecheck, build, diff check, checks de proyecto y smoke tests. Separar QA manual real de revisión de código/SSR. Mantener laboratorio aislado en producción y pendientes previos de QA registrados.
- Actualizar `docs/design-migration.md` y `docs/PROJECT-STATUS.md`; registrar implementación pendiente de aprobación visual. Commit sugerido tras revisión: `feat(design): implement contextual coach home`.

## 10. Decisiones diferidas

Orquestación global del Coach (integrada en `03.C.1–03.C.5`; acceso de historial `History` en header derecho habilitado bajo `NEXT_PUBLIC_GLOBAL_COACH_ENABLED=true`, ver [`06-coach-history.md`](06-coach-history.md)), voz global, próxima sesión automática, día de descanso confiable, continuidad del temporizador fuera de Training, suscripciones y Production Readiness. No cerrar estas dependencias mediante diseño o datos simulados. Mantener el alcance de cada fase estrictamente alineado con funciones reales existentes.
