#!/usr/bin/env bash
set -euo pipefail

# Runtime smoke test for the Entrenate API Linux container in Production mode.
# Expects the API container and isolated PostgreSQL TLS container to be running.
# Never prints passwords, JWTs, API keys, connection strings, or private certs.

: "${API_CONTAINER:?API_CONTAINER is required}"
: "${PG_CONTAINER:?PG_CONTAINER is required}"
: "${API_PORT:?API_PORT is required}"
: "${ALLOWED_ORIGIN:?ALLOWED_ORIGIN is required}"
: "${PG_USER:?PG_USER is required}"
: "${PG_DB:?PG_DB is required}"
: "${WORK_DIR:?WORK_DIR is required}"
: "${MASKED_SECRETS_FILE:?MASKED_SECRETS_FILE is required}"
: "${EVIDENCE_FILE:?EVIDENCE_FILE is required}"

BASE_URL="http://127.0.0.1:${API_PORT}"

fail() {
  echo "::error::$1"
  exit 1
}

record_evidence() {
  local key="$1"
  local value="$2"
  printf '%s=%s\n' "${key}" "${value}" >> "${EVIDENCE_FILE}"
}

psql_scalar() {
  local sql="$1"
  docker exec "${PG_CONTAINER}" psql -U "${PG_USER}" -d "${PG_DB}" -v ON_ERROR_STOP=1 -tAc "${sql}" | tr -d '[:space:]'
}

psql_query() {
  local sql="$1"
  docker exec "${PG_CONTAINER}" psql -U "${PG_USER}" -d "${PG_DB}" -v ON_ERROR_STOP=1 -tAc "${sql}"
}

wait_for_health() {
  local attempts=30
  local code=""
  local body=""

  for _ in $(seq 1 "${attempts}"); do
    code="$(curl -sS -o "${WORK_DIR}/health.body" -w '%{http_code}' "${BASE_URL}/health" || true)"
    body="$(cat "${WORK_DIR}/health.body" 2>/dev/null || true)"
    if [[ "${code}" == "200" && "${body}" == "Healthy" ]]; then
      return 0
    fi
    sleep 1
  done

  fail "GET /health did not return 200 Healthy within ${attempts}s (last status: ${code:-none})."
}

# Migration IDs come from the checked-in EF migration metadata.
# Catalog counts reflect the DatabaseSeeder catalog and must be updated
# intentionally when seed data evolves.
assert_catalog_and_migrations() {
  local phase="$1"
  local migrations expected_migration_ids actual_migration_ids ejercicios equipamientos ej_eq sec_musc

  expected_migration_ids="$(find backend/src/Entrenate.Infrastructure/Persistence/Migrations -maxdepth 1 -name '*.Designer.cs' -printf '%f\n' | sed -nE 's/^([0-9]{14}_[[:alnum:]_]+)\.Designer\.cs$/\1/p' | LC_ALL=C sort -u)"
  [[ -n "${expected_migration_ids}" ]] || fail "[${phase}] No migration metadata found."
  actual_migration_ids="$(psql_query 'SELECT "MigrationId" FROM "__EFMigrationsHistory";' | LC_ALL=C sort -u)"
  if ! diff -u <(printf '%s\n' "${expected_migration_ids}") <(printf '%s\n' "${actual_migration_ids}"); then
    fail "[${phase}] Applied migration IDs do not match the project."
  fi
  migrations="$(printf '%s\n' "${actual_migration_ids}" | wc -l | tr -d '[:space:]')"
  ejercicios="$(psql_scalar 'SELECT COUNT(*) FROM "Ejercicios";')"
  equipamientos="$(psql_scalar 'SELECT COUNT(*) FROM "Equipamientos";')"
  ej_eq="$(psql_scalar 'SELECT COUNT(*) FROM "EjercicioEquipamientos";')"
  sec_musc="$(psql_scalar 'SELECT COUNT(*) FROM "EjercicioGruposMuscularesSecundarios";')"

  [[ "${ejercicios}" == "37" ]] || fail "[${phase}] Expected 37 seeded exercises, found ${ejercicios}."
  [[ "${equipamientos}" == "24" ]] || fail "[${phase}] Expected 24 seeded equipment items, found ${equipamientos}."
  [[ "${ej_eq}" == "45" ]] || fail "[${phase}] Expected 45 exercise-equipment links, found ${ej_eq}."
  [[ "${sec_musc}" == "28" ]] || fail "[${phase}] Expected 28 secondary muscle links, found ${sec_musc}."

  echo "[${phase}] Verified schema & seed counts: migrations=${migrations}, exercises=${ejercicios}, equipment=${equipamientos}, exercise_equipment=${ej_eq}, secondary_muscles=${sec_musc}."
}

