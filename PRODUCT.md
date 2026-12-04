# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

Entrenate está dirigido principalmente a personas principiantes o con poca experiencia en entrenamiento de fuerza e hipertrofia, sin excluir a personas intermedias o avanzadas.

El Coach debe reducir la complejidad deportiva percibida con lenguaje claro, cercano y guiado, y sus sugerencias contextuales cumplen una función educativa y conversacional. Debe ser suficientemente simple para quien recién empieza y suficientemente sólido para personas con años de entrenamiento. Su uso principal ocurre desde el teléfono, incluso durante una sesión real en el gimnasio. La claridad y facilidad de uso también deben contemplar a adultos mayores.

## Product Purpose

Entrenate permite organizar rutinas, ejecutar entrenamientos, registrar series y consultar la actividad, el historial y el progreso dentro de una experiencia continua.

El MVP busca que una persona pueda utilizar Entrenate como herramienta principal para registrar entrenamientos reales y construir un historial confiable.

Sobre esa base de datos reales, Entrenate evolucionará hacia una capa inteligente denominada **Entrenate Coach**, capaz de analizar el contexto, progreso y planificación del usuario para ofrecer asistencia personalizada.

Las capacidades de Entrenate Coach se incorporan incrementalmente y no deben presentarse como disponibles antes de estar implementadas.

Su especificación y roadmap se encuentran en `docs/coach.md`.

## Positioning

El diferencial actual es la continuidad completa del entrenamiento:

`rutina → sesión guiada o libre → historial → actividad → progreso`

Entrenate evita fragmentar este recorrido en herramientas separadas. La experiencia mobile-first está pensada para el uso real dentro del gimnasio, con baja fricción, lectura rápida y recuperación del contexto del usuario.

La evolución del producto busca extender esta continuidad con inteligencia contextual. Entrenate Coach no se plantea como un chatbot genérico, sino como una capa capaz de utilizar los datos reales del entrenamiento para analizar, explicar, recomendar y, progresivamente, asistir en la planificación y adaptación.

## Operating Context

- Uso prioritario desde teléfonos móviles durante entrenamientos de fuerza e hipertrofia.
- Interacciones breves entre series, con atención limitada y necesidad de lectura inmediata.
- Creación y administración de rutinas con días, ejercicios, series, repeticiones, RIR, descanso y notas.
- Dos formas de registrar una sesión: modo guiado y carga libre.
- Continuidad de sesiones activas y borradores de rutinas ante navegación, cierre o interrupciones razonables.
- Consulta posterior de historial, actividad y progreso.
- Las futuras capacidades inteligentes deben utilizar este contexto existente en lugar de obligar al usuario a volver a describir manualmente su situación en cada interacción.

## Capabilities and Constraints

### Current product capabilities

- Autenticación, recuperación de contraseña y perfil de entrenamiento.
- Catálogo de ejercicios con búsqueda, filtros, imágenes y demostraciones técnicas cuando existen.
- Creación, edición y consulta de rutinas.
- Sesiones de entrenamiento guiadas o de carga libre, con registro de peso, repeticiones y RIR.
- Descanso local durante el modo guiado.
- Recuperación de sesiones activas sin crear sesiones concurrentes.
- Historial, calendario de actividad y seguimiento del progreso basados en datos reales.
- Capacidades implementadas de **Entrenate Coach** (ver estado real en `docs/PROJECT-STATUS.md`): Progress Coach, Routine Planner, Adaptive Training y Live Coach V1 en Training e Historial (voz STT/TTS + texto, consultas determinísticas, acciones pendientes confirmables y resumen post-sesión).
- El backend conserva las reglas centrales del dominio; el frontend no debe inventar contratos ni métricas.

### Future intelligent capabilities

Entrenate Coach incorporará progresivamente capacidades adicionales como:

- conversación global unificada fuera de los módulos aislados e historial persistente de conversaciones;
- adaptación conservadora ante molestias o restricciones, sin realizar diagnóstico médico (V3.1);
- orientación nutricional general vinculada al entrenamiento (V4);
- insights proactivos globales más allá de la sesión activa (V5);
- evolución opcional de experiencia por voz (p. ej. manos libres consciente, streaming STT, preferencias ampliadas de voz/háptica).

Estas capacidades están definidas por versiones en `docs/coach.md` y sus dependencias se registran en `docs/design-migration.md`.

Documentarlas no implica que estén disponibles actualmente.

### Current exclusions

El producto actual no incluye todavía:

- Coach conversacional global multi-módulo ni historial persistente de conversaciones;
- adaptación por molestias y restricciones (V3.1);
- nutrición inteligente (V4);
- Proactive Coach global (V5);
- funciones sociales y tarjetas compartibles;
- pagos, facturación ni flujo de suscripción implementado (aunque conceptualmente el modelo comercial aprobado es suscripción premium con prueba, sin freemium permanente; duración, precios y contratación no están especificados ni implementados);
- wearables;
- gimnasios;
- gestión de clientes por entrenadores.

Las capacidades futuras deben habilitarse únicamente a medida que cada versión sea especificada, implementada y validada.

## Entrenate Coach

**Entrenate Coach** es la capa inteligente central del producto (**Coach First**, **Voice First, no Voice Only**).

No es una mascota con cuerpo, personaje animado ni avatar de robot. Posee una presencia expresiva sobria e integrada al sistema visual de Entrenate mediante **dos ojos vivos cerámicos**, acompañando al usuario durante el entrenamiento y la planificación con la filosofía **Menos celular. Más entrenamiento.**

