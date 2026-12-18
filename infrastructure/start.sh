#!/usr/bin/env bash
# softhouse - local docker compose stack (bash). Same commands as start.ps1 - keep the two in step.
#   ./start.sh --init-env   # once: .env from .env-sample
#   ./start.sh              # up, status, addresses
#   ./start.sh --aspire     # instead of compose: everything, hosts and gateway included, in the Aspire dashboard
set -euo pipefail

# ================================ SETTINGS ================================
TITLE="softhouse - local stack"
DEFAULT_LOG_SERVICE="postgres"        # --logs without a service name
ASPIRE_APPHOST="../src/platform/SoftHouse.AppHost/SoftHouse.AppHost.csproj"
ASPIRE_VOLUME="softhouse-aspire-postgres"   # the name in AppHost.cs

print_endpoints() {
    echo "Endpoints:"
    echo "  PostgreSQL:  127.0.0.1:${PostgresPort:-5442}   (databases softhouse_sales, softhouse_operations)"
    echo "  RabbitMQ:    127.0.0.1:${RabbitMqPort:-5682}   (vhost softhouse)"
    echo "  RabbitMQ UI: http://127.0.0.1:${RabbitMqManagementPort:-15682}   (user: ${RabbitMqUser:-softhouse})"
    echo "  Redis:       127.0.0.1:${RedisPort:-6389}"
    echo "  Keycloak:    http://localhost:${KeycloakPort:-5125}/admin   (user: admin; demo accounts: docs/login.md)"
    echo ""
    echo "Databases are migrated on up (sales-migrator, operations-migrator); again: ./start.sh --migrate [target]"
    echo "Hosts run with dotnet run for now, e.g.: dotnet run --project ../src/sales-service/SoftHouse.Sales.Api"
}
# ==========================================================================

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

# Aspire has its own containers and needs neither compose nor .env.
case "${1:-}" in
    --aspire)
        command -v aspire >/dev/null 2>&1 || {
            echo "Aspire CLI not found: dotnet tool install --global Aspire.Cli" >&2; exit 1
        }
        exec aspire run --apphost "$ASPIRE_APPHOST" ;;
    --aspire-reset)
        read -r -p "Delete Aspire's databases (volume $ASPIRE_VOLUME)? [y/N] " answer
        [[ "$answer" == [yY] ]] || { echo "Nothing deleted."; exit 0; }
        # Fails while the AppHost runs: stop it first (Ctrl+C or aspire stop).
        docker volume rm -f "$ASPIRE_VOLUME"; exit 0 ;;
esac

# Compose v2 plugin, otherwise the standalone binary.
if docker compose version >/dev/null 2>&1; then
    COMPOSE=(docker compose)
elif command -v docker-compose >/dev/null 2>&1; then
    COMPOSE=(docker-compose)
else
    echo "Docker Compose not found." >&2; exit 1
fi

# Values from .env for the summary only - compose reads .env by itself.
if [ -f .env ]; then
    set -a
    # shellcheck disable=SC1091
    source .env
    set +a
fi

usage() {
    cat <<USAGE
Usage: ./start.sh [OPTIONS]

Options:
  --build, -b             Rebuild images before start
  --foreground, -f        Run in foreground (logs in terminal)
  --logs, -l [svc]        Follow logs (default: ${DEFAULT_LOG_SERVICE})
  --status, --ps          Show containers
  --config                Validate the compose file and .env (docker compose config)
  --stop-service, -s svc  Stop one service
  --restart, -r svc       Rebuild and recreate one service
  --migrate, -m [target]  Rebuild the migrator and run it: sales, operations or all (default)
                          add --dry-run to print the pending SQL and change nothing
  --init-env              Create .env from .env-sample
  --stop                  Stop and remove containers (data is kept)
  --clean, -c             Remove containers AND volumes (all data)
  --aspire                Run everything with Aspire instead: databases, migrators, hosts, gateway, dashboard
  --aspire-reset          Delete Aspire's databases (asks first)
  --help, -h              Show this help
USAGE
}

require_env() {
    if [ ! -f .env ] && [ -f .env-sample ]; then
        echo "Missing .env - run: ./start.sh --init-env  (copies .env-sample)" >&2
        exit 1
    fi
}

BUILD_ARG=()
DETACH_ARG=(-d)

while [[ $# -gt 0 ]]; do
    case $1 in
        -b|--build) BUILD_ARG=(--build); shift ;;
        -f|--foreground) DETACH_ARG=(); shift ;;
        -l|--logs)
            service="$DEFAULT_LOG_SERVICE"
            if [[ -n "${2:-}" && "$2" != -* ]]; then service="$2"; fi
            "${COMPOSE[@]}" logs -f "$service"; exit 0 ;;
        --ps|--status) "${COMPOSE[@]}" ps -a; exit 0 ;;
        --config) require_env; "${COMPOSE[@]}" config -q && echo "Compose file OK"; exit 0 ;;
        -s|--stop-service)
            [[ -n "${2:-}" ]] || { echo "--stop-service needs a service name" >&2; exit 1; }
            "${COMPOSE[@]}" stop "$2"; exit 0 ;;
        -r|--restart)
            [[ -n "${2:-}" ]] || { echo "--restart needs a service name" >&2; exit 1; }
            require_env
            "${COMPOSE[@]}" up -d --build --no-deps --force-recreate "$2"; exit 0 ;;
        -m|--migrate)
            require_env
            shift
            target="all"
            if [[ -n "${1:-}" && "$1" != -* ]]; then target="$1"; shift; fi
            dry_run=()
            if [[ "${1:-}" == "--dry-run" ]]; then dry_run=(--dry-run); shift; fi
            case "$target" in
                sales|operations) services=("$target") ;;
                all) services=(sales operations) ;;
                *) echo "--migrate target: sales, operations or all" >&2; exit 1 ;;
            esac
            "${COMPOSE[@]}" build sales-migrator
            for t in "${services[@]}"; do
                echo "== $t"
                "${COMPOSE[@]}" run --rm "$t-migrator" --target "$t" "${dry_run[@]}"
            done
            exit 0 ;;
        --init-env)
            if [ -f .env ]; then echo ".env already exists - not overwriting"; exit 0; fi
            cp .env-sample .env && echo ".env created from .env-sample - review the values"; exit 0 ;;
        --stop) "${COMPOSE[@]}" down; exit 0 ;;
        -c|--clean)
            echo "Removing containers and volumes..."
            "${COMPOSE[@]}" down -v --remove-orphans
            echo "Clean complete."; exit 0 ;;
        -h|--help) usage; exit 0 ;;
        *) echo "Unknown option: $1"; echo ""; usage; exit 1 ;;
    esac
done

require_env

echo "=========================================="
echo "  $TITLE"
echo "=========================================="
echo ""
echo "Starting services..."
"${COMPOSE[@]}" up "${BUILD_ARG[@]}" "${DETACH_ARG[@]}"

if [ ${#DETACH_ARG[@]} -gt 0 ]; then
    echo ""
    "${COMPOSE[@]}" ps -a --format 'table {{.Service}}\t{{.Status}}'
    echo ""
    print_endpoints
    echo ""
    echo "Commands: ./start.sh --logs [svc] | --status | --stop | --clean | --help"
fi