echo "=== 1. Verify non-privileged runtime user ==="
RUNTIME_USER="$(docker exec "${API_CONTAINER}" id -un)"
RUNTIME_UID="$(docker exec "${API_CONTAINER}" id -u)"
[[ "${RUNTIME_USER}" == "app" ]] || fail "Expected container user 'app', found '${RUNTIME_USER}'."
[[ "${RUNTIME_UID}" != "0" ]] || fail "Container must not run as root (uid 0)."
echo "Runtime user verified: ${RUNTIME_USER} (uid=${RUNTIME_UID})."
record_evidence "RUNTIME_USER" "${RUNTIME_USER} (uid=${RUNTIME_UID})"

echo "=== 2. Verify non-standard PORT and GET /health ==="
wait_for_health
echo "GET /health on port ${API_PORT} returned 200 Healthy."
record_evidence "HEALTH_INITIAL" "200 Healthy on PORT=${API_PORT}"

echo "=== 3. Verify Swagger is disabled in Production ==="
SWAGGER_UI_CODE="$(curl -sS -o /dev/null -w '%{http_code}' "${BASE_URL}/swagger/index.html")"
SWAGGER_JSON_CODE="$(curl -sS -o /dev/null -w '%{http_code}' "${BASE_URL}/swagger/v1/swagger.json")"
[[ "${SWAGGER_UI_CODE}" == "404" ]] || fail "Expected 404 for /swagger/index.html in Production, got ${SWAGGER_UI_CODE}."
[[ "${SWAGGER_JSON_CODE}" == "404" ]] || fail "Expected 404 for /swagger/v1/swagger.json in Production, got ${SWAGGER_JSON_CODE}."
echo "Swagger disabled in Production (UI=${SWAGGER_UI_CODE}, JSON=${SWAGGER_JSON_CODE})."
record_evidence "SWAGGER_PRODUCTION" "Disabled (HTTP 404)"

echo "=== 4. Verify Production CORS enforcement ==="
UNTRUSTED_CORS_HEADERS="${WORK_DIR}/cors-untrusted.headers"
ALLOWED_CORS_HEADERS="${WORK_DIR}/cors-allowed.headers"

curl -sS -D "${UNTRUSTED_CORS_HEADERS}" -o /dev/null \
  -X OPTIONS \
  -H "Origin: https://untrusted-origin.invalid" \
  -H "Access-Control-Request-Method: POST" \
  "${BASE_URL}/api/auth/login"

if grep -iq '^access-control-allow-origin:' "${UNTRUSTED_CORS_HEADERS}"; then
  fail "Untrusted origin received an Access-Control-Allow-Origin header."
fi

curl -sS -D "${ALLOWED_CORS_HEADERS}" -o /dev/null \
  -X OPTIONS \
  -H "Origin: ${ALLOWED_ORIGIN}" \
  -H "Access-Control-Request-Method: POST" \
  "${BASE_URL}/api/auth/login"

if ! grep -iq "^access-control-allow-origin:[[:space:]]*${ALLOWED_ORIGIN}" "${ALLOWED_CORS_HEADERS}"; then
  fail "Declared HTTPS origin did not receive expected Access-Control-Allow-Origin header."
fi
echo "CORS enforcement verified (untrusted rejected, declared HTTPS origin allowed)."
record_evidence "CORS_CHECK" "Passed (untrusted rejected, declared HTTPS allowed)"

echo "=== 5. Verify initial migrations and DatabaseSeeder ==="
assert_catalog_and_migrations "pre-restart"
record_evidence "SEED_INITIAL" "37 exercises, 24 equipment, 45 links, 28 secondary muscles"

echo "=== 6. Register and login synthetic user ==="
SMOKE_SUFFIX="$(openssl rand -hex 6)"
SMOKE_EMAIL="ci-smoke-${SMOKE_SUFFIX}@example.invalid"
SMOKE_PASSWORD="CiSmoke9${SMOKE_SUFFIX}"
echo "::add-mask::${SMOKE_PASSWORD}"
printf '%s\n' "${SMOKE_PASSWORD}" >> "${MASKED_SECRETS_FILE}"

