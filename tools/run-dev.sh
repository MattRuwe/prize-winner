#!/usr/bin/env bash
#
# Run this checkout's own Template App stack under .NET Aspire.
#
# The AppHost (src/TemplateApp.AppHost) orchestrates SQL Server and Azurite (persistent Docker
# containers named after this checkout), the Blazor web app, and the optional Functions container.
# Requires Docker to be running. WSL2 / Linux bash only.
#
# Usage:
#   ./tools/run-dev.sh                   Start (or restart) this checkout's stack
#   ./tools/run-dev.sh --skip-seed       Don't add development seed data (production data restores)
#   ./tools/run-dev.sh --reset           Kill this instance, remove its containers, start fresh
#   ./tools/run-dev.sh --stop            Kill this instance and remove its containers (don't start)
#   ./tools/run-dev.sh --instance NAME   Override the instance name (default: checkout folder name)
#   ./tools/run-dev.sh --slot N          Pin the port block instead of auto-allocating (0-15)
#   ./tools/run-dev.sh --slots A-B       Auto-allocate only from slots A..B (the shard runner uses
#                                        SHARD_SLOTS so it never takes a worktree's slot)
#   ./tools/run-dev.sh --list            Show every instance recorded next to this checkout
#                                        (a stopped instance keeps its record, so it is listed too)
#
# Agents: this runs in the foreground until the AppHost exits. Don't start it from a tool call that
# times out; use ./tools/worktree.sh up, which starts it detached and waits for /health/ready.
#
# MULTIPLE INSTANCES
#   Several copies of this stack run side by side: one per git worktree, more for sharded E2E, and
#   other projects made from the same template. Each gets its own port block ("slot"), its own SQL
#   Server container and its own Azurite container, so none of them share a database.
#
#   The instance name defaults to the checkout's folder name, so `git worktree add` needs no extra
#   setup. Ports are allocated from the first free slot and recorded in .aspire-instance.json at the
#   checkout root (gitignored), so a restart lands on the same URLs. Consumers, the E2E suite in
#   particular, read that file instead of assuming a port.
#
#   Port bases, slot ranges and the stride live in tools/project.conf.
#
# Notes:
#   - Only this instance's processes and containers are touched; other instances keep running.
#   - Press Ctrl+C to stop the AppHost; the SQL and Azurite containers keep running for a fast
#     restart (their data survives a plain restart, not --stop or --reset).

set -uo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
INSTANCE_FILE="$ROOT/.aspire-instance.json"

# Always run from the checkout root. worktree.sh finds this script's supervisor process by its
# working directory (see kill_instance_processes below and holder_worktree in worktree.sh), so the
# cwd has to be the same thing however the script was launched.
cd "$ROOT" || exit 1

# shellcheck source=tools/project.conf
. "$SCRIPT_DIR/project.conf"

# Parse arguments
SKIP_SEED=false
RESET=false
STOP_ONLY=false
LIST_ONLY=false
INSTANCE="${TEMPLATEAPP_INSTANCE:-}"
FORCED_SLOT="${TEMPLATEAPP_SLOT:-}"
SLOT_RANGE="$WORKTREE_SLOTS"

usage() {
    echo "Usage: $0 [--skip-seed] [--reset] [--stop] [--list] [--instance NAME] [--slot N] [--slots A-B]"
}

while [ $# -gt 0 ]; do
    case "$1" in
        --skip-seed|-p) SKIP_SEED=true ;;
        --reset|-r)     RESET=true ;;
        --stop|-s)      STOP_ONLY=true ;;
        --list|-l)      LIST_ONLY=true ;;
        --instance|-i)  shift; INSTANCE="${1:-}" ;;
        --slot)         shift; FORCED_SLOT="${1:-}" ;;
        --slots)        shift; SLOT_RANGE="${1:-}" ;;
        -h|--help)      usage; exit 0 ;;
        *)              echo "Unknown argument: $1"; usage; exit 1 ;;
    esac
    shift
done

