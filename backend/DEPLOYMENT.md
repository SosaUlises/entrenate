# Entrenate API: Render + Neon

Esta guía despliega la API como un **Web Service Docker** en Render y usa
Neon PostgreSQL como base de datos de producción. Las credenciales se cargan
exclusivamente como variables de entorno de Render.

## Configuración documentada

- Backend: `https://entrenate.onrender.com`
- Frontend: `https://entrenate-three.vercel.app`
- Base de datos: PostgreSQL en Neon.
- EF Core: el repo contiene 14 migraciones. Verificar cuáles se aplicaron en
  cada entorno antes del release.
- Catálogo inicial: 37 ejercicios y 24 equipamientos.
- Health check: la respuesta esperada de liveness es `200` con `Healthy`.

## Comportamiento de producción

- El contenedor escucha en `0.0.0.0:$PORT` (`8080` fuera de Render).
- Render termina TLS. La API procesa `X-Forwarded-For` y
  `X-Forwarded-Proto` de proxies explícitamente confiables antes de aplicar
  HSTS y la redirección HTTPS.
- Swagger sólo está habilitado en `Development`.
- `GET /health` es público, no devuelve configuración ni consulta la base de
  datos. Render puede usarlo como liveness check.
- En `Production`, la API rechaza conexiones PostgreSQL que no exijan SSL/TLS,
  orígenes CORS vacíos y orígenes CORS que no usen HTTPS.
- La API **no ejecuta migrations al iniciar**. El `DatabaseSeeder` existente
  continúa sincronizando de forma idempotente el catálogo después de que el
  esquema haya sido migrado manualmente.

## Conexiones de Neon

Usar dos connection strings distintas:

1. **Runtime:** endpoint pooled de Neon (hostname con `-pooler`) para Render.
2. **Migrations:** endpoint directo de la misma branch, utilizado sólo desde
   una terminal controlada.

Formato Npgsql recomendado para runtime:

```text
Host=ep-<endpoint>-pooler.<region>.aws.neon.tech;Port=5432;Database=<database>;Username=<role>;Password=<password>;SSL Mode=VerifyFull;Channel Binding=Require;Maximum Pool Size=20
```

Formato recomendado para migrations:

```text
Host=ep-<endpoint>.<region>.aws.neon.tech;Port=5432;Database=<database>;Username=<role>;Password=<password>;SSL Mode=VerifyFull;Channel Binding=Require;Pooling=false
```

Copiar los datos desde **Neon > Connection Details**. No guardar ninguna de
estas cadenas en `appsettings*.json`, archivos `.env` versionados ni argumentos
de build de Docker. Si la contraseña contiene caracteres especiales, usar la
connection string Npgsql/.NET entregada por Neon o escapar el valor conforme a
Npgsql.

## Configuración exacta en Render

Crear un **Web Service** conectado al repositorio:

| Campo de Render | Valor |
| --- | --- |
| Runtime | `Docker` |
| Dockerfile Path | `backend/Dockerfile` |
| Docker Build Context Directory | `.` (raíz del repositorio) |
| Docker Command | dejar vacío; se usa el `ENTRYPOINT` |
| Health Check Path | `/health` |

El Dockerfile usa el SDK .NET `10.0.404` para restaurar y publicar, y
ASP.NET Core Runtime `10.0.15` para ejecutar la API. Ambas imágenes Linux
oficiales usan Ubuntu 24.04. La etapa final ejecuta la aplicación con el
usuario `app`.

Para compilar localmente, usar el SDK .NET 10 LTS de `global.json`
(`10.0.404` o un patch posterior de la banda `10.0.4xx`). Para ejecutar la
publicación fuera del contenedor, instalar ASP.NET Core Runtime 10 LTS con
el parche de seguridad vigente.
| Region | la más cercana posible a la región de Neon |
| Auto-Deploy | según la política del proyecto |

Render define `PORT` automáticamente (por defecto `10000`). No hace falta
configurarlo manualmente.