REGISTER_PAYLOAD="$(jq -nc --arg nombre "CI Smoke User" --arg email "${SMOKE_EMAIL}" --arg password "${SMOKE_PASSWORD}" \
  '{nombre: $nombre, email: $email, password: $password}')"

REGISTER_CODE="$(curl -sS -o "${WORK_DIR}/register.json" -w '%{http_code}' \
  -X POST \
  -H "Content-Type: application/json" \
  -d "${REGISTER_PAYLOAD}" \
  "${BASE_URL}/api/auth/register")"
[[ "${REGISTER_CODE}" == "200" ]] || fail "POST /api/auth/register failed with HTTP ${REGISTER_CODE}."

USER_ID="$(jq -r '.userId // empty' "${WORK_DIR}/register.json")"
REGISTER_TOKEN="$(jq -r '.token // empty' "${WORK_DIR}/register.json")"
[[ -n "${USER_ID}" && -n "${REGISTER_TOKEN}" ]] || fail "Register response missing userId or token."
echo "::add-mask::${REGISTER_TOKEN}"
printf '%s\n' "${REGISTER_TOKEN}" >> "${MASKED_SECRETS_FILE}"

LOGIN_PAYLOAD="$(jq -nc --arg email "${SMOKE_EMAIL}" --arg password "${SMOKE_PASSWORD}" \
  '{email: $email, password: $password}')"

LOGIN_CODE="$(curl -sS -o "${WORK_DIR}/login.json" -w '%{http_code}' \
  -X POST \
  -H "Content-Type: application/json" \
  -d "${LOGIN_PAYLOAD}" \
  "${BASE_URL}/api/auth/login")"
[[ "${LOGIN_CODE}" == "200" ]] || fail "POST /api/auth/login failed with HTTP ${LOGIN_CODE}."

LOGIN_USER_ID="$(jq -r '.userId // empty' "${WORK_DIR}/login.json")"
ACCESS_TOKEN="$(jq -r '.token // empty' "${WORK_DIR}/login.json")"
[[ "${LOGIN_USER_ID}" == "${USER_ID}" && -n "${ACCESS_TOKEN}" ]] || fail "Login response mismatch or missing token."
echo "::add-mask::${ACCESS_TOKEN}"
printf '%s\n' "${ACCESS_TOKEN}" >> "${MASKED_SECRETS_FILE}"

echo "Synthetic user registered and authenticated successfully."
record_evidence "AUTH_FLOW" "Register (200) and Login (200) passed"

echo "=== 7. Verify authenticated reads ==="
ME_CODE="$(curl -sS -o "${WORK_DIR}/me.json" -w '%{http_code}' \
  -H "Authorization: Bearer ${ACCESS_TOKEN}" \
  "${BASE_URL}/api/auth/me")"
[[ "${ME_CODE}" == "200" ]] || fail "GET /api/auth/me failed with HTTP ${ME_CODE}."
ME_EMAIL="$(jq -r '.email // empty' "${WORK_DIR}/me.json")"
[[ "${ME_EMAIL}" == "${SMOKE_EMAIL}" ]] || fail "GET /api/auth/me returned unexpected email."

EXERCISES_CODE="$(curl -sS -o "${WORK_DIR}/exercises.json" -w '%{http_code}' \
  -H "Authorization: Bearer ${ACCESS_TOKEN}" \
  "${BASE_URL}/api/exercises")"
[[ "${EXERCISES_CODE}" == "200" ]] || fail "GET /api/exercises failed with HTTP ${EXERCISES_CODE}."
EXERCISES_API_COUNT="$(jq 'length' "${WORK_DIR}/exercises.json")"
[[ "${EXERCISES_API_COUNT}" == "37" ]] || fail "GET /api/exercises expected 37 items, got ${EXERCISES_API_COUNT}."

EQUIPMENT_CODE="$(curl -sS -o "${WORK_DIR}/equipment.json" -w '%{http_code}' \
  -H "Authorization: Bearer ${ACCESS_TOKEN}" \
  "${BASE_URL}/api/equipment")"
