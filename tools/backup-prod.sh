#!/usr/bin/env bash
#
# Copy the production Azure SQL database into THIS checkout's local SQL Server container, scrubbed
# of every stored credential, so a migration can be tried against real pre-migration rows.
#
# Steps:
#   1. Find this checkout's SQL container (from .aspire-instance.json) and refuse if it isn't running
#   2. Export production to a .bacpac with sqlpackage, signed in as you through Entra ID (az login).
#      Read-only: an export never writes to the production database.
#   3. Drop this checkout's local database and import the .bacpac into it
#   4. Scrub the copy: run tools/sql/scrub-credentials.sql, which blanks every stored credential and
#      fails if any is left. A failed scrub fails this script, and the copy must be dropped.
#   5. Print row counts, then start the stack with --skip-seed (you do this; see the end)
#
# Production stays read-only. With --open-firewall it adds a temporary firewall rule for this
# machine's public IP to the SQL server, and removes it when the script exits however it exits.
# Nothing else is written to Azure: no storage account, no export service, no keys listed.
#
# Prerequisites:
#   - az CLI signed in (`az login`) as a member of the SQL admin group (AZURE_SQL_ADMIN_GROUP in
#     tools/project.conf), the only way into an Entra-only server
#   - This checkout's stack running (./tools/run-dev.sh, or ./tools/worktree.sh up in a worktree).
#     The import goes into the SQL container named in this checkout's .aspire-instance.json, never
#     just the first one Docker lists: with several worktree stacks up, that could be another
#     worktree's database, and the import drops it. (That happened in TurfHand: the first version
#     took whichever SQL container Docker listed first.)
#   - sqlpackage (`dotnet tool install -g microsoft.sqlpackage`); installed for you if missing
#
# Usage:
#   ./tools/backup-prod.sh                    Export + local import
#   ./tools/backup-prod.sh --export           Export only (no local import)
#   ./tools/backup-prod.sh --import           Import the last export only (no export)
#   ./tools/backup-prod.sh --open-firewall    Also open (then close) a firewall rule for this machine
#
# Then:  ./tools/worktree.sh up --skip-seed   (or ./tools/run-dev.sh --skip-seed), so the web app
# applies pending migrations to production's rows and dev seed data doesn't land on top of them.

set -uo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
# shellcheck source=tools/project.conf
. "$SCRIPT_DIR/project.conf"

RESOURCE_GROUP="$AZURE_RESOURCE_GROUP"
SQL_DATABASE="$AZURE_SQL_DATABASE"
LOCAL_DB_NAME="DefaultConnection"           # the database name the AppHost gives the web app
SCRUB_SQL="$SCRIPT_DIR/sql/scrub-credentials.sql"

# Outside /tmp on purpose: `wsl --shutdown` can wipe /tmp, and a lost bacpac is a full re-export.
# Readable only by you: until the import scrubs it, it holds every credential production stores.
CACHE_DIR="${XDG_CACHE_HOME:-$HOME/.cache}/templateapp"
LOCAL_BACPAC="$CACHE_DIR/prod.bacpac"

DO_EXPORT=true
DO_IMPORT=true
OPEN_FIREWALL=false
for arg in "$@"; do
    case "$arg" in
        --export)        DO_IMPORT=false ;;
        --import)        DO_EXPORT=false ;;
        --open-firewall) OPEN_FIREWALL=true ;;
        --help|-h)       sed -n '2,36p' "${BASH_SOURCE[0]}" | sed 's/^# \?//'; exit 0 ;;
        *)               echo "Unknown argument: $arg (try --help)"; exit 1 ;;
    esac
done

red()    { echo -e "\e[31m$1\e[0m"; }
yellow() { echo -e "\e[33m$1\e[0m"; }
green()  { echo -e "\e[32m$1\e[0m"; }

echo "=== Template App - production database copy ==="
echo ""