### Variables obligatorias y secretos

Agregar en **Environment**:

| Variable | Valor | Tipo |
| --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` | Configuración |
| `ConnectionStrings__PostgreConnectionString` | connection string **pooled** de Neon con SSL/TLS | Secreto |
| `Jwt__Key` | valor aleatorio de al menos 32 bytes | Secreto |
| `Jwt__Issuer` | `https://entrenate.onrender.com` | Configuración |
| `Jwt__Audience` | `https://entrenate-three.vercel.app` | Configuración |
| `Frontend__BaseUrl` | `https://entrenate-three.vercel.app` | Configuración |
| `Cors__AllowedOrigins__0` | `https://entrenate-three.vercel.app` | Configuración |
| `AllowedHosts` | `entrenate.onrender.com` | Configuración |
| `Email__ApiKey` | API key de Brevo | Secreto |
| `Groq__ApiKey` | API key de Groq | Secreto |

Marcar como secretos en Render la connection string, `Jwt__Key`,
`Email__ApiKey` y `Groq__ApiKey`. No guardar sus valores en el repositorio.

### Valores ya definidos en `appsettings.json`

Los siguientes valores no necesitan repetirse en Render mientras sigan siendo
correctos para producción:

| Variable | Default actual |
| --- | --- |
| `Jwt__ExpirationMinutes` | `60` |
| `Email__FromEmail` | remitente configurado en el repositorio; debe estar verificado en Brevo |
| `Email__FromName` | `Entrenate` |
| `Groq__BaseUrl` | `https://api.groq.com/openai/v1/` |
| `Groq__Model` | `openai/gpt-oss-120b` |
| `Groq__MaxOutputTokens` | `400` |
| `Groq__TimeoutSeconds` | `30` |

`Frontend__BaseUrl` sí debe sobrescribirse en Render porque su default compartido
es local. CORS no tiene un default compartido: `http://localhost:3000` está
exclusivamente en `appsettings.Development.json` y no se carga en Production.

Para autorizar más dominios estables de Vercel, agregar índices sucesivos:

```text
Cors__AllowedOrigins__1=<OTRO_ORIGEN_HTTPS_ESTABLE>
Cors__AllowedOrigins__2=<TERCER_ORIGEN_HTTPS_ESTABLE>
```

No usar `*` ni autorizar todas las previews de Vercel en producción. Cada
origen debe declararse de forma explícita. Para el despliegue actual,
`AllowedHosts` es:

```text
entrenate.onrender.com
```

No agregar `http://localhost:3000` a Render. En Production, el backend exige al
menos un origen, valida que todos usen HTTPS y no habilita wildcards.

### Persistencia opcional de Data Protection

JWT no depende de archivos locales. Sin embargo, los tokens temporales de
ASP.NET Identity (por ejemplo, recuperación de contraseña) usan Data Protection.
En el filesystem efímero de Render esos tokens se invalidan después de un
redeploy.

Para conservarlos en un servicio pago de una sola instancia:

1. Adjuntar un Persistent Disk con mount path `/app/storage`.
2. Agregar `DataProtection__KeysPath=/app/storage/data-protection-keys`.

El disco de Render está cifrado en reposo. Tener presente que un persistent disk
impide escalar el servicio a varias instancias y deshabilita los deploys sin
downtime. Si no se configura, la API funciona normalmente, pero los tokens
temporales anteriores a un reinicio dejan de ser válidos.

Para generar una clave JWT desde PowerShell sin reutilizar otra credencial:

```powershell
$keyBytes = New-Object byte[] 64
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
try {
    $rng.GetBytes($keyBytes)
    [Convert]::ToBase64String($keyBytes)
}
finally {
    $rng.Dispose()
}
```

## Límites de autenticación y proxies

Las políticas de Auth usan ventanas fijas independientes y no encolan
solicitudes. Los valores se configuran con
`AuthRateLimiting__<Operacion>__PermitLimit` y
`AuthRateLimiting__<Operacion>__WindowSeconds`. El inicio valida los valores.

