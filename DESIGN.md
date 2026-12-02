---
name: Entrenate — Inteligencia en movimiento
description: Plataforma deportiva inteligente, premium y mobile-first; Coach First, Voice First, precisión operativa y presencia expresiva.
colors:
  background: "#101113"
  surface: "#191B1E"
  surface-elevated: "#202226"
  surface-interactive: "#26292D"
  surface-active: "#30343A"
  technical-white: "#F3F1EB"
  primary: "#F3F1EB"
  primary-foreground: "#101113"
  primary-pressed: "#CBC9C3"
  thermal-accent: "#FF8055"
  text-primary: "#F3F1EB"
  text-secondary: "#B4BBC3"
  text-muted: "#929DA8"
  border: "#383C42"
  border-strong: "#555B63"
  border-control: "#707680"
  focus: "#FF8055"
  success: "#62C98A"
  warning: "#E8B95B"
  error: "#F07178"
  info: "#82AFC5"
typography:
  timer:
    fontFamily: "Space Grotesk, system-ui, sans-serif"
    fontSize: "4rem"
    fontWeight: 700
    lineHeight: 1.05
    letterSpacing: "normal"
  display:
    fontFamily: "Space Grotesk, system-ui, sans-serif"
    fontSize: "2.5rem"
    fontWeight: 700
    lineHeight: 1.1
    letterSpacing: "normal"
  headline:
    fontFamily: "Space Grotesk, system-ui, sans-serif"
    fontSize: "2rem"
    fontWeight: 700
    lineHeight: 1.15
    letterSpacing: "normal"
  title:
    fontFamily: "Space Grotesk, system-ui, sans-serif"
    fontSize: "1.375rem"
    fontWeight: 600
    lineHeight: 1.3
    letterSpacing: "normal"
  body:
    fontFamily: "Manrope, system-ui, sans-serif"
    fontSize: "0.9375rem"
    fontWeight: 400
    lineHeight: 1.6
    letterSpacing: "normal"
  conversation:
    fontFamily: "Manrope, system-ui, sans-serif"
    fontSize: "1rem"
    fontWeight: 500
    lineHeight: 1.6
    letterSpacing: "normal"
  label:
    fontFamily: "Manrope, system-ui, sans-serif"
    fontSize: "0.875rem"
    fontWeight: 600
    lineHeight: 1.4
    letterSpacing: "normal"
  metadata:
    fontFamily: "Manrope, system-ui, sans-serif"
    fontSize: "0.8125rem"
    fontWeight: 500
    lineHeight: 1.5
    letterSpacing: "normal"
rounded:
  small: "8px"
  medium: "12px"
  large: "16px"
  container: "20px"
  overlay: "24px"
  full: "9999px"
spacing:
  1: "4px"
  2: "8px"
  3: "12px"
  4: "16px"
  5: "20px"
  6: "24px"
  8: "32px"
  10: "40px"
  12: "48px"
  16: "64px"
components:
  button-primary:
    backgroundColor: "{colors.primary}"
    textColor: "{colors.primary-foreground}"
    typography: "{typography.label}"
    rounded: "{rounded.medium}"
    padding: "12px 20px"
    height: "48px"
  button-secondary:
    backgroundColor: "{colors.surface-elevated}"
    textColor: "{colors.text-primary}"
    typography: "{typography.label}"
    rounded: "{rounded.medium}"
    padding: "12px 20px"
    height: "48px"
  input:
    backgroundColor: "{colors.surface-interactive}"
    textColor: "{colors.text-primary}"
    typography: "{typography.conversation}"
    rounded: "{rounded.medium}"
    padding: "0 16px"
    height: "52px"
  chip-active:
    backgroundColor: "{colors.primary}"
    textColor: "{colors.primary-foreground}"
    typography: "{typography.label}"
    rounded: "{rounded.full}"
    padding: "0 16px"
    height: "44px"
  card-functional:
    backgroundColor: "{colors.surface-elevated}"
    textColor: "{colors.text-primary}"
    rounded: "{rounded.large}"
    padding: "16px"
  nav-floating:
    backgroundColor: "{colors.surface-elevated}"
    textColor: "{colors.text-muted}"
    rounded: "{rounded.container}"
    padding: "4px"
    height: "64px"
---

# Design System: Entrenate — Inteligencia en movimiento