# Validate arguments BEFORE any cleanup runs. Cleanup kills this checkout's stack, so a typo that
# ends in an error message must not take the app down on its way there. Bash arithmetic also treats
# a non-numeric word as 0, which would quietly land --slot on the busiest block.
MAX_SLOT=15
valid_slot() { [[ "$1" =~ ^[0-9]{1,2}$ ]] && [ "$1" -le "$MAX_SLOT" ]; }
if [ -n "$FORCED_SLOT" ] && ! valid_slot "$FORCED_SLOT"; then
    echo "Error: --slot must be a number 0-$MAX_SLOT (got '$FORCED_SLOT')."
    exit 1
fi
# Captured before valid_slot runs: its own =~ overwrites BASH_REMATCH.
SLOT_FIRST="${SLOT_RANGE%%-*}"
SLOT_LAST="${SLOT_RANGE#*-}"
if [[ ! "$SLOT_RANGE" =~ ^[0-9]{1,2}-[0-9]{1,2}$ ]] || ! valid_slot "$SLOT_FIRST" \
        || ! valid_slot "$SLOT_LAST" || [ "$SLOT_FIRST" -gt "$SLOT_LAST" ]; then
    echo "Error: --slots must be A-B with 0 <= A <= B <= $MAX_SLOT (got '$SLOT_RANGE')."
    exit 1
fi

# Instance name: the checkout folder name unless overridden. Sanitized the same way the AppHost
# sanitizes it (lowercase, every non [a-z0-9] becomes '-', trimmed), so the container names the two
# compute always agree.
if [ -z "$INSTANCE" ]; then
    INSTANCE="$(basename "$ROOT")"
fi
INSTANCE="$(echo "$INSTANCE" | tr '[:upper:]' '[:lower:]' | sed 's/[^a-z0-9]/-/g; s/^-*//; s/-*$//')"
[ -z "$INSTANCE" ] && INSTANCE="default"

# Container names carry a "templateapp-" prefix so they stand out in `docker ps`, but a worktree is
# usually already named templateapp-something, and "templateapp-templateapp-x-sql" helps nobody.
# The AppHost applies the identical rule; the two names have to agree or --stop misses them.
case "$INSTANCE" in
    templateapp*) CONTAINER_PREFIX="$INSTANCE" ;;
    *)            CONTAINER_PREFIX="templateapp-$INSTANCE" ;;
esac
SQL_CONTAINER="${CONTAINER_PREFIX}-sql"
STORAGE_CONTAINER="${CONTAINER_PREFIX}-storage"
FUNCTIONS_CONTAINER="${CONTAINER_PREFIX}-functions"

# --- port helpers -----------------------------------------------------------

port_in_use() {
    ss -Hltn 2>/dev/null | awk '{print $4}' | sed 's/.*://' | grep -qx "$1"
}

slot_port() { echo $(( $1 + $2 * SLOT_STRIDE )); }

# Whether one of this instance's own containers publishes the port. They outlive a plain restart, and
# must not make this instance's own slot look taken.
own_container_port() {
    # Captured first: under pipefail, grep -q leaving early makes docker port fail with SIGPIPE, and
    # the pipe then reports a match as a miss.
    local published
    published="$({ docker port "$SQL_CONTAINER"; docker port "$STORAGE_CONTAINER"; } 2>/dev/null)"
    grep -qE ":$1$" <<<"$published"
}

slot_is_free() {
    local slot=$1 base p offset
    for base in $UI_PORT_BASE $DASHBOARD_PORT_BASE $OTLP_PORT_BASE $RESOURCE_PORT_BASE; do
        p=$(slot_port "$base" "$slot")
        if port_in_use "$p"; then return 1; fi
    done
    # The database and storage ports. A stopped stack's containers can still hold them.
    for offset in 0 1 2 3; do
        p=$(( $(slot_port "$DATA_PORT_BASE" "$slot") + offset ))
        if port_in_use "$p" && ! own_container_port "$p"; then return 1; fi
    done
    return 0
}

