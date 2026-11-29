# Entrenate Security 1.3 · Privacidad y tratamiento de datos

Referencia técnica interna. Describe comportamiento verificado en el código y
procedimientos propuestos para beta. Las configuraciones de servicios
desplegados y sus retenciones requieren verificación operativa.

## Inventario

| Datos y origen | Finalidad y acceso implementado | Almacenamiento, retención y eliminación | Destino externo funcional |
| --- | --- | --- | --- |
| ID de cuenta, nombre y email del registro. Contraseña, JWT y token de recuperación en sus flujos de Auth. | Identificar al usuario, autenticar y recuperar acceso. Perfil y datos del usuario se consultan bajo identidad autenticada. | Identity en PostgreSQL conserva identidad y hash de contraseña. La cookie Next es HttpOnly, Lax y Secure en producción. JWT y cookie tienen 60 min por defecto. El token de recuperación usa Identity/Data Protection, con el valor por defecto de un día. No hay revocación de JWT emitidos ni borrado de cuenta en la UI/API. | Brevo recibe el destinatario, el remitente de servicio y el correo con link de recuperación. Frontend y API procesan los datos necesarios de Auth. |
| Edad, sexo, peso corporal, objetivo, experiencia, disponibilidad, entorno y equipamiento declarados en onboarding o perfil. | Personalizar el entrenamiento. El propietario consulta y edita su perfil. Planner usa sus restricciones y Adaptive usa el contexto aplicable. | Perfil y relaciones en PostgreSQL. La edición reemplaza los valores vigentes. El borrador de onboarding vive en memoria, excepto frecuencia local por cuenta y pestaña. | Groq recibe el objetivo, la experiencia y la propuesta al explicar Planner, o la proyección de sesión y ajustes en Adaptive. Nombre, email, sexo, edad y peso corporal no se agregan como perfil a esos prompts. |
| Rutinas, nombres, descripciones, días, ejercicios y prescripción creados manualmente o por Planner. | Planificar sesiones. Acceso y mutaciones acotados al propietario. | PostgreSQL. Borrador de creación en `localStorage` por usuario, con 30 días de TTL lógico y limpieza al leer, descartar o guardar. El propietario puede borrar la rutina si no tiene una sesión activa asociada. | Las conversaciones explican ejercicios, prescripción y factibilidad mediante proyecciones. Los nombres y las descripciones libres de la rutina no forman parte de esas proyecciones. |
| Sesiones, series, cargas registradas, reps, RIR, descanso, omisiones, objetivos históricos y adaptación antes o durante la sesión. | Ejecutar Training, mantener auditoría, construir History, Activity, Progress y Post-Session. Acceso del propietario por consultas de usuario. | PostgreSQL conserva el historial y los snapshots sin un TTL automático en la app. Cancelar cambia el estado. Borrar la rutina elimina sus días y ejercicios de rutina y desvincula las sesiones históricas. | Groq puede recibir la proyección deportiva pertinente al explicar o responder. Live limita sus datos a la sesión, ejercicio y rendimiento previo requerido por la consulta. Las operaciones determinísticas usan los datos internos. |
| Rendimiento histórico calculado, decisiones y nivel de evidencia. | Progresión por ejercicio y explicaciones contextualizadas para el propietario. | Se calcula en lectura desde sesiones y series. Progress Coach consulta hasta tres sesiones recientes elegibles por ejercicio. | Groq recibe agregados de exposición, prescripción, decisión, razones y explicación. Se retiró el UUID de ejercicio del contexto serializado. |
| Preguntas, transcripciones y respuestas del Coach. | Q&A temporal, texto de Training y habla opcional. Acceso al turno en el flujo autenticado. TTS requiere el propietario de la respuesta. | El sheet conserva el intercambio en memoria del cliente. Live guarda texto aprobado para TTS durante 60 s y referencias tipadas para follow-ups, sin historial persistente. | Groq Conversation recibe la pregunta o transcripción y el contexto mínimo aplicable cuando se invoca. ElevenLabs recibe el texto autorizado, voz y parámetros de síntesis. |
| Grabaciones y audio sintetizado. | Transcribir la grabación iniciada por el usuario y reproducir la respuesta opcional. | Captura, archivo multipart admitido y streams efímeros. El cliente detiene tracks y revoca URLs de objetos al limpiar el audio. La app no escribe grabaciones admitidas a disco ni las almacena en base. | Groq STT recibe el archivo y parámetros técnicos. ElevenLabs genera el audio a partir del texto. Retención externa pendiente. |
| Datos técnicos, errores, cuotas por identidad y estado de recuperación. | Diagnóstico, seguridad y disponibilidad. El operador accede a logs según su entorno. | Contadores por proceso. La app no fija retención de logs o backups de hosting. | Render, Vercel y el alojamiento de PostgreSQL pueden procesar metadatos según su configuración. Verificar acceso, registros y retención en cada entorno. |