| Operación | Por defecto | Partición |
| --- | --- | --- |
| `Login` | 60 por minuto | IP |
| `Register` | 12 cada 10 minutos | IP |
| `ForgotPassword` | 10 cada 10 minutos | IP |
| `ResetPassword` | 20 cada 10 minutos | IP |
| `ChangePassword` | 5 cada 5 minutos | Usuario autenticado |

Las operaciones anónimas agrupan direcciones IPv6 por prefijo /64. La
partición no depende del email enviado. El login admite ráfagas legítimas
desde redes compartidas, registro y recuperación tienen presupuestos más
acotados y el cambio de contraseña no comparte cupo entre usuarios.

- **Render.** Configurar `ReverseProxy__KnownProxies__0` o
  `ReverseProxy__KnownNetworks__0` con IPs o CIDR verificados del ingreso
  confiable. Agregar índices para los demás saltos confiables y ajustar
  `ReverseProxy__ForwardLimit` si la cadena verificada lo requiere
  (por defecto, 1). Con la lista vacía se ignoran los headers reenviados.
  Mantener desactivada la configuración automática
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED` para procesarlos una sola vez.
  Validar en staging que los saltos configurados entreguen la IP y el
  protocolo esperados y que HTTPS no entre en un bucle de redirección.
- **Vercel → Render.** Configurar el mismo secreto aleatorio de 32 bytes o
  más, con valores distintos por ambiente, en
  `AUTH_CLIENT_IP_SIGNING_KEY` del servidor Next.js y
  `AuthRateLimiting__ClientIpSigningKey` de la API. Habilitar las variables
  de sistema de Vercel. Next.js firma la IP publicada por Vercel para las
  Server Actions de Auth cuando `VERCEL=1`.
  La API comprueba la firma, la vigencia, el método y la ruta. Si la firma o
  la IP faltan o no son válidas, usa la IP de conexión resuelta por ASP.NET.
  Sin este puente, los usuarios pueden compartir el cupo de una IP del
  servidor Next.js o del proxy. No registrar el header firmado ni el secreto.

Los contadores viven en memoria de cada réplica y se pierden al reiniciar. Una
réplica no comparte el presupuesto con otra. La protección por IP limita
ráfagas desde cada origen y no coordina ataques distribuidos. Antes de
habilitar el flujo en producción, comprobar en staging la configuración de
Render y el puente Vercel con orígenes distintos y una IP compartida.

## Protección de proveedores de Coach

Configurar, si hace falta, `AiProviderProtection__<Operacion>__<Opcion>`.
Las opciones son `WindowSeconds`, `UserAttempts`, `GlobalAttempts`,
`UserConcurrency` y `GlobalConcurrency`. Los valores se validan al arrancar.

| Operación | Ventana | Intentos usuario / réplica | Simultáneos usuario / réplica |
| --- | --- | --- | --- |
| `Conversation` | 5 min | 24 / 240 | 2 / 8 |
| `SpeechToText` | 5 min | 30 / 180 | 1 / 4 |
| `TextToSpeech` | 5 min | 45 / 240 | 2 / 8 |

Las cuatro conversaciones comparten el presupuesto por usuario autenticado.
El límite se evalúa al enviar cada intento HTTP al proveedor. Incluye el
retry por respuesta incompleta de Groq y cada nueva síntesis de voz. Las
respuestas locales y las mutaciones de entrenamiento siguen su recorrido
habitual. Las llamadas cuentan desde su despacho aunque fallen o se
cancelan. La reproducción del audio ya cargado en el navegador no genera
otro intento. Un rechazo del cupo global puede gastar el permiso de ventana
del usuario que ya había sido admitido en su partición. Los rechazos no
encolan ni llaman al proveedor.

Los topes en memoria son independientes por réplica y se reinician junto
con el proceso. Un intento no equivale a uso facturado en tokens o segundos.
Calibrar los topes por réplica con las cuotas externas y revisar en staging
los rechazos y tiempos de respuesta antes de desplegar. Las variables de
proveedores existentes siguen siendo necesarias. No se requiere un nuevo
secreto para activar esta protección.

La API limita STT a 2 MiB por archivo y a 2 MiB + 16 KiB de multipart total.
Valida firma de formato y mantiene los archivos admitidos en memoria durante
la solicitud. La interfaz graba hasta 15 s y la API aplica el umbral de 18 s.
La Server Action de Next.js conserva su límite de cuerpo de 1 MiB.
En formatos comprimidos, la duración medida por Groq se valida al recibir
la respuesta. Un audio subdeclarado que entra por tamaño puede consumir un
intento antes de rechazarse por duración.

## Verificación operativa de seguridad

El [checklist antes de beta](../docs/security/privacy-and-data-handling.md#requisitos-antes-de-beta)
reúne los ensayos pendientes de ingreso, cupos por réplica, protección ante
abuso distribuido, logs y backups, retención externa, manejo de JWT,
solicitudes de datos y navegador compartido. Registrar la evidencia en
staging antes de aprobar el ingreso de usuarios.

## Migrations de EF Core en Neon

No configurar `dotnet ef database update` como comando de inicio de la API. Una
migration fallida no debe mezclarse con el arranque ni repetirse en cada
instancia.

Consultar `__EFMigrationsHistory` en el entorno correspondiente. EF Core solo
debe ejecutar una actualización cuando `dotnet ef migrations list` muestre
migrations pendientes. El chequeo local de modelo compara el código con el
snapshot de EF y la verificación del esquema desplegado se realiza por separado.

Procedimiento para futuras migrations:

1. Crear o restaurar una branch de Neon para ensayar la migration.
2. Usar el endpoint **directo**, no el pooled, y un rol autorizado para DDL.
3. Ejecutar `migrations list`. Si no hay ninguna pendiente, detener el
   procedimiento sin ejecutar `database update`.
4. Si hay migrations pendientes, generar el SQL idempotente correspondiente.
5. Inspeccionar el SQL y descartar operaciones destructivas inesperadas.
6. Aplicarlo primero a la branch de ensayo y validar la API.
7. Aplicarlo a producción una sola vez, verificar `__EFMigrationsHistory` y
   luego desplegar la nueva imagen.

Desde la raíz del repositorio, en PowerShell:

```powershell
dotnet tool restore
dotnet tool run dotnet-ef --version

