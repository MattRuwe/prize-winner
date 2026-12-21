#!/usr/bin/env bash
# The stubs and globals below are read by the sourced worktree.sh, which shellcheck cannot see.
# shellcheck disable=SC2034,SC2329
#
# Tests for tools/worktree.sh. Self-contained: it builds a throwaway repo with two worktrees in a
# temp directory and points the slot locks at a temp lock directory (TEMPLATEAPP_SLOT_LOCK_DIR), so
# it never touches a real stack, a real container or the real /tmp/templateapp-slot-N.lock files.
# Nothing here starts dotnet or Docker, so it is safe to run while other stacks are up.
#
# Usage:
#   ./tools/test-worktree.sh                    # tests tools/worktree.sh next to this file
#   ./tools/test-worktree.sh path/to/worktree.sh
#
# The case it was written for: a stopped worktree keeps its .aspire-instance.json, so two worktrees
# can both record slot 0 while only one of them is running there. The other one must not treat that
# stack as its own: not wait on it, not aim E2E at it, not list it as up. It also covers restarting
# a stack older than its source, and what ship decides from git alone (first push, deploying paths,
# new migrations).

set -uo pipefail

SCRIPT="$(readlink -f "${1:-$(dirname "${BASH_SOURCE[0]}")/worktree.sh}")"
[ -f "$SCRIPT" ] || { echo "no such script: $SCRIPT" >&2; exit 2; }
TOOLS="$(dirname "$SCRIPT")"

TMP="$(mktemp -d "${TMPDIR:-/tmp}/templateapp-wt-test-XXXXXX")"
export TEMPLATEAPP_SLOT_LOCK_DIR="$TMP/locks"
mkdir -p "$TEMPLATEAPP_SLOT_LOCK_DIR"

HOLDERS=()
cleanup() {
    local pid
    for pid in "${HOLDERS[@]}"; do kill "$pid" 2>/dev/null; done
    wait 2>/dev/null
    rm -rf "$TMP"
}
trap cleanup EXIT

PASS=0; FAIL=0
check() {   # check <description> <expected> <actual>
    if [ "$2" = "$3" ]; then
        PASS=$((PASS + 1)); echo "  ok    $1"
    else
        FAIL=$((FAIL + 1)); echo "  FAIL  $1"; echo "        expected: $2"; echo "        actual:   $3"
    fi
}

# --- a throwaway primary checkout and two feature worktrees ------------------------------------

PRIMARY_DIR="$TMP/repo/app"
A="$TMP/repo/app-a"
B="$TMP/repo/app-b"
mkdir -p "$PRIMARY_DIR/tools" "$PRIMARY_DIR/.github/workflows"
cp "$TOOLS/project.conf" "$TOOLS/require-current-commit.sh" "$PRIMARY_DIR/tools/"
cat > "$PRIMARY_DIR/.github/workflows/deploy-prod.yml" <<'EOF'
on:
  push:
    branches:
      - main
    paths:
      - 'src/**'
      - 'Directory.Build.targets'
  workflow_dispatch:
EOF
git -C "$PRIMARY_DIR" init -q -b main
git -C "$PRIMARY_DIR" add -A
git -C "$PRIMARY_DIR" -c user.name=t -c user.email=t@t commit -q -m init
git -C "$PRIMARY_DIR" worktree add -q -b a "$A"
git -C "$PRIMARY_DIR" worktree add -q -b b "$B"

# A stand-in tools/run-dev.sh: claims the slot the way the real one does (exec {fd}> + flock -n,
# held by the bash running run-dev.sh, with the checkout as its working directory), then idles.
for wt in "$PRIMARY_DIR" "$A" "$B"; do
    mkdir -p "$wt/tools"
    cat > "$wt/tools/run-dev.sh" <<'EOF'
#!/usr/bin/env bash
exec {fd}>"$TEMPLATEAPP_SLOT_LOCK_DIR/templateapp-slot-$1.lock"
flock -n "$fd" || exit 1
touch "$TEMPLATEAPP_SLOT_LOCK_DIR/held-$1"
trap 'kill $! 2>/dev/null; exit 0' TERM
sleep 600 {fd}>&- &
wait
EOF
    chmod +x "$wt/tools/run-dev.sh"