**Estado:** Especificación visual canónica aprobada conceptualmente para reemplazar progresivamente a **Acero Térmico V5**. La implementación en código ocurre por fases controladas y registradas en [`docs/design-migration.md`](docs/design-migration.md) y [`docs/PROJECT-STATUS.md`](docs/PROJECT-STATUS.md). Este documento no declara funcionalidades ni fases como implementadas.

- **Creative North Star:** Inteligencia en movimiento.
- **Product North Star:** Menos celular. Más entrenamiento.
- **Principios:** Coach First · Voice First (no Voice Only) · Athletic · Intelligent · Human · Premium.

## 0. Autoridad, alcance y migración

`DESIGN.md` es la especificación visual canónica de Entrenate bajo la dirección **Inteligencia en movimiento**. [`docs/design-system.md`](docs/design-system.md) actúa como contrato de implementación frontend y no como una segunda autoridad visual. [`docs/design-migration.md`](docs/design-migration.md) registra el inventario de auditoría, plan de fases, dependencias y riesgos. [`PRODUCT.md`](PRODUCT.md) define producto y semántica; [`docs/coach.md`](docs/coach.md) conserva alcance, reglas de seguridad y roadmap de capacidades; [`docs/PROJECT-STATUS.md`](docs/PROJECT-STATUS.md) informa estado real de implementación; [`docs/agent-workflow.md`](docs/agent-workflow.md) establece validación. [`AGENTS.md`](AGENTS.md) apunta a estas fuentes sin replicar sus reglas.

La migración desde Acero Térmico V5 es incremental. Mantener rutas funcionales, datos, autenticación, recuperación de sesiones, temporizador, validación, acciones pendientes, confirmaciones, autorización, manejo de errores y contratos API. No cambiar backend, proveedores, motores ni reglas de negocio en tareas visuales. No implementar futuras capacidades por el solo hecho de estar ilustradas aquí. Registrar dependencias y resolverlas en el frente funcional correspondiente. No mostrar controles de capacidades inexistentes como operativos.

Los prototipos previos de exploración no son código de producción ni datos reales. Conservar el asset oficial del wordmark y los assets técnicos del catálogo. No copiar marcas aproximadas, datos de ejemplo ni validaciones improvisadas. El modelo comercial aprobado conceptualmente es suscripción premium con prueba, sin freemium permanente; duración, precios, cobros, acceso tras vencimiento y contratación no están especificados por este documento ni implementados.

El frontmatter YAML preserva exclusivamente el esquema compatible con las herramientas del repositorio (`colors`, `typography`, `rounded`, `spacing`, `components` con sus 8 propiedades soportadas). Los tokens de motion, sombras, bordes, foco y reglas de iconografía viven en el cuerpo de este documento y en el sidecar `.impeccable/design.json` cuando se actualice en Fase 01.

## 1. Dirección creativa e identidad

Entrenate es un instrumento deportivo inteligente que acompaña al usuario. El Coach es el centro del producto, no una pestaña de IA agregada a un tracker. Permitir hablar, escribir, seleccionar y operar manualmente. Las funcionalidades de entrenamiento son accesibles por navegación directa y por asistencia contextual cuando exista soporte real. El objetivo es reducir fricción, especialmente durante una sesión real.

Carácter: atlético, preciso, natural, cercano, oscuro, sobrio y premium. La composición utiliza contraste, jerarquía, espacio y datos; no depende de fotos de gimnasio, decoración tecnológica, degradados, glow, halos, glassmorphism, gamer UI, avatares de robots, anime, GymBro, destellos de IA ni ilustraciones recurrentes. El Coach posee presencia propia mediante dos ojos vivos cerámicos, no una mascota con cuerpo.

El wordmark oficial sigue siendo `frontend/public/brand/entrenate-wordmark-master.png`; no redibujarlo ni sustituirlo por una muestra tipográfica. El color exacto del asset existente puede diferir del nuevo token: no recolorearlo sin revisión explícita.

Tono en español rioplatense natural, claro, directo y motivador sin exceso. Evitar mensajes corporativos, gritos, felicitaciones automáticas y presión para entrenar. Un solo propósito principal por contexto; permitir alternativas accesibles.

## 2. Paleta cromática y tipografía

### 2.1 Colores y semántica