# Claiming a slot is check-then-act: two instances starting in the same second can both see the
# same block free and both try to bind it. Take an exclusive lock on the slot and hold it for the
# life of this shell. The kernel releases it when the process dies, so a crashed instance never
# leaves a slot claimed. This is what makes the E2E shard runner safe.
#
# "When the process dies" is only true if no child is still holding the descriptor. A bash
# `exec {fd}>` descriptor is inherited across exec, so every dotnet process this script starts got a
# copy of the lock, including MSBuild's node-reuse workers, which deliberately outlive the build by
# ~15 minutes. The result was a worktree that had been stopped, with no containers and no AppHost,
# still owning its port block; the next start could not reclaim its own slot and drifted onto a
# different one. The `{SLOT_LOCK_FD}>&-` on the dotnet invocation below is what keeps the lock in
# this shell alone. ANY new child process started while the lock is held needs the same.
#
# The lock files live in /tmp. TEMPLATEAPP_SLOT_LOCK_DIR moves them, and exists only so the tooling
# test (tools/test-worktree.sh) never touches the real ones; worktree.sh reads the same variable.
SLOT_LOCK_DIR="${TEMPLATEAPP_SLOT_LOCK_DIR:-/tmp}"
claim_slot() {
    exec {SLOT_LOCK_FD}>"$SLOT_LOCK_DIR/templateapp-slot-$1.lock" 2>/dev/null || return 1
    if flock -n "$SLOT_LOCK_FD"; then
        return 0
    fi
    exec {SLOT_LOCK_FD}>&-
    return 1
}

recorded_slot() {
    [ -f "$INSTANCE_FILE" ] || return 1
    sed -n 's/.*"slot"[[:space:]]*:[[:space:]]*\([0-9][0-9]*\).*/\1/p' "$INSTANCE_FILE" | head -1
}

# --- listing ----------------------------------------------------------------

if [ "$LIST_ONLY" = true ]; then
    echo "=== Template App instances next to this checkout ==="
    found=false
    while read -r f; do
        [ -z "$f" ] && continue
        found=true
        echo ""
        cat "$f"
        echo ""
    done < <(find "$(dirname "$ROOT")" -maxdepth 2 -name '.aspire-instance.json' 2>/dev/null)
    [ "$found" = false ] && echo "(none recorded)"
    echo ""
    echo "--- containers ---"
    docker ps -a --filter "name=templateapp-" --format "{{.Names}}\t{{.Status}}\t{{.Ports}}" 2>/dev/null || true
    exit 0
fi

# --- cleanup, scoped to THIS instance ---------------------------------------

# Ourselves, and everything that launched us, up to init.
#
# This is what keeps the cleanup from killing the hand that called it, and it replaces an earlier
# guard that compared process *groups*. That guard only worked when the caller and this script
# shared a process group, which is true with job control off and false with it on: under job
# control this script is put in a group of its own, so the comparison never matched and protected
# nothing. Parentage does not depend on how the shell was configured.
self_and_ancestors() {
    local pid=$$ hops=0
    while [ -n "$pid" ] && [ "$pid" -gt 1 ] && [ "$hops" -lt 64 ]; do
        echo "$pid"
        pid=$(ps -o ppid= -p "$pid" 2>/dev/null | tr -d ' ')
        hops=$((hops + 1))
    done
}

# The program a process is actually running, rather than any word that happens to appear in its
# command line. `pgrep -f` matches the whole command line, so a shell that merely *mentions* dotnet
# and this worktree (say, `cd <worktree> && dotnet test`) used to look exactly like an AppHost to the
# loop below, and got killed: the caller saw its shell die with exit 144 for no visible reason.
# argv[0] of that shell is bash, which is the honest answer to "what is this process running".
process_program() {
    local pid="$1" exe
    exe=$(readlink -f "/proc/$pid/exe" 2>/dev/null)
    if [ -n "$exe" ]; then basename "$exe"; return 0; fi
    # /proc/PID/exe is unreadable for processes we do not own, and races a dying process.
    # argv[0] is the next best thing and is enough to tell a shell from a runtime.
    tr '\0' '\n' < "/proc/$pid/cmdline" 2>/dev/null | head -1 | sed 's|.*/||'
}