done

URL0="http://localhost:6180"
record_slot() {   # record_slot <worktree> <slot>
    local port=$((6180 + $2 * 100))
    printf '{\n  "instance": "%s",\n  "slot": %s,\n  "uiUrl": "http://localhost:%s",\n  "dashboardUrl": "http://localhost:%s"\n}\n' \
        "$(basename "$1")" "$2" "$port" "$((16180 + $2 * 100))" > "$1/.aspire-instance.json"
}

# Starts a holder in the background. Output goes to /dev/null and nothing is captured with $(...),
# so the long-lived process cannot hold a pipe open (docs/dev/local-dev.md).
HOLDER=""
start_holder() {   # start_holder <cwd> <script> <slot>
    rm -f "$TEMPLATEAPP_SLOT_LOCK_DIR/held-$3"
    ( cd "$1" && exec "$2" "$3" ) >/dev/null 2>&1 </dev/null &
    HOLDER=$!
    HOLDERS+=("$HOLDER")
    for _ in $(seq 1 50); do
        [ -e "$TEMPLATEAPP_SLOT_LOCK_DIR/held-$3" ] && return 0
        sleep 0.1
    done
    echo "holder for slot $3 never took the lock" >&2; exit 2
}
stop_holder() { kill "$1" 2>/dev/null; wait "$1" 2>/dev/null; }

# --- load the script under test ----------------------------------------------------------------

cd "$B" || exit 2
# shellcheck source=/dev/null
source "$SCRIPT"
set +e
# A recorded URL answers when some stack is listening on that port, whichever worktree it is.
ANSWERING=""
health_ok() { [ -n "$ANSWERING" ] && [ "$1" = "$ANSWERING" ]; }

# What ensure_stack hands to the E2E run, with start_stack stubbed to record that it was asked.
STARTED=""
eval "$(declare -f start_stack | sed '1s/^start_stack/real_start_stack/')"
start_stack() { STARTED="$1"; return 1; }
STOPPED=""
stop_stack() { STOPPED="$1"; }
e2e_target() {   # e2e_target <worktree>  ->  sets E2E_TARGET to the URL ensure_stack settled on, or "start"
    HERE="$1"; STARTED=""; STACK_URL=""
    ensure_stack >/dev/null 2>&1
    if [ -n "$STARTED" ]; then E2E_TARGET="start"; else E2E_TARGET="$STACK_URL"; fi
}
running() { if stack_starting_or_running "$1"; then echo running; else echo stopped; fi; }
# The STACK column of `list` for one worktree: every field between AHEAD and the one-word STATE.
list_stack() {
    cmd_list 2>/dev/null | awk -v n="$(basename "$1")" \
        '$1 == n { s = $4; for (i = 5; i < NF; i++) s = s " " $i; print s }'
}

echo "Testing $SCRIPT"

echo "Settings come from tools/project.conf"
check "MAX_WORKTREES is read from project.conf"           6 "$MAX_WORKTREES"
check "worktrees are named after the primary"            "$TMP/repo/app-feature-x" "$(wt_dir_for Feature/X)"

echo "Two worktrees record slot 0; A's run-dev.sh holds it, B is stopped"
record_slot "$A" 0
record_slot "$B" 0
start_holder "$A" ./tools/run-dev.sh 0
held_by_a="$HOLDER"
ANSWERING="$URL0"
check "A's stack is starting or running"                 running "$(running "$A")"
check "B's stack is not (the holder is A's, not B's)"    stopped "$(running "$B")"
e2e_target "$A"
check "verify --e2e in A targets A's own stack"          "$URL0" "$E2E_TARGET"
e2e_target "$B"
check "verify --e2e in B starts B's own stack instead of using A's URL" start "$E2E_TARGET"
check "list shows A up"                                  "$URL0" "$(list_stack "$A")"
check "list shows B down, not A's URL as B's stack"      "$URL0 (down, slot taken)" "$(list_stack "$B")"

echo "A sibling whose name starts with the primary's (app vs app-a) does not count as the primary"
record_slot "$PRIMARY_DIR" 0
check "the primary's stack is not running"               stopped "$(running "$PRIMARY_DIR")"
stop_holder "$held_by_a"
ANSWERING=""