$env:ASPNETCORE_ENVIRONMENT = "Production"
$env:ConnectionStrings__PostgreConnectionString = "<NEON_DIRECT_CONNECTION_STRING>"
$env:Jwt__Key = "<TEMP_VALID_KEY_OF_AT_LEAST_32_BYTES>"
$env:Jwt__Issuer = "https://entrenate.onrender.com"
$env:Jwt__Audience = "https://entrenate-three.vercel.app"
$env:Cors__AllowedOrigins__0 = "https://entrenate-three.vercel.app"
$env:Email__ApiKey = "<BREVO_API_KEY>"
$env:Frontend__BaseUrl = "https://entrenate-three.vercel.app"

dotnet tool run dotnet-ef migrations list `
  --project backend/src/Entrenate.Infrastructure/Entrenate.Infrastructure.csproj `
  --startup-project backend/src/Entrenate.Api/Entrenate.Api.csproj

dotnet tool run dotnet-ef migrations script --idempotent `
  --project backend/src/Entrenate.Infrastructure/Entrenate.Infrastructure.csproj `
  --startup-project backend/src/Entrenate.Api/Entrenate.Api.csproj `
  --output "$env:TEMP\entrenate-migrations.sql"

dotnet tool run dotnet-ef database update `
  --project backend/src/Entrenate.Infrastructure/Entrenate.Infrastructure.csproj `
  --startup-project backend/src/Entrenate.Api/Entrenate.Api.csproj `
  --connection $env:ConnectionStrings__PostgreConnectionString