# Whether a process genuinely belongs to THIS checkout.
#
# `pgrep -f "$ROOT"` is only a prefilter, and a careless one: it matches a bare substring, and this
# checkout's path is a string *prefix* of every sibling named after it. The primary checkout is
# .../templateapp, while `worktree.sh new foo` creates .../templateapp-foo and the E2E sharder
# creates .../templateapp-e2e-0, every one of which contains ".../templateapp". In TurfHand, --stop
# in the primary killed every other worktree's AppHost on the box, and took down a running
# six-shard E2E run when the developer stopped their own dev stack.
#
# A path is ours only if the checkout path is followed by a separator. Every process we mean to kill
# carries one (the AppHost runs as `dotnet run --project <checkout>/src/...`, and the built binaries
# live under <checkout>/src/.../bin/...), while a sibling's path continues with "-foo/" and so never
# matches.
belongs_to_instance() {
    local pid="$1"
    tr '\0' ' ' < "/proc/$pid/cmdline" 2>/dev/null | grep -qF "$ROOT/"
}

# Whether a process is actually RUNNING run-dev.sh, rather than being a shell whose command line
# merely contains those words.
#
# The supervisor is `bash ./tools/run-dev.sh`, so the script is one of its argv elements and that
# element's basename is exactly run-dev.sh. A caller such as
# `bash -c 'setsid nohup ./tools/run-dev.sh > log &'` carries its whole command as a single argv
# element, whose basename is that entire string and never equals run-dev.sh.
#
# The protected-ancestor list does not cover this on its own. A caller that launches the script with
# setsid or nohup has deliberately made it NOT a descendant, so the caller is absent from that list
# and was killed here for no reason of its own, which the caller sees only as its shell dying with
# exit 144.
runs_run_dev_script() {
    local pid="$1" arg
    [ -r "/proc/$pid/cmdline" ] || return 1
    while IFS= read -r -d '' arg; do
        [ "${arg##*/}" = "run-dev.sh" ] && return 0
    done < "/proc/$pid/cmdline"
    return 1
}

# Kill only processes belonging to this checkout. A blanket `pkill dotnet` would take down every
# other instance's AppHost, and any E2E suite running against it. Do not reintroduce one.
kill_instance_processes() {
    echo -e "\e[33m[CLEANUP] Stopping dotnet processes for instance '$INSTANCE'...\e[0m"
    local protected pid program
    protected=" $(self_and_ancestors | tr '\n' ' ')"

    while read -r pid; do
        [ -z "$pid" ] && continue
        case "$protected" in *" $pid "*) continue ;; esac

        # Must BE a dotnet process, not merely talk about one.
        program=$(process_program "$pid")
        case "$program" in
            dotnet|TemplateApp.*) ;;
            *) continue ;;
        esac

        # ...and must belong to THIS checkout, not to a sibling whose path merely starts with ours.
        belongs_to_instance "$pid" || continue

        kill "$pid" 2>/dev/null || true
    done < <(pgrep -f "$ROOT" 2>/dev/null)

    # ...and the run-dev.sh supervisor itself, which the loop above cannot see.
    #
    # That loop matches on the checkout path appearing in the command line, which is true of every
    # dotnet process (they carry --project /abs/path/...) and false of the supervisor, whose own
    # command line is usually the relative "./tools/run-dev.sh". So --stop killed the AppHost and
    # left its parent alive, still holding the port-slot flock and still in its main flow: it would
    # go on to start a *fresh* AppHost after the one it was running had been killed. A "stopped"
    # worktree would quietly have a stack again a minute later, and because the old supervisor never
    # let go of the block, the next real start was pushed onto a different slot.
    #
    # The supervisor is identified by its working directory (this script cd's to the checkout root
    # first thing) rather than its command line, since that is reliably this checkout. The protected
    # list keeps the run-dev.sh --stop doing the killing, which has the same name and cwd, alive.
    while read -r pid; do
        [ -z "$pid" ] && continue
        case "$protected" in *" $pid "*) continue ;; esac
        [ "$(readlink -f "/proc/$pid/cwd" 2>/dev/null)" = "$ROOT" ] || continue
        runs_run_dev_script "$pid" || continue
        kill "$pid" 2>/dev/null || true
    done < <(pgrep -f 'run-dev\.sh' 2>/dev/null)

    sleep 1
}

remove_instance_containers() {
    echo -e "\e[33m[CLEANUP] Removing containers for instance '$INSTANCE'...\e[0m"
    docker rm -f "$SQL_CONTAINER" "$STORAGE_CONTAINER" "$FUNCTIONS_CONTAINER" >/dev/null 2>&1 || true
}

