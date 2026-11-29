#!/usr/bin/env bash
set -euo pipefail

# Initializes ephemeral TLS configuration inside the isolated PostgreSQL 18.1
# container during docker-entrypoint-initdb.d execution (runs as user 'postgres').

cp /ci-certs/server.crt "${PGDATA}/server.crt"
cp /ci-certs/server.key "${PGDATA}/server.key"
cp /ci-certs/ca.crt "${PGDATA}/ca.crt"

chmod 600 "${PGDATA}/server.key"
chmod 644 "${PGDATA}/server.crt" "${PGDATA}/ca.crt"

cat <<'EOF' >> "${PGDATA}/postgresql.conf"

# Ephemeral CI TLS configuration
ssl = on
ssl_cert_file = 'server.crt'
ssl_key_file = 'server.key'
ssl_ca_file = 'ca.crt'
ssl_min_protocol_version = 'TLSv1.2'
EOF

cat <<'EOF' > "${PGDATA}/pg_hba.conf"
# Local Unix socket for container health and administrative queries
local   all             all                                     trust
# Require TLS for all TCP connections (IPv4 and IPv6)
hostssl all             all             0.0.0.0/0               scram-sha-256
hostssl all             all             ::/0                    scram-sha-256
EOF