| Rol | Token | Hex | Uso |
|---|---|---|---|
| Background / Obsidiana | `background` | `#101113` | Lienzo oscuro principal |
| Surface | `surface` | `#191B1E` | Agrupación funcional pasiva |
| Surface Elevated / Grafito | `surface-elevated` | `#202226` | Propuestas, tarjetas, overlays |
| Surface Interactive | `surface-interactive` | `#26292D` | Inputs, mensajes del usuario, controles |
| Surface Active | `surface-active` | `#30343A` | Selección y estado activo |
| Cerámica / Primary | `technical-white` / `primary` | `#F3F1EB` | Ojos, texto principal, métricas y CTA |
| Primary Foreground | `primary-foreground` | `#101113` | Contenido e iconos sobre CTA cerámico |
| Primary Pressed | `primary-pressed` | `#CBC9C3` | Estado presionado de CTA cerámico |
| Thermal Accent / Focus | `thermal-accent` / `focus` | `#FF8055` | Señal de marca, foco, escucha, datos protagonistas |
| Text Primary | `text-primary` | `#F3F1EB` | Texto principal |
| Text Secondary | `text-secondary` | `#B4BBC3` | Texto secundario |
| Titanium / Text Muted | `text-muted` | `#929DA8` | Metadatos y referencias |
| Border | `border` | `#383C42` | Separación discreta |
| Border Strong | `border-strong` | `#555B63` | Bordes de controles cuando aportan significado |
| Border Control | `border-control` | `#707680` | Bordes de campos editables (`Input` / `PasswordInput`) sobre Interactive |
| Success | `success` | `#62C98A` | Éxito confirmado o mejora respaldada |
| Warning | `warning` | `#E8B95B` | Atención |
| Error | `error` | `#F07178` | Error o alerta |
| Info | `info` | `#82AFC5` | Información neutral |

Usar tokens semánticos y no colores dispersos por feature. Cerámica es el color de acción primaria; térmico es acento funcional, no fondo de grandes superficies. Excepción aprobada: botón circular de captura de audio activo. Los ojos mantienen cerámica. Los estados no dependen exclusivamente del color. Verificar contraste de texto, iconos, foco y estados en combinaciones reales, no solo colores aislados. Los bordes de baja intensidad no deben ser la única señal para identificar un control. Conservar temporalmente aliases CSS existentes solo si son necesarios durante la migración; auditar referencias antes de retirar `steel` (`--steel`) y otros tokens legacy.

### 2.2 Tipografía

**Space Grotesk** reemplaza a Raleway para identidad, títulos principales, métricas y temporizadores (pesos soportados hasta `700`; no usar peso `800`). **Manrope** se mantiene para conversación, texto, navegación, labels y controles (pesos `400`, `500`, `600`, `700`). No usar fuentes alternativas como nuevo estándar.

| Rol | Familia | Tamaño / peso |
|---|---|---|
| Temporizador | Space Grotesk | 64–80 px / 700 |
| Métrica protagonista | Space Grotesk | 40–56 px / 700 |
| Métrica operativa | Space Grotesk | 28–36 px / 600–700 |
| Hero | Space Grotesk | 32 px / 700 |
| Título de página | Space Grotesk | 28 px / 600 |
| Título de sección | Space Grotesk | 22 px / 600 |
| Título de componente | Manrope | 18 px / 700 |
| Conversación | Manrope | 16 px / 400 (énfasis 600–700), interlineado 1.6 |
| Cuerpo | Manrope | 15 px / 400–500 |
| Botones | Manrope | 14–16 px / 600 |
| Labels | Manrope | 14 px / 600 |
| Metadatos | Manrope | 13 px / 500 |
| Navegación | Manrope | 13 px / 600 |

Texto funcional mínimo de 13 px. Evitar mayúsculas generalizadas; reservarlas para pequeños indicadores si corresponde. Números comparables con cifras tabulares cuando la fuente lo permita; unidades secundarias pero visibles; adaptar ancho y tamaño para valores largos. Formato local es-AR: `102,5 kg`, `8.450 kg`. La escala se adapta a pantalla y tamaño de texto accesible sin truncar información crítica.

## 3. Identidad expresiva del Coach

Dos círculos iguales de color cerámico (`#F3F1EB`) en neutral. Separación aproximada del 28% del diámetro (20/72 en la referencia aprobada). Sin pupilas, boca, cuerpo, micro-elementos ornamentales externos (sin globos de pensamiento ni focos/bombillas), contornos ornamentales, sombras ni glow. Escalas: hero, presencia compacta, navegación; los tamaños exactos por pantalla se validarán en su especificación. El símbolo estático en navegación debe conservar reconocimiento y nombre accesible «Coach». No repetir texto «Coach» debajo de los ojos en la presencia hero.