Las preguntas libres y el audio pueden contener información que la persona
decida compartir o capture accidentalmente. La proyección del backend evita
agregar datos de cuenta. No transforma afirmaciones libres en anonimato.

## Datos efímeros y audio

- La respuesta de voz se aísla por usuario y respuesta. Las acciones pendientes
  y aclaraciones se vinculan a usuario y sesión, vencen y se consumen una vez
  cuando corresponde. Las propuestas de serie y las aclaraciones usan 45 s. El contexto de
  conversación usa 15 min deslizantes y contiene referencias, incluida la
  proactividad. Los triggers revalidan la sesión y aplican su cooldown.
- El vencimiento determina desde cuándo se rechaza el dato. La limpieza
  periódica de las cuatro cachés elimina las entradas vencidas en el próximo
  barrido, programado cada minuto mientras el proceso funciona. La reposición,
  lectura o consumo también puede retirarlas según el store. Un reinicio
  descarta todo el estado de proceso, incluidos los contadores.
- La frecuencia de onboarding y la preferencia de voz tienen claves por
  cuenta. Las claves compartidas anteriores se descartan sin atribuirlas a una
  cuenta. La frecuencia se limpia al completar el perfil. En la UI, el árbol
  autenticado se reinicia al cambiar de usuario. Los datos del navegador
  siguen accesibles a quien controla ese perfil de navegador y el origen.
- Next limita el cuerpo de la Server Action a 1 MiB. La API limita STT a
  2 MiB por archivo y 2 MiB + 16 KiB de multipart, con comprobación de firma
  de formato. El cliente graba hasta 15 s. La API verifica 18 s con la
  duración devuelta por Groq. Una grabación comprimida puede consumir un
  intento antes de ser rechazada por duración. La cancelación y el fallback
  de texto siguen disponibles, sujetos al salto de transporte correspondiente.

## Exposición, logs y secretos

- La API conserva status, plantilla de ruta, tipo de excepción y TraceId
  para fallos inesperados. El manejador global omite el mensaje y la cadena de
  excepciones crudos, y la API suprime la copia del log del middleware.
  Model binding conserva los campos con mensajes neutros. El cliente
  enmascara errores HTTP desconocidos y respuestas JSON inválidas. Se
  conservan los códigos de límite, timeout y indisponibilidad de Coach.
- Los clientes de Brevo y de IA redactan headers de diagnóstico. Las
  operaciones de IA conservan resultado, duración, intentos, retry y rechazo.
  No se activó logging sensible de EF ni de requests y respuestas con bodies.
  Los logs de plataforma, APM o captura de URL requieren auditoría separada.
- La página de reset envía `Referrer-Policy: no-referrer` y
  `Cache-Control: private, no-store`. El link actual contiene email y token:
  revisar historial, trazas de ingreso, correo y registro de accesos del
  hosting. Tratar la URL entera como sensible.
- `NEXT_PUBLIC_API_URL` identifica un endpoint público. El secreto de firma
  de IP se lee solo en el módulo servidor de Auth. JWT signing key,
  credenciales de base, claves de proveedores y secretos compartidos pertenecen
  a la configuración del servidor. Usar secretos distintos por ambiente.
  El hallazgo conocido de GitGuardian en el historial heredado se mantiene
  separado de los cambios de esta rama.