# ============================================================
# The local SQL container to import into: this checkout's own.
# ============================================================
# Checked before the export, so a full run fails in seconds rather than after it.
if [ "$DO_IMPORT" = true ]; then
    INSTANCE_FILE="$REPO_ROOT/.aspire-instance.json"
    SQL_CONTAINER=$(sed -n 's/.*"sqlContainer"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$INSTANCE_FILE" 2>/dev/null | head -1)
    if [ -z "$SQL_CONTAINER" ]; then
        red "No SQL container recorded for this checkout ($INSTANCE_FILE)."
        echo "Start this checkout's stack first: ./tools/run-dev.sh, or ./tools/worktree.sh up in a worktree."
        exit 1
    fi
    CONTAINER_ID=$(docker ps --filter "name=^${SQL_CONTAINER}\$" --format "{{.ID}}" | head -1)
    if [ -z "$CONTAINER_ID" ]; then
        red "This checkout's SQL container ($SQL_CONTAINER) isn't running."
        echo "Start this checkout's stack first: ./tools/run-dev.sh, or ./tools/worktree.sh up in a worktree."
        exit 1
    fi
    [ -f "$SCRUB_SQL" ] || { red "No scrub script at $SCRUB_SQL; refusing to import production data without one."; exit 1; }
    echo "  Importing into: $SQL_CONTAINER ($REPO_ROOT)"
    echo ""
fi

SQLPACKAGE=$(command -v sqlpackage 2>/dev/null || echo "$HOME/.dotnet/tools/sqlpackage")
if [ ! -x "$SQLPACKAGE" ]; then
    echo "  Installing sqlpackage..."
    dotnet tool install -g microsoft.sqlpackage 2>&1 | tail -1
    SQLPACKAGE="$HOME/.dotnet/tools/sqlpackage"
fi

# ============================================================
# EXPORT: Azure SQL -> local .bacpac (read-only)
# ============================================================
if [ "$DO_EXPORT" = true ]; then
    yellow "[1/2] Finding the production SQL server..."
    # tr -d '\r': the Windows az CLI, if that is the one on PATH under WSL, ends -o tsv lines with \r,
    # and the next call then fails with a misleading "not found".
    SQL_SERVER=$(az sql server list -g "$RESOURCE_GROUP" --query "[0].name" -o tsv 2>/dev/null | tr -d '\r')
    SQL_FQDN=$(az sql server list -g "$RESOURCE_GROUP" --query "[0].fullyQualifiedDomainName" -o tsv 2>/dev/null | tr -d '\r')
    if [ -z "$SQL_FQDN" ]; then
        red "No SQL server found in resource group '$RESOURCE_GROUP'. Run 'az login' (and check the subscription)."
        exit 1
    fi
    echo "  Server: $SQL_FQDN  Database: $SQL_DATABASE"

    if [ "$OPEN_FIREWALL" = true ]; then
        MY_IP=$(curl -s --max-time 10 https://api.ipify.org || true)
        [[ "$MY_IP" =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]] || { red "Could not determine this machine's public IP."; exit 1; }
        RULE="backup-prod-$(whoami | tr -cd 'a-zA-Z0-9-')"
        echo "  Opening firewall rule $RULE for $MY_IP (removed on exit)..."
        az sql server firewall-rule create -g "$RESOURCE_GROUP" -s "$SQL_SERVER" -n "$RULE" \
            --start-ip-address "$MY_IP" --end-ip-address "$MY_IP" -o none || { red "Could not add the firewall rule."; exit 1; }
        # The rule must not outlive the copy. A forgotten rule is a standing hole in production.
        trap 'echo "  Removing firewall rule $RULE..."; az sql server firewall-rule delete -g "$RESOURCE_GROUP" -s "$SQL_SERVER" -n "$RULE" -o none 2>/dev/null || echo -e "\e[31m  Could not remove firewall rule $RULE. Remove it by hand.\e[0m"' EXIT
    fi

    yellow "[2/2] Exporting with sqlpackage (this can take several minutes)..."
    TOKEN=$(az account get-access-token --resource https://database.windows.net/ --query accessToken -o tsv 2>/dev/null | tr -d '\r')
    [ -n "$TOKEN" ] || { red "Could not get an Entra token for Azure SQL. Run 'az login'."; exit 1; }
    mkdir -p "$CACHE_DIR" && chmod 700 "$CACHE_DIR"
    rm -f "$LOCAL_BACPAC.partial"
    if ! ( umask 077; "$SQLPACKAGE" /Action:Export \
        /SourceServerName:"$SQL_FQDN" \
        /SourceDatabaseName:"$SQL_DATABASE" \
        /AccessToken:"$TOKEN" \
        /TargetFile:"$LOCAL_BACPAC.partial" 2>&1 | tail -5; exit "${PIPESTATUS[0]}" ); then
        red "Export failed. If the error is a login timeout or 'not allowed to access the server',"
        red "this machine's IP isn't in the server's firewall: re-run with --open-firewall."
        rm -f "$LOCAL_BACPAC.partial"
        exit 1
    fi
    mv "$LOCAL_BACPAC.partial" "$LOCAL_BACPAC"
    chmod 600 "$LOCAL_BACPAC"
    green "  Exported: $LOCAL_BACPAC ($(du -h "$LOCAL_BACPAC" | cut -f1))"
fi

# ============================================================
# IMPORT: local .bacpac -> this checkout's SQL Server container
# ============================================================
if [ "$DO_IMPORT" = true ]; then
    echo ""
    yellow "[IMPORT] Importing into the local SQL Server..."
    [ -f "$LOCAL_BACPAC" ] || { red "No export at $LOCAL_BACPAC. Run with --export first."; exit 1; }

    SA_PWD=$(docker exec "$CONTAINER_ID" printenv MSSQL_SA_PASSWORD)
    PORT=$(docker port "$CONTAINER_ID" 1433/tcp | head -1 | sed 's/.*://')
    echo "  Container: $SQL_CONTAINER ($CONTAINER_ID, port $PORT)"

    sqlcmd_in() {   # sqlcmd inside the container; -I turns QUOTED_IDENTIFIER on (filtered indexes need it)
        docker exec -i "$CONTAINER_ID" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA_PWD" -C -I -b "$@"
    }

    echo "  Dropping the local $LOCAL_DB_NAME (if any)..."
    sqlcmd_in -Q "IF DB_ID('$LOCAL_DB_NAME') IS NOT NULL BEGIN ALTER DATABASE [$LOCAL_DB_NAME] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$LOCAL_DB_NAME]; END" \
        || { red "Could not drop the local database."; exit 1; }

    echo "  Importing $LOCAL_BACPAC..."
    "$SQLPACKAGE" /Action:Import \
        /SourceFile:"$LOCAL_BACPAC" \
        /TargetServerName:"localhost,$PORT" \
        /TargetDatabaseName:"$LOCAL_DB_NAME" \
        /TargetUser:sa \
        /TargetPassword:"$SA_PWD" \
        /TargetTrustServerCertificate:True 2>&1 | tail -3
    # sqlpackage's own status, not tail's.
    if [ "${PIPESTATUS[0]}" -ne 0 ]; then
        red "Import failed!"
        exit 1
    fi

    # ------------------------------------------------------------
    # SCRUB: no production credential survives in a local copy.
    # ------------------------------------------------------------
    # One list of what a copy of production must not hold, shared with the ephemeral production-copy
    # environments when that option is installed. Every entry checks its table and column first, so
    # an older bacpac still imports, and the script ends by counting what's left and failing if
    # anything is. New secret columns go in that file.
    echo ""
    yellow "[SCRUB] Blanking stored credentials ($(basename "$SCRUB_SQL"))..."
    if ! output=$(sqlcmd_in -d "$LOCAL_DB_NAME" -h -1 -W -i /dev/stdin < "$SCRUB_SQL" 2>&1); then
        echo "$output"
        red "Scrub failed. The local database still holds production credentials; drop it before using it:"
        red "  ./tools/run-dev.sh --reset"
        exit 1
    fi
    green "  $(tail -n 1 <<< "$output")"

    echo ""
    yellow "[VERIFY] Rows per table:"
    sqlcmd_in -d "$LOCAL_DB_NAME" -W -Q "SET NOCOUNT ON; SELECT t.name AS [Table], SUM(p.rows) AS [Rows] FROM sys.tables t JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0,1) WHERE t.is_ms_shipped = 0 GROUP BY t.name ORDER BY t.name"

    echo ""
    green "=== Production copy is in $LOCAL_DB_NAME (localhost:$PORT) ==="
    echo ""
    echo "Next: restart the stack without dev seed data so pending migrations run against these rows:"
    echo "  ./tools/worktree.sh up --skip-seed    (in a worktree; restarts it detached, keeps this database)"
    echo "  ./tools/run-dev.sh --skip-seed        (in the foreground, from any checkout)"
    echo "Not worktree.sh down: that removes the SQL container, and this copy with it."
    echo "Then check the migration's effect with a query, not just a green health check."
    echo ""
    echo "Note: --stop, --reset and worktree.sh down remove the SQL container, and this copy with it."
fi
