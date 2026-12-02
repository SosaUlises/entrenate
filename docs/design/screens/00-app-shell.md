# Entrenate — AppShell & Navigation

- Identidad: Inteligencia en movimiento
- Rama de integración: `feat/redesign`
- Fase: 02.A
- Estado: dirección visual aprobada; implementación y QA pendientes
- Dependencias: Foundations 01.A–01.C y `01-coach-home.md`
- Autoridad: `DESIGN.md` y `docs/design-system.md`; este archivo especializa su aplicación a AppShell.

## 1. Objetivo y alcance

Convertir el shell autenticado en una estructura coherente con Coach First sin perder ninguna capacidad accesible actualmente. Coach es el destino principal y central. La barra inferior será integrada en Obsidiana, no una cápsula flotante o una tarjeta adicional. Esta fase no rediseña el contenido de Home, Rutinas, Progreso, Historial, Biblioteca, Perfil ni Training. Solo admite ajustes de integración imprescindibles para la navegación y la accesibilidad de destinos existentes.

## 2. Arquitectura de información

| Destino | Ruta inicial de integración | Contenido y accesos preservados |
|---|---|---|
| Entrenar | `/routines` | Rutinas, detalle y edición, selección de sesiones, biblioteca `/exercises` |
| Coach | `/home` | Entrada autenticada, Home del Coach; hub especializado `/coach` y sus subrutas durante la transición |
| Mi actividad | `/progress` | Progreso y detalles, historial `/history` y calendario existente |
| Cuenta | `/profile` | Perfil, configuración y cierre de sesión existentes |

Las rutas anteriores son el mapa inicial acordado para la migración, no una orden de renombrar archivos. Verificar en la rama local los paths, grupos, redirects, guards y rutas anidadas antes de implementar. Conservar `/home` como entrada autenticada cuando corresponda, y no alterar los flujos de autenticación/onboarding. Mantener las URL existentes y deep links. No redirigir `/coach` a `/home` si ello elimina accesos a herramientas.

Asignar sección activa por segmento/árbol de rutas, no por coincidencia de prefijos ambiguos. Rutas de biblioteca y de gestión de rutina pertenecen a Entrenar; progreso e historial a Mi actividad; Home y herramientas especializadas de Coach a Coach. Resolver rutas compartidas según su contexto real sin romper back/forward. Perfil no es una cuarta pestaña.

## 3. Composición

### Mobile

- Fondo global Obsidiana `#101113`; reutilizar tokens semánticos y no duplicar hex en componentes.
- Barra de navegación integrada sobre el mismo fondo; separador superior sutil `#383C42`, sin tarjeta flotante, sombras, blur ni gradiente.
- Tres columnas iguales, orden Entrenar / Coach / Mi actividad.
- Iconos Lucide existentes: dumbbell, chart-no-axes-combined (o equivalente del proyecto); Coach usa `CoachEyes` neutral en modo compacto, sin movimiento ambiental ni gestos distractores.
- Iconos laterales 22–24 px; ojos 28–32 px de ancho visible neutral. Reservar una caja óptica común y alinear centros; comprobar el margen SVG que agrega CoachEyes. No deformar el isotipo.
- Texto Manrope 13 px/600; Titanio para inactivo, Cerámica para activo; marcador térmico de 18–22 × 2 px para cualquiera de los tres destinos activos, acompañado de texto/icono activo y `aria-current`.
- Altura de fila interactiva aproximada 58–64 px, más safe area inferior cuando aplique; objetivos táctiles de al menos 44×44 px. El indicador activo no desplaza iconos ni etiquetas.
- Navegación inferior persistente en pantallas no inmersivas; evitar que tape contenido, overlays o controles. En Training conservar la excepción inmersiva que ya existe.
- El shell ofrece una región inferior componible para el futuro compositor de Home/Conversación; no renderizar ningún compositor en esta fase ni reservar un hueco vacío para él. El compositor futuro pertenecerá a las pantallas Coach, no a todas las pestañas.
- Cabecera de Home: wordmark oficial a izquierda y botón de cuenta de 44×44 px a derecha (composición se completa en 02.B). Eliminar cabeceras duplicadas, no imponer la cabecera de Home a pantallas con navegación secundaria propia.

### Desktop

- Mantener navegación de tres destinos integrada, alineada a una columna centrada de 560–640 px en Coach; referencia 600 px. No agregar sidebar administrativo.
- Conservar el ancho adecuado de las otras features mientras se migran. El límite de Coach no debe reducir tablas, editores o contenidos existentes de otras pantallas.
- Mantener el acceso a cuenta, scroll usable y navegación por teclado.

## 4. Accesibilidad de destinos durante la transición

Antes de eliminar pestañas antiguas, comprobar que cada destino sigue siendo encontrable desde la nueva estructura:

- Entrenar: acceso visible a Biblioteca de ejercicios desde la pantalla de rutinas, mediante un enlace contextual de mínimo impacto si todavía no existe.
- Mi actividad: acceso visible a Historial y calendario mediante navegación existente o enlaces contextuales mínimos.
- Coach: acceso al hub especializado `/coach` o a sus herramientas actuales desde `/home`; preservar todos los módulos disponibles. Si la Home todavía no se migró, añadir únicamente el enlace transitorio necesario, con texto honesto.
- Cuenta: reutilizar el acceso real a Perfil y cierre de sesión, sin duplicar lógica.

No introducir rutas muertas, placeholders, botones inertes ni menús ficticios. No convertir los accesos transitorios en nuevas pestañas principales. No eliminar una vía previa de acceso hasta comprobar su reemplazo.

## 5. Comportamiento y motion

- Usar motion tokens existentes: transiciones entre destinos de igual jerarquía 180–220 ms cuando sea viable, sin desplazamientos horizontales completos ni demoras artificiales.
- Conservar foco visible térmico, navegación por teclado, etiquetas accesibles, `aria-current="page"` donde corresponda y preferencia de movimiento reducido.
- Gestionar safe areas y scroll sin modificar la lógica existente de sesión. No introducir un segundo scroll global ni bloquear el gesto de volver.
- No implementar una ActiveSessionBar global, countdown persistente, orquestador conversacional o voz fuera de Training. Mantener recuperación de sesión existente y registrar dependencias funcionales por separado.

## 6. QA y aceptación

- Tres destinos, Coach central, marcador activo estable en cada sección.
- Probar click/tap, back/forward, deep links y rutas anidadas, entrada tras login y onboarding, cuenta y cierre de sesión.
- Verificar que Rutinas, Biblioteca, Progreso, Historial/calendario y herramientas del Coach sigan accesibles.
- Training conserva su shell inmersivo y acciones actuales; las rutas de autenticación no reciben navegación autenticada.
- Mobile 390×844, 390×667, ancho estrecho 320 px y desktop representativo: sin overflow horizontal ni elementos tapados; safe areas y scroll correctos.
- Teclado, foco, estado activo y movimiento reducido.
- Ejecutar las validaciones del proyecto (`check:full` si existe y corresponde, lint, typecheck, build, diff check, smoke tests). Informar pruebas de navegador no ejecutadas; no inferir éxito de interacción por SSR.
- Actualizar `docs/design-migration.md` y `docs/PROJECT-STATUS.md`; mantener 02.B pendiente. Commit acotado sugerido: `feat(design): migrate app shell to coach-first navigation`.

## 7. Fuera de alcance

Backend, contratos API, reglas de dominio, proveedores de voz/IA, autenticación/autorización, suscripciones, nuevas dependencias, migración funcional de rutas, rediseños de features y cambios de assets oficiales. No iniciar 02.B sin revisión de AppShell.