```

`dotnet tool restore` restaura `dotnet-ef` 10.0.15 desde el manifiesto del
repositorio. `dotnet tool run` usa esa versión aunque exista otra instalada
globalmente.

`$env:TEMP\entrenate-migrations.sql` es un artefacto temporal para revisión; no
contiene credenciales y queda fuera del repositorio. El comando de
`database update` se ejecuta manualmente sólo después de revisar el script.

Al terminar, limpiar las variables sensibles de la terminal:

```powershell
Remove-Item Env:ConnectionStrings__PostgreConnectionString
Remove-Item Env:Jwt__Key
Remove-Item Env:Email__ApiKey
```

## Despliegue del frontend en Vercel

Crear el proyecto de Vercel desde el mismo repositorio y usar esta configuración:

| Campo de Vercel | Valor |
| --- | --- |
| Framework Preset | `Next.js` |
| Root Directory | `frontend` |
| Node.js | `24.x`, declarado en `frontend/package.json` |
| Install Command | automático (`npm install`) |
| Build Command | automático (`npm run build`) |
| Output Directory | default de Next.js |

Verificar en el log del build de Preview o staging que Vercel resuelve
Node.js 24.x y usa el lockfile de `frontend`. Para reproducir localmente,
usar Node.js 24 LTS y ejecutar `npm ci` desde `frontend`.

El frontend lee la URL del backend desde `NEXT_PUBLIC_API_URL`, definida en
`frontend/src/lib/env.ts`. Configurar en Vercel, al menos para Production:

```text
NEXT_PUBLIC_API_URL=https://entrenate.onrender.com
```

El valor no debe incluir `/api` ni una barra final: el cliente centralizado
agrega la ruta de cada endpoint. No guardar secretos en variables
`NEXT_PUBLIC_*`, porque sus valores quedan disponibles en el navegador.

Si se habilitan deployments Preview que deban consumir la API, su origen exacto
también debe declararse explícitamente en Render con otro índice de
`Cors__AllowedOrigins`. No autorizar patrones ni todas las previews mediante
wildcards.

## Validación previa al deploy

```powershell
dotnet build backend/Entrenate.sln --configuration Release
dotnet test backend/Entrenate.sln --configuration Release
docker build --file backend/Dockerfile --tag entrenate-api:local .
```

### Ensayo local de PostgreSQL y Docker

Usar una instancia PostgreSQL aislada y dos bases descartables. El último
ensayo de persistencia usó PostgreSQL 18.1. Cargar sólo configuración sintética
en una terminal dedicada y apuntar `ConnectionStrings__PostgreConnectionString`
a la base local del ensayo. Usar `Staging` para la API nativa de loopback y
`Production` con TLS para el ensayo final del contenedor.

```powershell
dotnet tool restore
dotnet build backend/Entrenate.sln --configuration Release
$efArgs = @(
  '--project', 'backend/src/Entrenate.Infrastructure/Entrenate.Infrastructure.csproj',
  '--startup-project', 'backend/src/Entrenate.Api/Entrenate.Api.csproj',
  '--configuration', 'Release', '--no-build'
)
$sql = New-TemporaryFile
try {
  dotnet tool run dotnet-ef migrations script --idempotent @efArgs --output $sql.FullName
  if ($LASTEXITCODE -ne 0) { throw 'No se pudo generar el SQL de migraciones.' }
  Get-Content -LiteralPath $sql.FullName |
    Select-String 'DROP COLUMN|CREATE UNIQUE INDEX|ALTER COLUMN|FOREIGN KEY'
} finally {
  Remove-Item -LiteralPath $sql.FullName
}
dotnet tool run dotnet-ef migrations has-pending-model-changes @efArgs
if ($LASTEXITCODE -ne 0) { throw 'El modelo no coincide con el snapshot.' }
dotnet tool run dotnet-ef database update @efArgs
if ($LASTEXITCODE -ne 0) { throw 'Falló la aplicación de migraciones.' }
dotnet tool run dotnet-ef migrations list @efArgs
```

- **Base vacía.** Aplicar las 14 migraciones y comprobar `__EFMigrationsHistory`.
  Arrancar la API dos veces. Comparar las filas del catálogo y sus relaciones
  entre reinicios. El catálogo esperado contiene 37 ejercicios y 24
  equipamientos.
- **Base existente.** Exportar el backend del commit `93ce0d7` a una carpeta
  temporal mediante `git archive`. Compilar esa copia con un SDK .NET 9 y usar
  `dotnet-ef` 9.0.19 para preparar la segunda base. Crear datos sintéticos vía
  la API anterior y conservar un inventario de filas y un `pg_dump --schema-only`.
  Arrancar .NET 10 contra esa base. Comparar esquema, historial de EF, claves
  y filas originales después de las lecturas y de nuevas escrituras.
- **Persistencia.** Ejercitar registro y autenticación, perfil y rutina,
  sesiones activas, completadas y canceladas, edición de series con RIR nulo,
  snapshots, omisiones y reactivación, historial y progreso. Confirmar una
  adaptación Live Coach y comprobar su auditoría en PostgreSQL. Repetir las
  confirmaciones de Adaptive Training y Routine Planner y verificar que
  recuperen los mismos IDs. Usar proveedores simulados para pruebas HTTP de
  proveedores y consultas determinísticas para el ensayo de persistencia.

En un host con Docker Linux operativo, construir e inspeccionar la imagen local:

```powershell
docker version
docker info
docker build -f backend/Dockerfile -t entrenate-api:technology-2.2 .
docker image inspect entrenate-api:technology-2.2 --format '{{.Size}} {{.Os}} {{.Config.User}}'
docker run --rm --entrypoint sh entrenate-api:technology-2.2 -c 'id && cat /etc/os-release && dotnet --list-runtimes && dotnet --list-sdks && test -s /etc/ssl/certs/ca-certificates.crt'
```

Para el smoke del contenedor, usar una red de prueba con PostgreSQL aislado
y TLS habilitado. Montar la CA del ensayo en sólo lectura y configurar
`SSL Mode=VerifyFull` con el nombre DNS del certificado. Cargar un archivo de
variables sintético fuera del repositorio con las opciones requeridas por
`Production`. Configurar un `PORT` distinto de 8080 para verificar el
`ENTRYPOINT`. Comprobar `/health` y ejecutar una operación autenticada que
consulte PostgreSQL. Reiniciar el contenedor y confirmar que los datos y el
historial de migraciones se conservan. `/health` verifica el proceso. La
operación autenticada y la inspección de EF comprueban la base y el esquema.

### Validación automatizada del contenedor en GitHub Actions

El workflow [`.github/workflows/backend-container-validation.yml`](../.github/workflows/backend-container-validation.yml)
y sus scripts auxiliares (`scripts/ci/postgres-tls-init.sh` y
`scripts/ci/backend-container-smoke.sh`) validan de forma reproducible el
contenedor Linux de la API cuando Docker no está disponible localmente y sirven
como base reutilizable antes de Production Readiness.

- **Propósito:** construir la imagen real definida en `backend/Dockerfile`,
  aplicar explícitamente las 14 migraciones de EF Core sobre una instancia
  aislada de PostgreSQL 18.1 con TLS y ejecutar un smoke test en
  `ASPNETCORE_ENVIRONMENT=Production` sin credenciales reales ni acceso a
  servicios productivos.
- **Requisitos:** runner Linux hospedado por GitHub (`ubuntu-latest`) con
  Docker, `openssl`, `curl` y `jq`. El workflow fija las acciones oficiales a
  commits SHA verificados con soporte nativo para Node.js 24
  (`actions/checkout` `v7.0.1` y `actions/setup-dotnet` `v6.0.0`), instala el
  SDK fijado en `global.json` (`10.0.404`) y restaura `dotnet-ef` (`10.0.15`)
  desde `.config/dotnet-tools.json`. Opera con permiso mínimo `contents: read`
  y no requiere secretos del repositorio.
- **Triggers y ejecución:**
  - Automático en `push` y `pull_request` cuando cambian `backend/**`,
    `global.json`, `.config/dotnet-tools.json`, `scripts/ci/**` o el propio
    workflow. Esto permite ejecutarlo desde una rama de trabajo (por ejemplo,
    `chore/technology-upgrade`) sin mergear previamente a `main`.
  - Manual mediante `workflow_dispatch` desde la pestaña **Actions** (una vez
    que el workflow exista en la rama por defecto).
  - No realiza deploys, no publica imágenes ni accede a Render, Vercel, Neon ni
    proveedores externos (Groq, ElevenLabs, Brevo).
- **Configuración aislada:** crea una red Docker dedicada (`entrenate-ci-net`),
  un volumen temporal (`entrenate-ci-pgdata`) y certificados X.509 efímeros
  (CA + certificado de servidor con SANs `postgres-ci`, `localhost` y
  `127.0.0.1`). PostgreSQL 18.1 exige `ssl = on` (`TLSv1.2+`) y `hostssl` en
  `pg_hba.conf`. Las credenciales de prueba (`PG_PASSWORD`, `Jwt__Key`,
  `Email__ApiKey`, `Groq__ApiKey` y tokens de sesión) se generan al vuelo, se
  enmascaran con `::add-mask::` y se pasan al contenedor mediante un archivo
  temporal con permisos `0600`.
- **Comprobaciones ejecutadas:**
  1. Build multistage de `backend/Dockerfile`, tamaño, arquitectura, SO base,
     runtime efectivo `.NET 10`, ausencia de SDK en la imagen final, usuario no
     privilegiado (`app`), `ENTRYPOINT` y ausencia de secretos en variables de
     la imagen.
  2. Arranque de PostgreSQL 18.1 con TLS activo y rechazo verificado de
     conexiones TCP sin TLS.
  3. Chequeo de `migrations has-pending-model-changes`, aplicación explícita de
     las 14 migraciones con `dotnet-ef database update` sobre TLS
     (`SSL Mode=VerifyFull`) y verificación de 0 migraciones pendientes y 26
     tablas.
  4. Arranque del contenedor en `Production` con puerto no estándar
     (`PORT=18080`) y `GET /health` (`200 Healthy`).
  5. Swagger deshabilitado en `Production` (`404`), validación CORS (rechazo de
     origen no declarado y permiso al origen HTTPS configurado) y usuario
     efectivo no privilegiado (`app`, `uid != 0`).
  6. Registro y login de un usuario sintético, consultas autenticadas
     (`/api/auth/me`, `/api/exercises`, `/api/equipment`), verificación real de
     sesión TLS activa en `pg_stat_ssl`, escritura y lectura de perfil
     (`/api/training-profile`), reinicio controlado del contenedor,
     verificación de persistencia post-reinicio e idempotencia del
     `DatabaseSeeder` (37 ejercicios, 24 equipamientos, 45 relaciones
     ejercicio-equipamiento, 28 relaciones musculares secundarias).
  7. Auditoría segura de logs del contenedor (sin secretos filtrados ni
     excepciones no controladas) y limpieza garantizada (`if: always()`) de
     contenedores, red, volumen, imagen temporal y archivos efímeros.
- **Mantenimiento de conteos:** las aserciones de 14 migraciones, 26 tablas,
  37 ejercicios, 24 equipamientos, 45 relaciones ejercicio-equipamiento y 28
  relaciones musculares secundarias reflejan el estado actual del esquema y
  del catálogo; deberán actualizarse cuando evolucionen las migraciones o el
  `DatabaseSeeder`.
- **Evidencia real aprobada (entorno aislado de GitHub Actions, no Render ni
  Neon de producción):**
  - Workflow: `Backend Container Validation #1` —
    [Run 46300967868](https://github.com/SosaUlises/entrenate/actions/runs/46300967868)
    / [Job 141465546243](https://github.com/SosaUlises/entrenate/actions/runs/46300967868/job/141465546243).
  - Commit validado: `06aec25` (`SUCCESS`, duración `1m 31s`).
  - Versiones efectivas: SDK `10.0.404`, `dotnet-ef` `10.0.15`, runtime
    `Microsoft.AspNetCore.App 10.0.15` (0 SDKs en la imagen final) y
    `PostgreSQL 18.1`.
  - Imagen Linux: `97.8 MiB` (`102530563 bytes`), `Ubuntu 24.04.5 LTS`,
    `linux/amd64`, usuario no privilegiado `app` (`uid=1654`).
  - TLS y migraciones: `hostssl` verificado (TCP sin TLS rechazado), sesión
    activa de la API sobre `TLSv1.3 (TLS_AES_256_GCM_SHA384)`, `14`
    migraciones aplicadas, `0` pendientes y `26` tablas.
  - Smoke test y reinicio: `200 Healthy` en `PORT=18080`, Swagger
    deshabilitado (`HTTP 404`), CORS verificado, `Register`/`Login` (`200`),
    `POST /api/training-profile` (`201`) + `GET /api/training-profile/me`
    (`200`), reinicio limpio con preservación de identidad y perfil,
    idempotencia del `DatabaseSeeder` (37/24/45/28 sin cambios), cero secretos
    filtrados, cero excepciones no controladas y limpieza completa.
  - **Validación definitiva con acciones Node.js 24 fijadas por SHA:**
    - Workflow: `Backend Container Validation #2` —
      [Run 46304863123](https://github.com/SosaUlises/entrenate/actions/runs/46304863123)
      / [Job 141477780693](https://github.com/SosaUlises/entrenate/actions/runs/46304863123/job/141477780693).
    - Commit validado: `1dbfa82` (`SUCCESS`, duración `1m 28s`).
    - Resultado: todos los pasos aprobados (build e inspección de imagen,
      PostgreSQL 18.1 con TLS, 14 migraciones explícitas, smoke test en
      `Production` con reinicio y limpieza de recursos) y `0` anotaciones de
      advertencia (advertencia `Node.js 20 is deprecated` eliminada).
- **Interpretación de resultados:** al finalizar, el workflow publica una tabla
  en **GitHub Actions Step Summary** con evidencia no sensible de cada etapa.
  Cualquier comprobación obligatoria incumplida hace fallar el job de forma
  explícita (sin `continue-on-error`).
- **Diagnóstico básico:**
  - Si falla `Build and inspect Docker image`, revisar compatibilidad de
    `backend/Dockerfile` con `global.json` y el restore/publish en Linux.
  - Si falla `Start isolated PostgreSQL 18.1 with TLS`, revisar la creación de
    certificados o `scripts/ci/postgres-tls-init.sh`.
  - Si falla `Apply EF Core migrations explicitly over TLS`, revisar el paso de
    `has-pending-model-changes`, la cadena TLS (`VerifyFull`) o el manifiesto
    `.config/dotnet-tools.json`.
  - Si falla `Start API container in Production mode` o el smoke test, revisar
    el código de salida del contenedor, la validación de variables obligatorias
    en `Production` o el contrato HTTP del paso fallido.

### Verificación posterior al deploy

```text
GET https://entrenate.onrender.com/health
```

Debe responder `200` con `Healthy`. Swagger no debe estar disponible en
producción y una petición CORS desde un origen no declarado no debe recibir
headers de permiso.

## Referencias operativas

- Render Docker: https://render.com/docs/docker
- Render web services y puerto: https://render.com/docs/web-services
- Render health checks: https://render.com/docs/health-checks
- Render persistent disks: https://render.com/docs/disks
- ASP.NET Core detrás de proxy: https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer
- Neon connection strings: https://neon.com/docs/connect/connect-from-any-app