## Ciclo de vida y procedimiento propuesto de beta

**Implementado.** Cerrar sesión borra la cookie local. Cambiar y restablecer
contraseña actualizan Identity. Los JWT ya emitidos siguen su expiración
vigente. Editar perfil reemplaza los campos actuales. Borrar una rutina
preserva la sesión histórica. Cancelar una sesión conserva su registro. No
hay endpoint de exportación ni de eliminación de cuenta.

**Propuesta operativa para beta.** Designar responsable y canal, verificar
identidad por un medio conocido y registrar un ticket con referencia mínima.
Inventariar la cuenta por ID y separar PostgreSQL, logs, backups, navegador y
proveedores. Para exportación, preparar una entrega privada revisada que
excluya hashes de contraseña, credenciales y registros ajenos. Para
eliminación, acordar alcance y plazo, ensayar una transacción en staging,
revisar dependencias, obtener aprobación explícita y verificar después que no
queden filas por ID. Registrar la ejecución con datos mínimos y comunicar los
límites de backups y terceros. La guía por sí sola no ejecuta cambios.

Eliminar solo la fila Identity deja datos deportivos. El perfil tiene FK
hacia Identity. Rutinas y sesiones tienen `UsuarioId` sin esa FK. El
procedimiento debe contemplar su eliminación explícita y verificar cascadas
de días, ejercicios, series, adaptaciones y auditoría. Los catálogos
compartidos de ejercicios y equipamiento quedan fuera de la solicitud.

## Límites temporales

- Los cupos de Auth y Coach viven en memoria por réplica y se reinician con
  el proceso. Limitan el consumo por origen o usuario y la concurrencia local.
  Un rechazo en el límite global de IA puede consumir el permiso individual
  ya adquirido. Falta coordinar la protección ante abuso distribuido.
- Los JWT emitidos conservan su vigencia hasta expirar, incluso después de
  logout, cambio o recuperación de contraseña. El navegador compartido
  conserva datos locales por cuenta según el TTL o el ciclo de vida de
  cada dato.
- STT admite 1 MiB de cuerpo en Next.js y 2 MiB por archivo en la API. La
  duración de audio comprimido se valida después del intento externo. La
  retención del proveedor requiere verificación independiente.

## Requisitos antes de beta

1. **Ingreso y Auth.** Configurar la lista de proxies confiables en Render y
   el secreto compartido por ambiente entre Vercel y Render. En staging,
   comprobar IP efectiva, HTTPS, aislamiento de cupos para distintos orígenes
   y comportamiento para usuarios en una IP compartida.
2. **Cupos y abuso.** Calibrar Auth, conversación, STT y TTS con el tráfico
   previsto y la capacidad externa. Comprobar el efecto de reinicios y del
   número de réplicas. Definir y ensayar la protección operativa para abuso
   distribuido, incluidos criterios de alerta y respuesta.
3. **Terceros y hosting.** Verificar retención y eliminación con Groq,
   ElevenLabs y Brevo según el plan contratado. Revisar acceso, redacción y
   retención de logs, incluidos los de ingreso y las URLs de reset. Confirmar
   permisos, backups y restauración en Render, Vercel y PostgreSQL.
4. **Ciclo de vida.** Acordar plazos de retención y un responsable para
   solicitudes. Ensayar exportación y eliminación con datos sintéticos y
   revisar qué ocurre al restaurar un backup. Validar la vigencia real de
   JWT emitidos y decidir si beta necesita revocación inmediata.
5. **Navegador y voz.** Verificar logout y cambio de cuenta en un navegador
   compartido. Probar ambos límites de carga, el fallback por texto y la
   respuesta escrita en staging sin exponer datos de usuarios.

El [runbook de despliegue](../../backend/DEPLOYMENT.md#límites-de-autenticación-y-proxies)
contiene las variables y los valores para el ensayo.