| Expresión | Geometría / gesto | Contexto |
|---|---|---|
| Neutral | Dos círculos iguales | Presencia ambiental |
| Atención | Apertura vertical suave | Escucha |
| Concentración | Ojos entrecerrados, cápsulas | Trabajo real en curso |
| Curiosidad | Asimetría e inclinación | Aclaración |
| Intensidad | `><`, puntas redondeadas | Motivación breve y segura |
| Alegría | Arcos convexos, sonrisa ocular | Satisfacción/logro |
| Sorpresa | Expansión de mirada | Resultado inesperado real |
| Relajado | Ojos bajos y suavemente comprimidos | Descanso |
| Preocupación | Inclinación o forma contenida | Dificultad, sin dramatizar |

Separar expresión emocional de estado operativo. La geometría, gestualidad (mirada, parpadeo, inclinación, asentimiento) y reactividad (voz/eventos reales) son capas combinables. Transformar las formas con continuidad orgánica, no intercambiar iconos bruscamente. Regresar a neutral después de gestos breves. No utilizar celebraciones cíclicas ni motivar a continuar cuando existe una señal de dolor o riesgo. Mantener comunicación textual de estados y movimiento reducido. No inventar emoción, atención o actividad del sistema cuando no existe una operación real.

## 4. Geometría, superficies y espaciado

Precisión orgánica: formas firmes, esquinas suavizadas, círculos reservados para ojos, micrófono, avatar y elementos cuya semántica lo justifica.

- **Radios:** `8 px` controles compactos (`small`); `12 px` botones, inputs y controles (`medium`); `16 px` grupos y cards (`large`); `20 px` contenedores destacados, compositor y navegación (`container`); `24 px` overlays (`overlay`); `9999px` círculos y chips (`full`).
- **Escala de espaciado:** `4`, `8`, `12`, `16`, `20`, `24`, `32`, `40`, `48` y `64 px`. Margen móvil inicial `20 px` (a 390 px de ancho, área útil 350 px). Padding normal de card `16 px`; separación entre secciones `32 px` y entre bloques `24 px`.

Tres composiciones: contenido abierto (conversación, títulos, ojos); superficie funcional (propuestas, rutina, resumen y controles agrupados); superficie inmersiva (escucha, confirmación compleja, técnica). Usar profundidad tonal, no anidar tarjetas arbitrariamente. Bordes de 1 px discretos; foco térmico visible de 2 px (`#FF8055`), con separación adecuada. Sombras solo para capas reales como overlays, menús o diálogos; sin blur ornamental. Conservar el valor existente de sombra (`0 12px 28px rgba(0, 0, 0, 0.28)`) si funciona hasta revisar el resultado.

Objetivos táctiles al menos `44 × 44 px`; estándar `48 px`; acciones operativas importantes `56–64 px`. Micrófono inmersivo `76 px`. Adaptar selectores estrechos para no incumplir el objetivo táctil. Respetar safe areas, teclado, zoom y scroll; probar `390×667`, `390×844`, pantallas más pequeñas y desktop. Usar espacio con propósito: evitar áreas vacías sin función y no llenar cada espacio con decoración.

## 5. Botones, acciones e iconografía

| Variante | Tratamiento |
|---|---|
| Primary | Cerámica sólida (`#F3F1EB`), texto e icono obsidiana (`#101113`), pressed `#CBC9C3` |
| Secondary | Grafito (`#202226`), borde sutil (`#383C42` / `#555B63`), texto cerámico, acento térmico compacto cuando tenga sentido |
| Outline | Transparente, borde definido (`#555B63`), texto cerámico |
| Ghost | Neutral, sin contenedor dominante |
| Destructive | Rojo semántico (`#F07178`), superficie tenue y borde de error; nunca térmico |

Tamaños: `sm` 44 px, `md` 48 px, `lg` 56 px, `xl` 64 px; radio `12 px`; texto Manrope 600, iconos `18–22 px`, gap `8 px`. Estados: normal, hover, pressed, focus, loading, success y disabled. Feedback inmediato sin declarar éxito antes de la operación real. Evitar duplicación de solicitudes; conservar nombre accesible, `disabled` y recuperación de error. Animación de presión escala aproximada `0,98` con transición `120–180 ms` (sin animación con movimiento reducido).