echo "The slot is free (A stopped too)"
check "B's stack is not running"                         stopped "$(running "$B")"
check "list shows B down"                                "$URL0 (down)" "$(list_stack "$B")"
e2e_target "$B"
check "verify --e2e in B starts B's stack"                start "$E2E_TARGET"

echo "B's run-dev.sh holds slot 0"
start_holder "$B" ./tools/run-dev.sh 0
held_by_b="$HOLDER"
ANSWERING="$URL0"
check "B's stack is starting or running"                 running "$(running "$B")"
check "A's stack is not"                                 stopped "$(running "$A")"
e2e_target "$B"
check "verify --e2e in B targets B's own stack"          "$URL0" "$E2E_TARGET"
# up while B's stack is still starting: the first health checks fail, then it answers. It must wait
# on the stack it found and return when that answers, not wait for the marker to be rewritten.
HEALTH_CALLS=0
health_ok() { HEALTH_CALLS=$((HEALTH_CALLS + 1)); [ "$HEALTH_CALLS" -ge 3 ] && [ "$1" = "$ANSWERING" ]; }
START_TIMEOUT=20
( real_start_stack "$B" ) >/dev/null 2>&1
check "up in B waits on B's starting stack and returns once it answers" 0 "$?"
health_ok() { [ -n "$ANSWERING" ] && [ "$1" = "$ANSWERING" ]; }
check "list shows B up"                                  "$URL0" "$(list_stack "$B")"
check "list shows A down, not B's URL as A's stack"      "$URL0 (down, slot taken)" "$(list_stack "$A")"
stop_holder "$held_by_b"

echo "A's run-dev.sh started by absolute path from B's directory belongs to A, not B"
start_holder "$B" "$A/tools/run-dev.sh" 0
held_by_a="$HOLDER"
check "A's stack is starting or running"                 running "$(running "$A")"
check "B's stack is not"                                 stopped "$(running "$B")"
stop_holder "$held_by_a"

echo "A stack older than the source is restarted for E2E, not reused"
record_slot "$A" 0
start_holder "$A" ./tools/run-dev.sh 0
held_by_a="$HOLDER"
ANSWERING="$URL0"
mkdir -p "$A/src/App/bin" "$A/src/App/obj" "$A/src/App/.aspire"
touch -d "2 minutes ago" "$A/src/App/Page.razor"
touch -d "1 minute ago" "$A/.aspire-instance.json"
STOPPED=""; e2e_target "$A"
check "source older than the stack: E2E uses the running stack"     "$URL0" "$E2E_TARGET"
check "and doesn't stop it"                                          "" "$STOPPED"
touch "$A/src/App/bin/App.dll" "$A/src/App/obj/project.assets.json" "$A/src/App/.aspire/settings.json"
STOPPED=""; e2e_target "$A"
check "newer build output and dot-folders don't count"               "$URL0" "$E2E_TARGET"
touch "$A/src/App/Page.razor"
# The stop lets go of the slot, as the real one does once its processes have exited.
stop_stack() { STOPPED="$1"; stop_holder "$held_by_a"; }
STOPPED=""; e2e_target "$A"
stop_stack() { STOPPED="$1"; }
check "a source file newer than the stack: it is stopped"           "$A" "$STOPPED"
check "and started again for E2E"                                    start "$E2E_TARGET"
check "newer_than_stack names the file"                              "$A/src/App/Page.razor" "$(newer_than_stack "$A")"
check "up warns about the old build"                                 1 "$( ( real_start_stack "$A" ) 2>&1 | grep -c 'serving the build from when it started' )"
stop_holder "$held_by_a"