[[ "${EQUIPMENT_CODE}" == "200" ]] || fail "GET /api/equipment failed with HTTP ${EQUIPMENT_CODE}."
EQUIPMENT_API_COUNT="$(jq 'length' "${WORK_DIR}/equipment.json")"
[[ "${EQUIPMENT_API_COUNT}" == "24" ]] || fail "GET /api/equipment expected 24 items, got ${EQUIPMENT_API_COUNT}."
FIRST_EQUIPMENT_ID="$(jq -r '.[0].id // empty' "${WORK_DIR}/equipment.json")"
[[ -n "${FIRST_EQUIPMENT_ID}" ]] || fail "Could not extract equipment ID from GET /api/equipment."

echo "Authenticated reads verified (/api/auth/me, /api/exercises=37, /api/equipment=24)."

echo "=== 8. Verify active PostgreSQL TLS session from API container ==="
TLS_SESSION_INFO="$(psql_query "SELECT COALESCE(string_agg(DISTINCT s.version || ' (' || s.cipher || ')', ', '), '') FROM pg_stat_activity a JOIN pg_stat_ssl s ON a.pid = s.pid WHERE a.application_name = 'entrenate-api-ci' AND s.ssl = true;")"
NON_TLS_COUNT="$(psql_scalar "SELECT COUNT(*) FROM pg_stat_activity a JOIN pg_stat_ssl s ON a.pid = s.pid WHERE a.application_name = 'entrenate-api-ci' AND s.ssl = false;")"

[[ -n "${TLS_SESSION_INFO}" ]] || fail "No active TLS session found in pg_stat_ssl for application_name='entrenate-api-ci'."
[[ "${NON_TLS_COUNT}" == "0" ]] || fail "Found ${NON_TLS_COUNT} non-TLS PostgreSQL sessions for API container."
echo "Active PostgreSQL TLS session verified: ${TLS_SESSION_INFO}."
record_evidence "PG_TLS_SESSION" "${TLS_SESSION_INFO}"

echo "=== 9. Authenticated write and read-back before restart ==="
PROFILE_PAYLOAD="$(jq -nc --arg eqId "${FIRST_EQUIPMENT_ID}" '{
  objetivo: 1,
  nivelExperiencia: 2,
  edad: 28,
  sexo: 1,
  pesoKg: 78.5,
  diasEntrenamientoPorSemana: 3,
  duracionSesionMinutos: 60,
  entornoEntrenamiento: 4,
  diasPreferidos: [1, 3, 5],
  equipamientoIds: [$eqId]
}')"

CREATE_PROFILE_CODE="$(curl -sS -o "${WORK_DIR}/profile-create.json" -w '%{http_code}' \
  -X POST \
  -H "Authorization: Bearer ${ACCESS_TOKEN}" \
  -H "Content-Type: application/json" \
  -d "${PROFILE_PAYLOAD}" \
  "${BASE_URL}/api/training-profile")"
[[ "${CREATE_PROFILE_CODE}" == "201" ]] || fail "POST /api/training-profile failed with HTTP ${CREATE_PROFILE_CODE}."
PROFILE_ID="$(jq -r '.id // empty' "${WORK_DIR}/profile-create.json")"
[[ -n "${PROFILE_ID}" ]] || fail "POST /api/training-profile response missing id."

READ_PROFILE_CODE="$(curl -sS -o "${WORK_DIR}/profile-pre.json" -w '%{http_code}' \
  -H "Authorization: Bearer ${ACCESS_TOKEN}" \
  "${BASE_URL}/api/training-profile/me")"
[[ "${READ_PROFILE_CODE}" == "200" ]] || fail "GET /api/training-profile/me failed with HTTP ${READ_PROFILE_CODE}."

PRE_ID="$(jq -r '.id // empty' "${WORK_DIR}/profile-pre.json")"
PRE_EDAD="$(jq -r '.edad // empty' "${WORK_DIR}/profile-pre.json")"
PRE_DIAS="$(jq -r '.diasEntrenamientoPorSemana // empty' "${WORK_DIR}/profile-pre.json")"
PRE_EQ="$(jq -r '.equipamientos[0].id // empty' "${WORK_DIR}/profile-pre.json")"

[[ "${PRE_ID}" == "${PROFILE_ID}" ]] || fail "Profile ID mismatch before restart."
[[ "${PRE_EDAD}" == "28" && "${PRE_DIAS}" == "3" && "${PRE_EQ}" == "${FIRST_EQUIPMENT_ID}" ]] || fail "Persisted profile fields mismatch before restart."
echo "Training profile persisted and read back before restart."
record_evidence "WRITE_READ_PRE_RESTART" "POST /api/training-profile (201) + GET /api/training-profile/me (200)"