**Lucide React** para iconografía funcional. Ojos exclusivos para el Coach; no robot, cerebro ni destellos. Sugerencias conversacionales: chips con borde que disparan una consulta. Acciones rápidas: controles rectangulares para tareas específicas. Selectores: modifican valores, no confundir con acciones persistentes. Confirmación cerámica rectangular, micrófono circular, ojos como identidad; cada elemento con una responsabilidad.

Acciones del Coach que mutan datos: previsualizar entidad, valores, alcance y efectos; revisar/corregir/cancelar; confirmar explícitamente por tacto o voz si existe soporte; bloquear duplicados; mostrar éxito solo tras respuesta autoritativa. Mantener controles de sesión disponibles y no reiniciar descanso hasta registro real cuando el flujo así lo requiere.

## 6. Inputs y controles de selección

Inputs generales: altura `52 px`, radio `12 px`, padding horizontal `16 px`, Manrope `16 px`, labels visibles `14/600`, ayuda `13 px`, superficie Interactive (`#26292D`), borde `border-control` (`#707680`) y foco térmico `#FF8055` sin halo ni salto de layout. Estados: normal, completo, foco, error, disabled y solo lectura. Error cercano al campo, conservar valor; teclado adecuado y foco visible. Búsqueda con icono y filtros solo cuando corresponde.

Controles numéricos deportivos: valor protagonista con unidad, botones `−/+` de al menos `48 px`, edición directa opcional y ajustes discretos contextualizados. Incremento de carga depende del ejercicio/equipamiento y reglas reales; no imponer `2,5 kg` globalmente. Mostrar anterior y prescripción diferenciados de valores registrados. Copiar la última serie genera un borrador, nunca un registro automático. Repeticiones, RIR y otros límites deben ajustarse a contratos existentes; permitir omitir RIR solo si el dominio lo permite. Sin valores inventados. Preservar borradores al interrumpir.

Patrones: segmented control para pocas opciones (contraste, texto y marca térmica); selection cards para decisiones explicadas; chips multiselección cerámicos con check; selector semanal con días y frecuencia (mantener posibilidad de frecuencia sin días específicos); duración con presets y ajuste preciso; toggles para preferencias binarias; bottom sheet para listas extensas con búsqueda, filtros y confirmación accesible. Selección perceptible sin depender del color. Los sliders se reservan para exploración o magnitudes donde la precisión no sea crítica.

Prioridad: no preguntar lo que ya se sabe, no hacer escribir lo seleccionable y ofrecer voz como alternativa, nunca como obligación. El Coach solicita solo información necesaria y presenta propuestas editables. Modo operativo con controles grandes; modo gestión con densidad mayor y jerarquía clara. No reemplazar reglas del backend con validaciones visuales propias.

## 7. Navegación

Tres destinos principales, en orden: **Entrenar · Coach · Mi actividad**. **Coach** es el destino inicial y reemplaza el concepto de Inicio separado. **Entrenar** agrupa próxima sesión, entrenamiento guiado/libre, rutinas, planificación y acceso a catálogo. **Mi actividad** agrupa resumen, calendario, historial, progreso y récords cuando existan. Perfil y cuenta desde encabezado, no nueva pestaña.

Bottom Nav variante A (equilibrada): Grafito (`#202226`), radio `20 px`, área interactiva ~`64 px` más safe area, iconos Lucide `24 px`, ojos cerámicos en Coach, etiquetas Manrope `13/600`, marcador térmico `20×2 px`, seleccionado cerámico / inactivo titanio (`#929DA8`). No hacer Coach un gran botón circular que se confunda con el micrófono. Desktop: barra lateral con los mismos tres destinos y espacio de trabajo adaptado, sin estirar innecesariamente la UI móvil.

- **Nivel 1:** destinos principales con navegación visible.
- **Nivel 2:** detalle y gestión con navegación de regreso.
- **Nivel 3:** Training inmersivo, voz cuando requiera concentración, onboarding, confirmaciones complejas; sin navegación que interfiera. Compositor prioritario con teclado abierto.

La conversación pertenece a Coach, no a un módulo externo. Acceso directo a consultas y detalles cuando el usuario lo solicita, pero responder en contexto si basta con la respuesta.