echo "A stale stack still exiting after the stop is waited out before the new start"
# The real stop returns while the old instance's processes still hold the slot lock. start_stack then
# took that for a live instance and waited START_TIMEOUT (35 minutes) on nothing.
start_holder "$A" ./tools/run-dev.sh 0
held_by_a="$HOLDER"
touch -d "1 minute ago" "$A/.aspire-instance.json"
touch "$A/src/App/Page.razor"
stop_stack() { STOPPED="$1"; ( sleep 2; kill "$held_by_a" 2>/dev/null ) >/dev/null 2>&1 </dev/null & }
start_stack() { STARTED="$1"; SLOT_AT_START="$(running "$1")"; return 1; }
STOPPED=""; SLOT_AT_START=""; e2e_target "$A"
check "the stale stack is stopped"                                   "$A" "$STOPPED"
check "and the new one starts only once the old one has let go"      stopped "$SLOT_AT_START"
wait "$held_by_a" 2>/dev/null
start_holder "$A" ./tools/run-dev.sh 0
held_by_a="$HOLDER"
touch -d "1 minute ago" "$A/.aspire-instance.json"
touch "$A/src/App/Page.razor"
stop_stack() { STOPPED="$1"; }
STOP_TIMEOUT=3
STARTED=""; e2e_target "$A"
check "an old stack that never lets go: no second start"             "" "$STARTED"
check "and it says why"                                              1 "$( ( HERE="$A"; ensure_stack ) 2>&1 | grep -c 'still holds' )"
stop_holder "$held_by_a"
start_stack() { STARTED="$1"; return 1; }
stop_stack() { STOPPED="$1"; }

echo "Trunk and ship decisions, with no origin at all"
check "no origin: fetch_origin says so (1)"              1 "$(fetch_origin "$PRIMARY_DIR"; echo $?)"
check "no origin: the trunk is local main"               main "$(resolve_trunk "$PRIMARY_DIR")"

echo "An empty origin (a new GitHub repo with no main yet)"
git init -q --bare -b main "$TMP/origin.git"
git -C "$PRIMARY_DIR" remote add origin "$TMP/origin.git"
check "empty origin is reachable, not an outage (0)"     0 "$(fetch_origin "$PRIMARY_DIR"; echo $?)"
check "empty origin: the trunk is local main"            main "$(resolve_trunk "$PRIMARY_DIR")"
check "first ship pushes all of main"                    main "$(ship_range)"

commit_in_primary() {   # commit_in_primary <file> <message>
    mkdir -p "$PRIMARY_DIR/$(dirname "$1")"
    echo "$RANDOM" > "$PRIMARY_DIR/$1"
    git -C "$PRIMARY_DIR" add -A
    git -C "$PRIMARY_DIR" -c user.name=t -c user.email=t@t commit -q -m "$2"
}

echo "After a first push"
git -C "$PRIMARY_DIR" push -q origin main 2>/dev/null
fetch_origin "$PRIMARY_DIR"
check "shipped main: the range is origin/main..main"     "origin/main..main" "$(ship_range)"
commit_in_primary docs/notes.md "docs only"
push_deploys "$(ship_range)"; check "a docs-only push deploys nothing (paths from the workflow)" 1 "$?"
commit_in_primary src/TemplateApp.UI/Page.razor "ui change"
push_deploys "$(ship_range)"; check "a push touching src/** deploys"            0 "$?"
assert_migrations_verified false >/dev/null 2>&1; check "no migration: ship isn't refused" 0 "$?"
commit_in_primary src/TemplateApp.Core/Migrations/20260101000000_AddThing.cs "migration"
commit_in_primary src/TemplateApp.Core/Migrations/AppDbContextModelSnapshot.cs "snapshot"
assert_migrations_verified false >/dev/null 2>&1; check "a new migration is refused without --migration-verified" 1 "$?"
check "the refusal names the migration file" 1 "$(assert_migrations_verified false 2>&1 | grep -c '20260101000000_AddThing.cs')"
assert_migrations_verified true >/dev/null 2>&1;  check "and allowed with it" 0 "$?"

echo "origin ahead of local main (someone else shipped)"
git -C "$PRIMARY_DIR" push -q origin main 2>/dev/null
git clone -q -b main "$TMP/origin.git" "$TMP/other" 2>/dev/null
echo x > "$TMP/other/x.txt"
git -C "$TMP/other" add -A && git -C "$TMP/other" -c user.name=t -c user.email=t@t commit -q -m other && git -C "$TMP/other" push -q origin main 2>/dev/null
fetch_origin "$PRIMARY_DIR"
check "origin/main ahead: the trunk is origin/main"      origin/main "$(resolve_trunk "$PRIMARY_DIR")"
commit_in_primary y.txt "local"
resolve_trunk "$PRIMARY_DIR" >/dev/null; check "diverged: resolve_trunk refuses" 1 "$?"