# The Functions container is rebuilt from its Dockerfile every run and holds no state, but Aspire
# only disposes of it on a clean shutdown: a killed AppHost leaves it behind, and the leftover then
# owns the name the next run wants. Clear it before every start. (Only when this project has the
# Functions app; without it there is nothing by that name to clear.)
remove_functions_container() {
    [ -d "$ROOT/src/TemplateApp.Functions" ] || return 0
    docker rm -f "$FUNCTIONS_CONTAINER" >/dev/null 2>&1 || true
}

echo "=== Template App - Aspire Development ==="
echo "Instance: $INSTANCE"
echo ""

if [ "$STOP_ONLY" = true ]; then
    kill_instance_processes
    remove_instance_containers
    # The instance file is deliberately KEPT. It is the record of which slot this checkout owns, and
    # deleting it is what made a restart land on different ports than the ones it stopped on.
    #
    # Worse than the churn: the E2E suite reads this file to find its target, and with the file gone
    # it falls back to its configured default, which is slot 0: the primary checkout's own stack. A
    # suite aimed there wipes the developer's database on its first TestInitialize. A stale file
    # pointing at a stopped stack fails loudly with a refused connection; a missing one fails
    # silently against somebody else's data.
    #
    # Nothing downstream needs it gone: `worktree.sh list` health-checks the URL and reports
    # "(down)", and slot allocation re-checks the ports before claiming the recorded slot.
    echo -e "\e[32m[STOP] Instance '$INSTANCE' stopped.\e[0m"
    echo -e "\e[90m       Slot $(recorded_slot || echo '?') stays reserved for this checkout; start again with ./tools/run-dev.sh\e[0m"
    exit 0
fi

if [ "$RESET" = true ]; then
    echo -e "\e[33m[RESET] Force resetting instance '$INSTANCE' (fresh database)...\e[0m"
    kill_instance_processes
    remove_instance_containers
    echo ""
else
    # Always clear a previous run of THIS instance so its ports are free before allocation.
    kill_instance_processes
    remove_functions_container
fi

# --- slot allocation --------------------------------------------------------

SLOT=""
if [ -n "$FORCED_SLOT" ]; then
    SLOT="$FORCED_SLOT"
    if ! slot_is_free "$SLOT" || ! claim_slot "$SLOT"; then
        echo -e "\e[31m[ERROR] Slot $SLOT is in use (ports $(slot_port "$UI_PORT_BASE" "$SLOT"), $(slot_port "$DASHBOARD_PORT_BASE" "$SLOT")).\e[0m"
        echo "        Stop whatever holds them, or omit --slot to auto-allocate."
        exit 1
    fi
else
    # Prefer the slot this instance used last time so its URLs stay stable across restarts, as long
    # as it is in the range this start may use.
    PREVIOUS_SLOT="$(recorded_slot || true)"
    # A restart's own web app can hold its port for a few seconds after being stopped. Moving to
    # another slot then would also recreate the database, whose ports belong to the slot.
    # Its slot lock can be held a moment longer, by the run-dev.sh being replaced.
    if [ -n "$PREVIOUS_SLOT" ] && [ "$PREVIOUS_SLOT" -ge "$SLOT_FIRST" ] && [ "$PREVIOUS_SLOT" -le "$SLOT_LAST" ]; then
        for _ in 1 2 3 4 5 6 7 8 9 10; do
            if slot_is_free "$PREVIOUS_SLOT" && claim_slot "$PREVIOUS_SLOT"; then SLOT="$PREVIOUS_SLOT"; break; fi
            sleep 1
        done
    fi
    if [ -z "$SLOT" ]; then
        for candidate in $(seq "$SLOT_FIRST" "$SLOT_LAST"); do
            if slot_is_free "$candidate" && claim_slot "$candidate"; then SLOT="$candidate"; break; fi
        done
    fi
fi

if [ -z "$SLOT" ]; then
    echo -e "\e[31m[ERROR] No free port block in slots $SLOT_FIRST-$SLOT_LAST. Stop an instance and retry.\e[0m"
    echo "        Run './tools/run-dev.sh --list' to see what is running."
    exit 1
fi