**Active Session Bar:** propuesta de recuperación persistente fuera de Training, por encima de la navegación, con estado, sesión/ejercicio/serie y `Retomar`; tiempo si el estado disponible lo permite. Salir de Training no finaliza sesión ni reinicia descanso. Usar fuente de estado autoritativa; verificar persistencia al navegar, recargar e interrumpir. No crear sesiones duplicadas. Conservar contexto, borradores y posición cuando sea viable. La definición de rutas/redirects, deep links y destino post-autenticación se coordina durante la migración sin borrar rutas existentes precipitadamente.

## 8. Sistema conversacional

Conversación orientada a resolver: `conversar → revisar → resolver`. Home se transforma en conversación mediante transición de presencia (ojos grandes pasan a encabezado compacto). El compositor mantiene continuidad. No duplicar módulos internos de Coach como asistentes separados.

- **Usuario:** burbuja alineada a la derecha, superficie Interactive, radio `16 px`, ancho hasta `85%`, Manrope `16 px`, interlineado `1.6`; mensajes de voz muestran transcripción y origen/duración si existe.
- **Coach:** respuesta abierta, ojos compactos al inicio de intervención cuando aportan identidad, sin etiqueta visual redundante; nombre accesible siempre. Separación entre turnos `24 px`. Iconos de copiar/reproducir solo si funcionan. Tarjetas Grafito, radio `16/20 px`, sin decoración.

Siete patrones: (1) respuesta textual directa; (2) métrica con fecha, unidad y contexto; (3) análisis con conclusión y evidencia/gráfico; (4) propuesta de rutina/adaptación resumida y detalle revisable; (5) aclaración con selector o respuesta libre; (6) confirmación con cambio antes/después, alcance, revisión y cancelación; (7) resultado real con continuidad. No convertir todo en tarjetas. No hacer propuestas extensas imposibles de revisar en mobile.

Estados: procesando (mensaje veraz), respondiendo, necesita información, espera confirmación, ejecutando, completado, interrumpido, error. Mantener contenido recibido, reintentar/cancelar según seguridad, actualizar propuesta desactualizada. No simular trabajo con textos o porcentajes inventados. En error no asegurar que nada cambió si el resultado es desconocido: verificar estado. No repetir acciones ya ejecutadas. Mantener scroll del usuario, indicar nuevo contenido y no arrastrarlo si lee más arriba.

Compositor: Grafito, radio `20 px`, entrada por texto o voz, botón circular `44 px` que cambia a envío al escribir; estados escucha, proceso, reproducción, confirmación y recuperación. 2–3 sugerencias contextuales, sin capacidades inexistentes. Coach normal: conversación, planificación y análisis. Live Coach: misma presencia, respuestas operativas breves, sin historial de mensajes dominante durante Training. Historial de conversaciones y nueva conversación como evolución futura sujeta a soporte y políticas de persistencia; no asumir memoria entre sesiones ni retención de audio.

## 9. Experiencia visual por voz

Voice First, no Voice Only. En conversación, voz integrada al compositor. Durante Training, integrada a la pantalla operativa; reservar overlays para consultas complejas. Mantener ejercicio, serie, progreso y temporizador relevantes visibles. Modelo principal: tocar para iniciar captura, tocar para terminar y enviar; cancelar captura descarta audio no enviado. Manos libres/detección de turnos como evolución opcional con activación consciente, no por defecto.

- **Micrófono circular:** `44 px` compacto, `56 px` principal, `76 px` inmersivo.
  - Disponible: cerámico (`#F3F1EB`) con icono oscuro (`#101113`).
  - Escucha: térmico (`#FF8055`) con stop, indicador explícito de micrófono activo y duración si disponible.
  - Procesamiento: Grafito, estado veraz y cancelación cuando proceda.
  - Reproducción: Grafito, stop cerámico.
  - Confirmación: propuesta visible, botón explícito y alternativa verbal soportada.
  - Error: reintento y texto/manual.
- Separar detener reproducción, cancelar captura, cancelar propuesta y confirmar. Detener reproducción no cancela una mutación ya confirmada.

Onda sonora: barras verticales redondeadas, térmica al captar voz del usuario, cerámica al reproducir Coach; altura vinculada a audio real cuando exista soporte, no animación que simule captura activa sin micrófono. Ojos reactivos a voz/eventos con forma emocional independiente. Transcripción parcial solo si se dispone de streaming real; mensaje transcrito después de hablar; en Training mostrar datos estructurados primero y transcripción expandible. Correcciones visibles antes de confirmar. Aclarar peso total vs por lado/mancuerna conforme a semántica real.

