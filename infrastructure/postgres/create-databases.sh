#!/usr/bin/env bash
# One database and one owner role per monolith. Idempotent: safe on every `docker compose up`.
# The role owns its database, so the migrator (Marten, Wolverine) can create schemas in it.
set -euo pipefail

ensure() {
  local db=$1 user=$2 password=$3
  # psql variables (:'x') quote the values - no SQL built from raw strings.
  psql -v ON_ERROR_STOP=1 -v db="$db" -v usr="$user" -v pwd="$password" <<'SQL'
SELECT format('CREATE ROLE %I LOGIN', :'usr')
 WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = :'usr') \gexec
-- Always set: a password changed in .env applies on the next `up`.
SELECT format('ALTER ROLE %I PASSWORD %L', :'usr', :'pwd') \gexec
SELECT format('CREATE DATABASE %I OWNER %I', :'db', :'usr')
 WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = :'db') \gexec
SQL
  echo "database $db, owner $user: ready"
}

ensure "$SALES_DB" "$SALES_USER" "$SALES_PASSWORD"
ensure "$OPERATIONS_DB" "$OPERATIONS_USER" "$OPERATIONS_PASSWORD"