UI_PORT=$(slot_port "$UI_PORT_BASE" "$SLOT")
DASHBOARD_PORT=$(slot_port "$DASHBOARD_PORT_BASE" "$SLOT")
OTLP_PORT=$(slot_port "$OTLP_PORT_BASE" "$SLOT")
RESOURCE_PORT=$(slot_port "$RESOURCE_PORT_BASE" "$SLOT")
DATA_PORT=$(slot_port "$DATA_PORT_BASE" "$SLOT")

UI_URL="http://localhost:${UI_PORT}"
DASHBOARD_URL="http://localhost:${DASHBOARD_PORT}"

# Record the instance so consumers can find it without guessing a port. The E2E suite walks up from
# its test binary to this file. Its write time is also "when this stack started": worktree.sh
# compares source files against it to tell a stack serving an old build.
cat > "$INSTANCE_FILE" <<EOF
{
  "instance": "$INSTANCE",
  "slot": $SLOT,
  "uiUrl": "$UI_URL",
  "dashboardUrl": "$DASHBOARD_URL",
  "otlpUrl": "http://localhost:${OTLP_PORT}",
  "resourceServiceUrl": "http://localhost:${RESOURCE_PORT}",
  "sqlContainer": "$SQL_CONTAINER",
  "storageContainer": "$STORAGE_CONTAINER",
  "worktree": "$ROOT"
}
EOF

# --- environment ------------------------------------------------------------

if [ "$SKIP_SEED" = true ]; then
    echo -e "\e[32m[CONFIG] Skipping development seed data (for imported production data)\e[0m"
    # Read by the AppHost, which passes it to the web app; the seeder skips development-only data
    # and still applies migrations and production-safe seeds.
    export SkipDevSeed="true"
fi

# Allow HTTP transport (dev cert trust is not supported on Linux/WSL2)
export ASPIRE_ALLOW_UNSECURED_TRANSPORT=true

# Read by the AppHost: which port the UI binds and what to name the persistent containers.
export TEMPLATEAPP_INSTANCE="$INSTANCE"
export TEMPLATEAPP_UI_PORT="$UI_PORT"
# SQL Server, with Azurite on the three after it. Left to itself, Aspire picks these once and saves
# them in user secrets, which every worktree shares, so a second stack's containers asked for the
# first's.
export TEMPLATEAPP_DATA_PORT="$DATA_PORT"

# The UI's port, the data ports above and these are the only fixed ports Aspire binds; everything
# else it allocates ephemerally. These normally come from the AppHost launch profile, which would
# hardcode slot 0, so the AppHost is
# started with --no-launch-profile and handed the resolved block instead. Adding a fixed port to the
# launch profile would silently pin every instance back to one slot.
export ASPNETCORE_ENVIRONMENT=Development
export DOTNET_ENVIRONMENT=Development
export ASPNETCORE_URLS="$DASHBOARD_URL"
export DOTNET_DASHBOARD_OTLP_ENDPOINT_URL="http://localhost:${OTLP_PORT}"
export DOTNET_RESOURCE_SERVICE_ENDPOINT_URL="http://localhost:${RESOURCE_PORT}"

echo ""
echo -e "\e[33m[START] Starting the Aspire AppHost...\e[0m"
echo -e "\e[90m[INFO]  Requires Docker to be running\e[0m"
echo -e "\e[36m[PORTS] slot $SLOT  |  UI $UI_URL  |  dashboard $DASHBOARD_URL\e[0m"
echo -e "\e[36m[PORTS] containers: $SQL_CONTAINER, $STORAGE_CONTAINER\e[0m"
echo -e "\e[90m[INFO]  SQL Server and Azurite containers are persistent (survive restarts)\e[0m"
echo -e "\e[90m[INFO]  Press Ctrl+C to stop; --reset for a fresh database, --list to see other instances\e[0m"
echo ""

# {SLOT_LOCK_FD}>&- closes this shell's port-slot lock for the child only. Without it the descriptor
# is inherited all the way down into MSBuild's persistent node-reuse workers, which then keep the
# slot claimed long after this instance is gone (see claim_slot above).
dotnet run --project "$ROOT/src/TemplateApp.AppHost/TemplateApp.AppHost.csproj" --no-launch-profile {SLOT_LOCK_FD}>&-