Experiencia ideal: `tocar → hablar → revisar/confirmar → descansar` cuando un registro exitoso lo permita. Alternativas: repetir última serie como borrador, carga manual y texto. Permiso denegado, ruido, sin conexión, interrupción de audio, modo silencioso y TTS fallido deben conservar una vía funcional. No prometer registro offline ni retención de audio/solicitudes sin soporte. Micrófono solo autorizado, indicador de escucha inequívoco.

Preferencias propuestas (sujetas a soporte funcional): Conversacional, Equilibrado (recomendado inicialmente), Silencioso; feedback háptico opcional y transcripciones visibles/expandibles. Texto indispensable y datos de confirmación siempre accesibles. Haptics breves para captura, registro exitoso y descanso en dispositivos compatibles. Sin pitidos permanentes ni efectos gamer. Convivencia con música y auriculares según dispositivo. Implementar exclusivamente preferencias disponibles o aprobar dependencia funcional antes.

## 10. Métricas y visualización de datos

El Coach interpreta; los datos respaldan; el usuario decide. Space Grotesk para valores; Manrope para unidades y labels. Cerámica para valor principal, térmico para serie protagonista, titanio/grafito para comparación. Verde (`#62C98A`) mejora comprobada, ámbar (`#E8B95B`) atención, rojo (`#F07178`) error/alerta. Una disminución no es necesariamente negativa (descarga, cambio de objetivo o repeticiones). No juzgar volumen sin contexto.

Patrones:
- **Evolution Chart:** línea de `2–2,5 px`, puntos reales, referencias de `~1 px`, períodos y ejes claros.
- **Comparison Chart:** barras desde cero, referencia neutra y dato actual térmico.
- **Training Volume:** distribución por series/grupos según dominio.
- **Consistency Chart:** calendario y adherencia cuando existan planificación y cálculo compatibles.
- **Micro Chart:** tendencia compacta con valor y período.

Sin 3D, paletas arbitrarias ni interpolación engañosa. Distinguir tiempo real de orden de sesiones en eje X. Permitir seleccionar registros, consultar texto/tablas equivalentes y mantener datos históricos verificables. No crear métricas o criterios de agrupación desde UI.

Sin registros: empty state accionable. Primer registro: punto de partida, no curva de evolución. Pocos registros: explicar insuficiencia sin inventar tendencias. Datos ausentes con guion/estado explícito, nunca cero. Comparaciones con unidades y denominadores compatibles; estimación claramente etiquetada; evitar porcentajes con base inválida. Mostrar volumen según definición existente y no tratar peso acumulado como carga levantada de una sola vez.

**Temporizador variante C:** números cerámicos grandes, Coach integrado y relajado, barra fina térmica, siguiente ejercicio/serie, ajustes `±15 s` si el producto los permite, pausa/reanudar según soporte. Cambio térmico final discreto y aviso configurable; no obligar a entrenar al vencer el tiempo. No perder el descanso por consultas de voz. Cifras tabulares, tiempo preciso, sin contador visual falso.

Progreso de sesión (barra fina), series (estado completo/actual/pendiente) y secuencia de ejercicios tienen semánticas diferentes. Omitidos no son completados. No mostrar indicadores redundantes simultáneamente. Historial: tabla compacta con serie, peso, reps, RIR y estado, valores alineados, guion pendiente, edición si procede. Resumen final: Coach, métricas relevantes, logro respaldado y análisis opcional; no saturar. Récords de peso/repeticiones/volumen y fuerza estimada solo si existen criterios reales; gesto breve, descartable, sin confeti ni medallas gamer. Compartir tarjetas es una propuesta futura y voluntaria, no parte obligatoria de migración.

## 11. Motion y microinteracciones

Filosofía: **vivo cuando importa, preciso cuando actúa**. Motion funcional rápido y predecible; expresivo orgánico y contextual.

| Token | Duración | Uso |
|---|---|---|
| `instant` | `80ms` | Feedback inmediato |
| `fast` | `120ms` | Presión y microcambios |
| `standard` | `180ms` | Controles y estados |
| `transition` | `240ms` | Navegación y overlays |
| `expressive` | `320ms` | Morph de ojos y transición Home → conversación |
| `gesture` | `650ms` | Gestos breves del Coach |
| `celebration` | `1000ms` | Celebración breve y respaldada (hasta 1200ms) |