echo "=== 10. Controlled container restart ==="
docker restart "${API_CONTAINER}" >/dev/null
wait_for_health
echo "Container restarted cleanly and GET /health returned 200 Healthy."
record_evidence "RESTART_HEALTH" "Clean restart + 200 Healthy"

echo "=== 11. Verify persistence after container restart ==="
LOGIN_POST_CODE="$(curl -sS -o "${WORK_DIR}/login-post.json" -w '%{http_code}' \
  -X POST \
  -H "Content-Type: application/json" \
  -d "${LOGIN_PAYLOAD}" \
  "${BASE_URL}/api/auth/login")"
[[ "${LOGIN_POST_CODE}" == "200" ]] || fail "Post-restart login failed with HTTP ${LOGIN_POST_CODE}."
POST_TOKEN="$(jq -r '.token // empty' "${WORK_DIR}/login-post.json")"
[[ -n "${POST_TOKEN}" ]] || fail "Post-restart login missing token."
echo "::add-mask::${POST_TOKEN}"
printf '%s\n' "${POST_TOKEN}" >> "${MASKED_SECRETS_FILE}"

READ_POST_CODE="$(curl -sS -o "${WORK_DIR}/profile-post.json" -w '%{http_code}' \
  -H "Authorization: Bearer ${POST_TOKEN}" \
  "${BASE_URL}/api/training-profile/me")"
[[ "${READ_POST_CODE}" == "200" ]] || fail "Post-restart GET /api/training-profile/me failed with HTTP ${READ_POST_CODE}."

POST_ID="$(jq -r '.id // empty' "${WORK_DIR}/profile-post.json")"
POST_EDAD="$(jq -r '.edad // empty' "${WORK_DIR}/profile-post.json")"
POST_DIAS="$(jq -r '.diasEntrenamientoPorSemana // empty' "${WORK_DIR}/profile-post.json")"
POST_EQ="$(jq -r '.equipamientos[0].id // empty' "${WORK_DIR}/profile-post.json")"

[[ "${POST_ID}" == "${PROFILE_ID}" ]] || fail "Profile ID did not persist across container restart."
[[ "${POST_EDAD}" == "28" && "${POST_DIAS}" == "3" && "${POST_EQ}" == "${FIRST_EQUIPMENT_ID}" ]] || fail "Profile fields changed after container restart."
echo "Post-restart persistence verified."
record_evidence "PERSISTENCE_POST_RESTART" "Passed (identity and training profile preserved)"

echo "=== 12. Verify DatabaseSeeder idempotency and TLS after restart ==="
assert_catalog_and_migrations "post-restart"

TLS_POST_INFO="$(psql_query "SELECT COALESCE(string_agg(DISTINCT s.version || ' (' || s.cipher || ')', ', '), '') FROM pg_stat_activity a JOIN pg_stat_ssl s ON a.pid = s.pid WHERE a.application_name = 'entrenate-api-ci' AND s.ssl = true;")"
[[ -n "${TLS_POST_INFO}" ]] || fail "No active TLS session found after container restart."
record_evidence "SEED_IDEMPOTENCY" "Passed (counts unchanged after restart)"

echo "=== 13. Safe diagnostics audit (container logs) ==="
docker logs "${API_CONTAINER}" > "${WORK_DIR}/api.log" 2>&1

while IFS= read -r secret_val; do
  [[ -z "${secret_val}" ]] && continue
  if grep -Fq "${secret_val}" "${WORK_DIR}/api.log"; then
    fail "Sensitive synthetic secret leaked into container logs."
  fi
done < "${MASKED_SECRETS_FILE}"

if grep -Eiq 'Password=|ConnectionStrings__|Unhandled exception' "${WORK_DIR}/api.log"; then
  fail "Container logs contain sensitive connection pattern or unhandled exception."
fi

if ! grep -Fq 'El catálogo de equipamientos ya está actualizado.' "${WORK_DIR}/api.log" || \
   ! grep -Fq 'El catálogo de ejercicios ya está actualizado.' "${WORK_DIR}/api.log"; then
  fail "Expected idempotent DatabaseSeeder confirmation logs after restart were not found."
fi

echo "Container logs passed safe diagnostics audit (no secrets, no unhandled exceptions, idempotent seeder confirmed)."
record_evidence "SAFE_DIAGNOSTICS" "Passed (zero leaked secrets, zero unhandled exceptions)"