Su objetivo es utilizar progresivamente información como:

- perfil del usuario;
- objetivo;
- nivel de experiencia;
- equipamiento;
- rutinas;
- planificación;
- sesiones realizadas;
- series;
- RIR;
- historial;
- progreso;

para ofrecer asistencia contextual.

El principio arquitectónico y de producto es:

`datos reales → reglas/motores → decisión estructurada → interacción y explicación`

Un modelo de lenguaje puede participar en interpretación y conversación, pero no debe convertirse por sí solo en la fuente de verdad de las decisiones de entrenamiento ni evitar las reglas normales del producto.

La definición detallada, límites, seguridad y roadmap de Entrenate Coach se encuentran en:

`docs/coach.md`

## Brand Commitments

- El nombre del producto es **Entrenate**.
- La comunicación utiliza español rioplatense natural, claro y directo.
- La personalidad debe sentirse atlética, inteligente, humana, precisa, moderna, sobria, premium y muy fácil de usar.
- La identidad debe surgir de la marca, el sistema visual, la tipografía, el color, el movimiento, la interacción, los datos y la claridad.
- Entrenate Coach forma parte central de esta misma identidad mediante dos ojos vivos cerámicos, sin introducir una mascota con cuerpo, robot, anime ni estética separada del producto.
- Las demostraciones de ejercicios pueden usar una figura humana neutral, sin identidad ni rostro reconocible, exclusivamente para explicar el movimiento.
- Evitar una identidad cyberpunk, gaming, SaaS genérica, basada en glassmorphism excesivo, en superficies anidadas o en recursos decorativos recurrentes.

## Evidence on Hand

- Especificación funcional del MVP: `docs/spec.md`.
- Sistema visual y tokens vigentes: `docs/design-system.md`.
- Arquitectura frontend: `docs/frontend-architecture.md`.
- Especificación y roadmap de Entrenate Coach: `docs/coach.md`.
- Estado actual de implementación: `docs/PROJECT-STATUS.md`.
- Implementación real del frontend autenticado: `frontend/src/`.
- Contratos y reglas reales del backend: `backend/src/`.
- Master oficial de marca: `frontend/public/brand/entrenate-wordmark-master.png`.
- Assets actuales de demostraciones de ejercicios: `frontend/public/exercises/v2/`.
- Referencia maestra del modelo técnico neutral: `frontend/public/exercises/v2/_master/neutral-exercise-model-v1-master.png`.
- No hay evidencia aprobada de testimonios, clientes, benchmarks comerciales, precios o capacidades inteligentes todavía no implementadas; no deben fabricarse.

## Product Principles

1. Mantener la continuidad del usuario a través de todo el recorrido de entrenamiento.
2. Hacer que registrar durante una sesión real sea rápido, claro y confiable.
3. Mostrar solo capacidades, datos y estados que existan realmente.
4. Servir a distintos niveles de experiencia sin volver compleja la operación básica.
5. Preparar datos consistentes para evoluciones futuras sin anticipar funcionalidades ni arquitectura innecesaria.
6. Construir las capacidades inteligentes sobre datos reales y reglas explícitas, no sobre respuestas libres de un modelo.
7. Introducir Entrenate Coach de manera incremental, manteniendo claramente separado lo implementado de lo planificado.
8. Mantener al usuario en control de los cambios importantes propuestos por sistemas inteligentes.

## Accessibility & Inclusion

- Diseño mobile-first con prioridad operativa en pantallas pequeñas.
- Controles táctiles cómodos, foco visible, contraste suficiente y controles semánticos.
- Jerarquía, copy y tamaños legibles para personas con distintos niveles de experiencia y para adultos mayores.
- Las acciones y estados no deben depender exclusivamente del color, de iconos sin texto ni de conocimientos técnicos de entrenamiento.
- Las recomendaciones inteligentes deben explicar suficientemente su intención y no depender exclusivamente de indicadores visuales ambiguos.

## Coach product placement

Entrenate Coach is the central intelligent experience of Entrenate (**Coach First** · **Voice First, no Voice Only**).

- **Approved target navigation (`Inteligencia en movimiento`):** three primary destinations in order — **Entrenar · Coach · Mi actividad** — with **Coach** as the initial destination (replacing a separate Home tab), and account/profile access from the header.
- **Current runtime implementation:** still runs the Acero Térmico V5 5-destination shell (`Inicio · Rutinas · Coach · Progreso · Ejercicios`) with Coach Hub at `/coach` until the scheduled shell migration phase in `docs/design-migration.md`.
- Current implemented Coach capabilities (source of truth: `docs/PROJECT-STATUS.md`):
  - Progress Coach
  - Routine Planner
  - Adaptive Training
  - Live Coach V1 (in Training and History)
- Planned Coach capabilities:
  - Unified global conversational Coach and persistent conversation history
  - Discomfort & Restrictions (V3.1)
  - Nutrition Coach (V4)
  - Global Proactive Coach (V5)
- Planned capabilities must not expose functional flows before implementation.
- Unavailable capabilities may appear only as clearly disabled / coming soon entries when justified.
- Coach shares the canonical **Inteligencia en movimiento** visual system (`DESIGN.md`, progressively replacing Acero Térmico V5) and does not introduce a separate visual identity.