echo "verify runs only what it was asked to, unit before integration before E2E"
# dotnet is stubbed to record each call's verb and --filter (to a file: run_verify calls it in a
# subshell); the stack is stubbed as up.
DOTNET_CALLS="$TMP/dotnet-calls"
dotnet() {
    local verb="$1" filter="" prev=""
    for a in "$@"; do [ "$prev" = --filter ] && filter="$a"; prev="$a"; done
    echo "$verb${filter:+ $filter}" >> "$DOTNET_CALLS"
}
ensure_stack() { STACK_URL="$URL0"; }
verify_calls() { : > "$DOTNET_CALLS"; run_verify "$@" >/dev/null 2>&1; paste -sd'|' "$DOTNET_CALLS"; }
HERE="$B"
check "the gate: build + every unit test"                 "build|test TestCategory!=Integration" \
    "$(verify_calls "" false "" all)"
check "--unit runs only the named unit tests"            "build|test TestCategory!=Integration&(ClassName~FooTests)" \
    "$(verify_calls "" false "" "ClassName~FooTests")"
check "the final run: unit, integration, then E2E"       "build|test TestCategory!=Integration|test TestCategory=Integration&(ClassName~FooSqlTests)|test ClassName~FooE2E" \
    "$(verify_calls "ClassName~FooE2E" false "ClassName~FooSqlTests" all)"
check "--no-unit reruns only the E2E class"              "build|test ClassName~FooE2E" \
    "$(verify_calls "ClassName~FooE2E" false "" none)"
require_linked() { :; }
( cmd_verify --no-unit ) >/dev/null 2>&1;                  check "--no-unit alone is refused" 1 "$?"
( cmd_verify --unit ) >/dev/null 2>&1;                     check "--unit needs a filter" 1 "$?"
( cmd_verify --unit "ClassName~X" --no-unit ) >/dev/null 2>&1; check "--unit and --no-unit together are refused" 1 "$?"

echo "land skips its rerun only for exactly the code the last full gate passed"
# A clean worktree of its own: land refuses a dirty tree, and the stamp counts untracked files.
C="$TMP/repo/app-c"
git -C "$PRIMARY_DIR" worktree add -q -b c "$C" main
HERE="$C"
stamp="$(verified_stamp)"
commit_in_c() { git -C "$C" add -A && git -C "$C" -c user.name=t -c user.email=t@t commit -q -m "$1"; }
rm -f "$stamp"
echo one > "$C/feature.txt"
verify_calls "" false "" "ClassName~FooTests" >/dev/null
check "--unit leaves no stamp"                           no "$([ -e "$stamp" ] && echo yes || echo no)"
dotnet() { [ "$1" = test ] && return 1; return 0; }
verify_calls "" false "" all >/dev/null
check "a failed gate leaves no stamp"                     no "$([ -e "$stamp" ] && echo yes || echo no)"
dotnet() { return 0; }
verify_calls "" false "" all >/dev/null
check "a passed gate stamps the uncommitted tree"        "$(worktree_tree)" "$(cat "$stamp" 2>/dev/null)"
commit_in_c "feature"
already_verified;                                         check "committed as verified: land skips the rerun" 0 "$?"
echo two > "$C/feature.txt"; commit_in_c "changed after verify"
already_verified;                                         check "changed after the gate: land reruns it" 1 "$?"
git -C "$C" rebase -q main >/dev/null 2>&1;               check "the rebase onto main applies cleanly" 0 "$?"
verify_calls "" false "" all >/dev/null
already_verified;                                         check "verified on main as it is: land skips the rerun" 0 "$?"
commit_in_primary z.txt "landed meanwhile"
git -C "$C" rebase -q main >/dev/null 2>&1;               check "the rebase onto the moved main applies cleanly" 0 "$?"
already_verified;                                         check "main moved under the rebase: land reruns it" 1 "$?"
unset -f dotnet

echo ""
echo "$PASS passed, $FAIL failed"
[ "$FAIL" -eq 0 ]