Rangos: feedback `80–120 ms`, controles `120–180 ms`, navegación `180–240 ms`, overlays `240–280 ms`, morph de ojos `240–350 ms`, gestos `400–800 ms`, celebración hasta `1200 ms`. Referencias de easing: precisa `cubic-bezier(0.2, 0, 0, 1)`; orgánica `cubic-bezier(0.4, 0, 0.2, 1)`; expresiva `cubic-bezier(0.34, 1.22, 0.64, 1)` con overshoot mínimo reservado exclusivamente a gestos; lineal para tiempo/progreso continuo cuando corresponda. Sin overshoot global.

Coach: morph continuo de geometrías, capas de gestos/reactividad; parpadeo `100–180 ms` a intervalos variables de `4–9 s`, doble ocasional; mirada `300–500 ms`, inclinación `400–650 ms`, asentimiento `450–650 ms`, gesto intensidad `500–800 ms`, celebración `800–1200 ms`. Gestos positivos breves, no bucles. Pausar ambiente fuera de vista y en segundo plano. Los ojos no obstaculizan información ni acciones; detener movimientos no esenciales con `prefers-reduced-motion` y preferencia de producto si se implementa. Estado visual estático equivalente.

Controles: escala presionado `0,98`; cambios de superficie y check; error sin sacudida global ni pérdida del dato. Destinos principales: fade/transición breve (`180–220 ms`), no slides completos; detalles: desplazamiento horizontal corto y dirección coherente (`220–240 ms`); bottom sheet desde abajo (`240–280 ms`); expansión vertical (`180–220 ms`). Home → conversación: ojos pasan de hero a header, compositor estable; transformación compartida de `~320 ms`. No duplicar rostros visibles durante la transición.

Contenido conversacional: aparición discreta de opacidad y desplazamiento `~6 px`, sin demoras artificiales; preservar scroll. Skeletons: superficie `surface-active` (`#30343A`) con pulso lento y discreto de opacidad (`0,72–1,0`, estático en `prefers-reduced-motion`) sin shimmer luminoso; procesamiento del Coach con estado real. Números cambian inmediatamente, sin odómetros que inventan valores; barras `180–240 ms`; gráfico inicial breve y selección de punto clara. Descanso comienza con registro exitoso, no tras animación. Todas las animaciones pueden interrumpirse sin bloquear la siguiente acción. Sin flash ni destellos. Objetivo de fluidez cercano a 60 FPS en hardware compatible, no garantía; validar rendimiento y batería reales.

## 12. Criterios de aceptación transversales

- Usar primitivas y tokens compartidos; excepciones locales justificadas, no nuevos sistemas de diseño por pantalla.
- Una acción principal por contexto, datos legibles, alternativa táctil/textual a voz, foco visible y labels accesibles.
- Verificar estados normal/loading/empty/error/retry/disabled, permiso de micrófono y movimiento reducido donde corresponda.
- Probar móvil pequeño, `390×667`, `390×844`, tamaños grandes, teclado abierto, safe areas, desktop, zoom y ausencia de overflow.
- Probar flujos de autenticación, perfil/onboarding, sesión guiada/libre, recuperación de sesión, descanso, registro y edición de series, confirmación de Coach, rutinas, historial y progreso según alcance.
- Respetar [`docs/agent-workflow.md`](docs/agent-workflow.md): `check:quick` para microtareas, `check:screen` y auditoría visual de cierre para pantallas, `check:full` para cambios globales/arquitectura. No afirmar que se ejecutaron si no se hizo.
- Revisión visual con capturas de estados reales. Actualizar [`docs/PROJECT-STATUS.md`](docs/PROJECT-STATUS.md) solo con decisiones mayores o hitos efectivamente terminados.

## 13. Pendientes de materialización

La dirección visual **Inteligencia en movimiento** está aprobada conceptualmente; la implementación de tokens, carga tipográfica, primitivas compartidas, sincronización de `.impeccable/design.json`, rediseño por pantalla y validación en dispositivos reales se ejecutan en fases sucesivas registradas en [`docs/design-migration.md`](docs/design-migration.md). Los valores de `primary-pressed`, `border-strong`, `line-height` y detalles de implementación son revisables al validar contraste y legibilidad en runtime. No incorporar librerías nuevas sin necesidad justificada. Las capacidades funcionales futuras (Coach conversacional global, historial persistente, manos libres, streaming STT, preferencias ampliadas de voz/háptica, barra global persistente de sesión, métricas nuevas, suscripción y compartibles) requieren especificación y soporte funcional propio antes de exponerse como operativas.
