#!/usr/bin/env bash
#
# Worktree lifecycle: the way changes get made in this repo.
#
# Every change is built on its own branch in its own git worktree, with its own dedicated Aspire
# stack (SQL Server + Azurite + web app [+ Functions]). Nothing is shared between worktrees, so
# several agents can work the same codebase at once without resetting each other's database or
# fighting over ports.
#
# Usage:
#   ./tools/worktree.sh new <name> [options]   Branch + worktree off main
#   ./tools/worktree.sh up [--skip-seed]       Start this worktree's dedicated stack (--skip-seed:
#                                              restart it without dev seed data, for a prod copy)
#   ./tools/worktree.sh down                   Stop this worktree's stack (destroys its local data)
#   ./tools/worktree.sh list                   Every worktree and its stack
#   ./tools/worktree.sh verify [options]       Build + unit tests: the gate (see below). With --unit,
#                                              build + only the named unit tests: the inner loop
#   ./tools/worktree.sh land [options]         Rebase, verify, fast-forward local main, clean up
#   ./tools/worktree.sh ship [options]         Push local main to origin: this DEPLOYS
#   ./tools/worktree.sh abandon [--yes]        Throw the work away and clean up
#
# new options:
#   --start          Bring the worktree's dedicated stack up right away
#   --adopt          Carry uncommitted work out of the primary checkout into the new worktree,
#                    then stash the primary clean (nothing is destroyed)
#
# verify options:
#   --unit <filter>         Run only the unit tests the filter names instead of all of them, e.g.
#                           --unit "ClassName~InvoiceServiceTests". For the inner loop while
#                           building; the full unit run is the gate, run once at the end.
#   --no-unit               Skip the unit tests: rerun only the --integration or --e2e classes that
#                           failed in the final run, after a fix the unit tests don't cover.
#   --e2e <filter>          Also run targeted E2E against this worktree's own stack, e.g.
#                           --e2e "ClassName~SignInTests". Restarts the stack first if any source
#                           file is newer than it.
#   --e2e-all               Also run the whole E2E suite against this worktree's stack (one stack
#                           runs one test at a time; ./tools/e2e-shard.py is the fast way)
#   --integration <filter>  Also run the named SQL integration test classes (Testcontainers; needs
#                           only Docker), e.g. --integration "ClassName~OrderSqlIntegrationTests".
#                           A filter is required: an unfiltered integration run is never what you
#                           want from the gate.
#
# land options:
#   --keep           Merge, but leave the worktree and its stack in place
#   --no-verify      Skip the post-rebase build + unit run (you have a reason). Land skips it on
#                    its own when the rebased commit is exactly the code the last full gate passed.
#
# ship options:
#   --migration-verified   Required when the push carries a new EF migration. Says you have
#                          applied it to a database holding the PRE-migration rows, not just a
#                          freshly seeded one. See the note below.
#
# The rules this enforces:
#   - Work never happens in the primary checkout; that stays on main.
#   - A worktree's Aspire stack belongs to that worktree alone (run-dev.sh claims the port slot with
#     flock, and names its containers after the worktree).
#   - Only main is ever pushed to origin. Feature branches stay local, always.
#   - A landed worktree is deleted, along with its branch and its containers.
#   - Landing is not shipping. A push to main auto-deploys to production
#     (.github/workflows/deploy-prod.yml), so the push is its own deliberate act. In TurfHand, land
#     used to push by default; a migration that passed every test on a fresh seed went out with it
#     and crash-looped in production on a duplicate key. Fifty minutes later land stopped pushing.
#   - A push carrying a new migration needs --migration-verified. A data migration tested only on a
#     freshly seeded database proves nothing: the rows it rewrites do not exist there, so every
#     UPDATE matches nothing and every collision the real data would hit stays invisible.

set -uo pipefail

C_RED='\e[31m'; C_GREEN='\e[32m'; C_YELLOW='\e[33m'; C_CYAN='\e[36m'; C_DIM='\e[90m'; C_OFF='\e[0m'
say()  { echo -e "$1"; }
info() { echo -e "${C_CYAN}$1${C_OFF}"; }
ok()   { echo -e "${C_GREEN}$1${C_OFF}"; }
warn() { echo -e "${C_YELLOW}$1${C_OFF}"; }
die()  { echo -e "${C_RED}Error: $1${C_OFF}" >&2; exit 1; }

# ---------------------------------------------------------------- repo location

command -v git >/dev/null || die "git is not on PATH."
git rev-parse --git-dir >/dev/null 2>&1 || die "not inside a git repository."

# The first entry of `git worktree list` is always the primary checkout.
PRIMARY="$(git worktree list --porcelain | awk '/^worktree /{print $2; exit}')"
[ -n "$PRIMARY" ] || die "could not locate the primary worktree."
WT_ROOT="$(dirname "$PRIMARY")"
WT_PREFIX="$(basename "$PRIMARY")"
HERE="$(git rev-parse --show-toplevel)"
IS_PRIMARY=false
[ "$HERE" = "$PRIMARY" ] && IS_PRIMARY=true

# Settings come from the primary's copy, so every worktree agrees on them whatever its branch holds.
PROJECT_CONF="$PRIMARY/tools/project.conf"
[ -f "$PROJECT_CONF" ] || PROJECT_CONF="$HERE/tools/project.conf"
# shellcheck source=tools/project.conf
[ -f "$PROJECT_CONF" ] && . "$PROJECT_CONF"

MAX_WORKTREES="${TEMPLATEAPP_MAX_WORKTREES:-${MAX_WORKTREES:-6}}"   # each stack is ~3 GB of RAM
STACK_SOFT_LIMIT=4                                                 # warn past this many *running* stacks
START_TIMEOUT=2100                                                 # a fresh worktree builds everything first
STOP_TIMEOUT=120                                                   # an old stack stopped for a restart has this long to let go

CI_SOLUTION="TemplateApp.CI.slnf"
UNIT_TESTS="tests/TemplateApp.Tests/TemplateApp.Tests.csproj"
E2E_TESTS="tests/TemplateApp.E2ETests/TemplateApp.E2ETests.csproj"
DEPLOY_WORKFLOW=".github/workflows/deploy-prod.yml"

# --------------------------------------------------------------- small helpers

wt_dir_for()   { echo "$WT_ROOT/$WT_PREFIX-$(echo "$1" | tr '[:upper:]' '[:lower:]' | tr '/' '-')"; }
instance_url() { sed -n 's/.*"uiUrl"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$1/.aspire-instance.json" 2>/dev/null | head -1; }
health_ok()    { curl -fsS -m 8 -o /dev/null "$1/health/ready" 2>/dev/null; }
recorded_slot() { sed -n 's/.*"slot"[[:space:]]*:[[:space:]]*\([0-9][0-9]*\).*/\1/p' "$1/.aspire-instance.json" 2>/dev/null | head -1; }

# Where run-dev.sh keeps its port-slot lock files. Overridable only so the tooling test can use a
# temp directory instead of the real locks; run-dev.sh reads the same variable.
SLOT_LOCK_DIR="${TEMPLATEAPP_SLOT_LOCK_DIR:-/tmp}"
slot_lock_file() { echo "$SLOT_LOCK_DIR/templateapp-slot-$1.lock"; }

# The PIDs that hold the flock on a lock file, one per line.
#
# Read from /proc/PID/fdinfo, not /proc/locks. /proc/locks hides a lock whose owner's PID does not
# translate into the reader's PID namespace, and on WSL2 that hid a live slot lock from a shell that
# could plainly see the run-dev.sh holding it. A descriptor's fdinfo carries a "lock:" line for as
# long as that open file holds the lock, whoever is asking.
slot_lock_holders() {
    local lock fdlink pid fd
    lock="$(readlink -f "$1" 2>/dev/null)" || return 0
    [ -n "$lock" ] || return 0
    while read -r fdlink; do
        [ -z "$fdlink" ] && continue
        pid="${fdlink#/proc/}"; pid="${pid%%/*}"
        fd="${fdlink##*/}"
        grep -q '^lock:.*FLOCK' "/proc/$pid/fdinfo/$fd" 2>/dev/null && echo "$pid"
    done < <(find /proc/[0-9]*/fd -mindepth 1 -maxdepth 1 -lname "$lock" 2>/dev/null) | sort -u
}

# The worktree a slot-lock holder belongs to.
#
# The holder is a run-dev.sh supervisor, and the worktree it serves is the checkout its script lives
# in: the parent of the tools/ folder holding run-dev.sh. That is resolved from the script argument
# against the process's working directory. Anything else holding the lock is placed by its working
# directory (run-dev.sh also cd's to its checkout root, so for it the two agree).
holder_worktree() {
    local pid="$1" cwd arg
    cwd="$(readlink -f "/proc/$pid/cwd" 2>/dev/null)"
    while IFS= read -r -d '' arg; do
        if [ "${arg##*/}" = "run-dev.sh" ]; then
            case "$arg" in /*) ;; *) arg="$cwd/$arg" ;; esac
            readlink -f "$(dirname "$arg")/.." 2>/dev/null
            return 0
        fi
    done 2>/dev/null < "/proc/$pid/cmdline"
    [ -n "$cwd" ] && echo "$cwd"
}

# Who holds the port slot this worktree recorded in .aspire-instance.json. Prints one word:
#   none   no slot recorded
#   free   nobody holds it
#   mine   this worktree's own run-dev.sh holds it
#   other  something else does, usually another worktree's stack
#
# "other" is the case that matters. A stopped worktree keeps its record on purpose, and run-dev.sh
# hands the free slot to the next worktree that starts, so two worktrees routinely record the same
# slot. The lock being held only says SOMEBODY is on that block; whether it is this worktree is a
# separate question, and getting it wrong aims this worktree at another one's stack.
slot_owner() {
    local wt slot lock pid dir
    wt="$(readlink -f "$1" 2>/dev/null || echo "$1")"
    slot="$(recorded_slot "$wt")"
    [ -n "$slot" ] || { echo none; return 0; }
    lock="$(slot_lock_file "$slot")"
    if [ ! -e "$lock" ] || flock -n "$lock" true >/dev/null 2>&1; then echo free; return 0; fi
    while read -r pid; do
        [ -z "$pid" ] && continue
        dir="$(holder_worktree "$pid")"
        # The trailing slash keeps a sibling named after this one (app vs app-foo) out.
        case "$dir/" in "$wt/"*) echo mine; return 0 ;; esac
    done < <(slot_lock_holders "$lock")
    echo other
}

# This worktree's UI URL, but only when the stack answering it is this worktree's. Prints nothing
# otherwise. A recorded URL that answers its health check is not proof: when another worktree has
# since taken the slot, the URL answers for THAT stack, and E2E aimed there wipes its database.
own_stack_url() {
    local wt="$1" url
    url="$(instance_url "$wt")"
    [ -n "$url" ] || return 0
    [ "$(slot_owner "$wt")" = other ] && return 0
    health_ok "$url" && echo "$url"
    return 0
}

# Is an instance for this worktree already alive: running, or still starting up?
#
# run-dev.sh claims its port block by holding an exclusive flock on the slot's lock file for the
# life of the instance, and it takes that lock early, before the long first build. So the lock
# answers the question during the window where nothing is listening yet and there is no dotnet
# process to find. Asking run-dev.sh's own mechanism keeps the two in agreement.
#
# The lock only counts when THIS worktree holds it. Asking "is anybody holding my recorded slot"
# made a stopped worktree whose slot had been taken by another worktree believe its own stack was
# starting, and `verify --e2e` waited on a stack that was not its own.
#
# Falls back to looking for a live AppHost when the slot is not ours, matching the way run-dev.sh's
# own kill_instance_processes identifies what belongs to a worktree.
stack_starting_or_running() {
    local wt="$1" pid exe

    [ "$(slot_owner "$wt")" = mine ] && return 0

    # Ask what each process is running, not what its command line mentions. Matching words in the
    # command line counted any shell that happened to be sitting in the worktree and naming a project
    # (`cd <wt> && docker build -f src/TemplateApp.UI/Dockerfile`) as a live stack, and `up` then
    # waited half an hour on nothing. The trailing slash keeps a sibling worktree whose name starts
    # with this one's from matching, the same way run-dev.sh scopes its own cleanup.
    while read -r pid; do
        [ -z "$pid" ] && continue
        exe="$(readlink "/proc/$pid/exe" 2>/dev/null)"
        [ "${exe##*/}" = "dotnet" ] && return 0
    done < <(pgrep -f "$wt/" 2>/dev/null)

    return 1
}

# Worktrees this script manages: siblings named <primary>-*, minus the primary and minus the shard
# worktrees e2e-shard.py owns.
managed_worktrees() {
    git -C "$PRIMARY" worktree list --porcelain | awk '/^worktree /{print $2}' | while read -r p; do
        [ "$p" = "$PRIMARY" ] && continue
        case "$(basename "$p")" in "$WT_PREFIX"-e2e-*) continue ;; esac
        echo "$p"
    done
}

running_stacks() {
    local n=0 p
    while read -r p; do
        [ -z "$p" ] && continue
        # Two worktrees can record the same slot; only the one holding it is running.
        [ -n "$(own_stack_url "$p")" ] && n=$((n + 1))
    done < <(git -C "$PRIMARY" worktree list --porcelain | awk '/^worktree /{print $2}')
    echo "$n"
}

has_origin()      { git -C "$PRIMARY" remote get-url origin >/dev/null 2>&1; }
has_origin_main() { git -C "$1" rev-parse --verify --quiet refs/remotes/origin/main >/dev/null 2>&1; }

# Which ref new work should sit on top of. Local main is the trunk; origin is only where it gets
# pushed. If a push ever failed, or main was landed and not yet shipped, local main is ahead of
# origin/main, and branching or rebasing onto origin/main would silently drop those commits.
resolve_trunk() {
    local wt="$1"
    has_origin_main "$wt" || { echo main; return 0; }   # nothing on origin yet: local main is all there is
    if git -C "$wt" merge-base --is-ancestor origin/main main 2>/dev/null; then
        echo main                      # main is ahead of, or equal to, origin/main
    elif git -C "$wt" merge-base --is-ancestor main origin/main 2>/dev/null; then
        echo origin/main               # origin/main is ahead; main will fast-forward onto it
    else
        return 1                       # diverged
    fi
}

# Fetch origin's main. Returns 0 when origin/main is current (or origin has no main yet: a new,
# empty GitHub repo is not an outage), 1 when there is no origin remote, 2 when origin can't be
# reached. Callers that decide what to rebase onto must treat 2 as fatal: deciding on a stale
# origin/main is how commits get dropped.
fetch_origin() {
    has_origin || return 1
    local heads
    heads="$(git -C "$1" ls-remote --heads origin main 2>/dev/null)" || return 2
    [ -n "$heads" ] || return 0
    git -C "$1" fetch origin main --quiet 2>/dev/null || return 2
    return 0
}

require_linked() {
    [ "$IS_PRIMARY" = false ] || die "run this from inside a feature worktree, not the primary checkout at $PRIMARY.
       Create one with: ./tools/worktree.sh new <name>"
}

current_branch() { git -C "$HERE" symbolic-ref --quiet --short HEAD 2>/dev/null; }

# ------------------------------------------------------------------------ start

# start_stack <worktree> [run-dev.sh args...]. With args (up --skip-seed), the stack is (re)started
# with them even when one is already up: run-dev.sh stops this worktree's own processes first and
# keeps its containers, so the database survives the restart.
start_stack() {
    # Declared separately, not chained on one `local` line: under `set -u` bash does not let a later
    # assignment in the same `local` statement read an earlier one, so `marker="$wt/..."` died with
    # "wt: unbound variable" before this ever started a stack.
    local wt="$1"; shift
    local restart_args=("$@")
    local marker="$wt/.aspire-instance.json"
    local log="$wt/.aspire-start.log"
    local before=0; [ -f "$marker" ] && before="$(stat -c %Y "$marker" 2>/dev/null || echo 0)"

    local url; url="$(own_stack_url "$wt")"
    if [ -n "$url" ] && [ "${#restart_args[@]}" -gt 0 ]; then
        info "Restarting this worktree's stack with ${restart_args[*]} (its containers and database stay)..."
        url=""
    elif [ -n "$url" ]; then
        ok "Stack already up: $url"
        local changed; changed="$(newer_than_stack "$wt")"
        if [ -n "$changed" ]; then
            warn "It is serving the build from when it started; ${changed#"$wt"/} has changed since.
       To pick that up:  ./tools/worktree.sh down && ./tools/worktree.sh up   (verify --e2e restarts it for you)"
        fi
        return 0
    fi

    # The recorded slot now belongs to another worktree's stack. Its URL answers, but not for us.
    # Starting is right: run-dev.sh finds the recorded slot taken and claims a free one.
    if [ "$(slot_owner "$wt")" = other ]; then
        info "Slot $(recorded_slot "$wt") recorded here is now held by another worktree's stack; this one will start on a free slot."
    fi

    # A recorded URL that does not answer means one of two very different things, and starting a
    # second run-dev.sh is wrong for both. If an instance is already up (mid-build, or wedged) the
    # second one cannot have the port block (its predecessor holds the flock), so it lands on a
    # *different* slot while both fight over the same container names. If nothing is running, the
    # file is just the record of a stopped stack and starting is exactly right.
    local already=false
    if [ "${#restart_args[@]}" -eq 0 ] && stack_starting_or_running "$wt"; then already=true; fi

    if [ "$already" = true ]; then
        info "An instance for this worktree is already running or starting; waiting on it rather than starting a second."
    else
        local running; running="$(running_stacks)"
        if [ "$running" -ge "$STACK_SOFT_LIMIT" ]; then
            warn "$running stacks are already running (~3 GB each). Watch your memory."
        fi

        info "Starting this worktree's dedicated stack (first start builds everything)..."
        # The redirections go on the *subshell*, not just on run-dev.sh, and they happen before the
        # job is backgrounded. A background child inherits whatever stdout the subshell was handed,
        # so if any caller wraps this in $(...) the child holds that pipe open for as long as the
        # stack runs and the capture never sees EOF: the whole command hangs after printing "Stack
        # ready". Redirecting only run-dev.sh is not enough; that was the bug.
        # setsid nohup: the stack must survive the caller. An agent's shell tool kills what it
        # started when the call times out (ten minutes), and took six E2E stacks down with it once.
        ( cd "$wt" && exec >"$log" 2>&1 </dev/null; setsid nohup ./tools/run-dev.sh "${restart_args[@]}" & )
    fi

    local deadline=$(( $(date +%s) + START_TIMEOUT ))
    url=""
    # An instance that holds this worktree's slot already wrote the marker when it claimed the slot,
    # so the marker will not change again. Waiting for it to change waited out the full timeout and
    # then called a healthy stack wedged. Only trust it when the slot is ours.
    if [ "$already" = true ] && [ "$(slot_owner "$wt")" = mine ]; then url="$(instance_url "$wt")"; fi
    while [ "$(date +%s)" -lt "$deadline" ]; do
        if [ -z "$url" ]; then
            local mt=0; [ -f "$marker" ] && mt="$(stat -c %Y "$marker" 2>/dev/null || echo 0)"
            [ "$mt" -gt "$before" ] && url="$(instance_url "$wt")"
        elif health_ok "$url"; then
            ok "Stack ready: $url"
            say "${C_DIM}  dashboard: $(sed -n 's/.*"dashboardUrl"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$marker" | head -1)${C_OFF}"
            say "${C_DIM}  log:       $log  (the dashboard login link is in it: grep 'login?t=')${C_OFF}"
            return 0
        fi
        sleep 5
    done
    if [ "$already" = true ]; then
        die "an instance for this worktree is running but never became healthy (${START_TIMEOUT}s).
       It is wedged, not missing; starting another would only claim a second port block.
       Clear it first:  ./tools/worktree.sh down
       Then:            ./tools/worktree.sh up
       Log: $log"
    fi
    die "stack was not ready in ${START_TIMEOUT}s. See $log"
}

# The first source file changed since this worktree's stack started, or nothing. The stack serves
# the web app (and Functions) as they were built when it started, and nothing rebuilds them while it
# runs, so a change made after `up` is not what E2E would test. .aspire-instance.json is written
# when run-dev.sh claims its slot at each start (and --stop leaves it alone), so its time is the
# start. Build output and dot-directories are not source.
#
# In TurfHand a one-character markup fix "failed" two E2E runs in a row: the stack had started
# before the fix and was still serving the old build.
newer_than_stack() {
    local wt="$1" marker="$1/.aspire-instance.json"
    [ -f "$marker" ] && [ -d "$wt/src" ] || return 0
    find "$wt/src" \( -name bin -o -name obj -o -name node_modules -o -name '.*' \) -prune \
        -o -type f -newer "$marker" -print -quit 2>/dev/null
}

stop_stack() {
    ( cd "$1" && ./tools/run-dev.sh --stop )
}

# Sets STACK_URL rather than echoing it. Capturing a function that starts a long-running daemon is
# the trap this avoids: $(ensure_stack) blocks until every process holding the pipe exits, and the
# stack is meant to outlive the call.
#
# A stack that is up but older than the source is restarted, not reused: E2E against it tests the
# old build and passes or fails for reasons that aren't in the code.
STACK_URL=""
ensure_stack() {
    STACK_URL="$(own_stack_url "$HERE")"
    if [ -n "$STACK_URL" ]; then
        local changed; changed="$(newer_than_stack "$HERE")"
        [ -z "$changed" ] && return 0
        info "This worktree's stack is older than the source (${changed#"$HERE"/} changed since it started); restarting it so E2E tests the current code."
        stop_stack "$HERE" >/dev/null 2>&1
        STACK_URL=""
        # The stop returns while the old instance's processes may still be exiting and holding the slot lock. Starting
        # then found "an instance already running or starting" and waited START_TIMEOUT on a stack that was going away.
        # Wait it out here.
        local waited=0
        while stack_starting_or_running "$HERE"; do
            if [ "$waited" -ge "$STOP_TIMEOUT" ]; then
                warn "the old stack still holds this worktree's slot ${STOP_TIMEOUT}s after it was stopped.
       Clear it:  ./tools/worktree.sh down   (then run this again)"
                return 1
            fi
            sleep 1
            waited=$((waited + 1))
        done
    fi
    start_stack "$HERE" || return 1
    STACK_URL="$(instance_url "$HERE")"
    [ -n "$STACK_URL" ] || { warn "the stack started but no instance URL was recorded."; return 1; }
}

# --------------------------------------------------------------------- commands

cmd_new() {
    local name="" start=false adopt=false
    while [ $# -gt 0 ]; do
        case "$1" in
            --start) start=true ;;
            --adopt) adopt=true ;;
            -*)      die "unknown option for new: $1" ;;
            *)       if [ -z "$name" ]; then name="$1"; else die "unexpected argument: $1"; fi ;;
        esac
        shift
    done
    [ -n "$name" ] || die "usage: ./tools/worktree.sh new <name> [--start] [--adopt]"
    case "$name" in
        e2e-*|*[!A-Za-z0-9._/-]*) die "'$name' is not a usable branch name (letters, digits, . _ - / only; 'e2e-*' is reserved for the shard runner)." ;;
    esac

    local count; count="$(managed_worktrees | wc -l)"
    [ "$count" -ge "$MAX_WORKTREES" ] && die "$count worktrees already exist (cap $MAX_WORKTREES, ~3 GB per running stack).
       Land or abandon one first: ./tools/worktree.sh list"

    local wt; wt="$(wt_dir_for "$name")"
    [ -e "$wt" ] && die "$wt already exists."
    git -C "$PRIMARY" show-ref --verify --quiet "refs/heads/$name" && die "branch '$name' already exists."
    git -C "$PRIMARY" rev-parse --verify --quiet main >/dev/null || die "there is no local main branch to branch off. Commit something on main first."

    local base="main" fetched=0
    info "Fetching origin..."
    fetch_origin "$PRIMARY" || fetched=$?
    case "$fetched" in
        0)
            base="$(resolve_trunk "$PRIMARY")" || die "local main and origin/main have diverged.
       Reconcile $PRIMARY before branching off it:  git -C $PRIMARY log --oneline origin/main..main"
            if [ "$base" = "main" ] && has_origin_main "$PRIMARY"; then
                local unshipped; unshipped="$(git -C "$PRIMARY" rev-list --count origin/main..main)"
                [ "$unshipped" -gt 0 ] && warn "local main is $unshipped commit(s) ahead of origin/main (landed, not shipped); branching off local main."
            fi
            ;;
        1) warn "No origin remote; branching off local main." ;;
        *) warn "Could not reach origin; branching off local main instead." ;;
    esac

    # --adopt carries work-in-progress out of the primary checkout and into the new worktree, then
    # stashes the primary clean. Nothing is destroyed: `git stash list` still has it. This is the
    # recovery for an agent that started editing the primary checkout by mistake.
    local patch="" untracked=""
    if [ "$adopt" = true ]; then
        patch="$(git -C "$PRIMARY" diff --binary HEAD)"
        untracked="$(git -C "$PRIMARY" ls-files --others --exclude-standard)"
        [ -z "$patch" ] && [ -z "$untracked" ] && { warn "Nothing to adopt; the primary checkout is clean."; adopt=false; }
    fi

    info "Creating worktree $wt on branch '$name' off $base..."
    git -C "$PRIMARY" worktree add -b "$name" "$wt" "$base" >/dev/null || die "git worktree add failed."

    if [ "$adopt" = true ]; then
        info "Adopting work-in-progress from the primary checkout..."
        if [ -n "$patch" ]; then
            printf '%s\n' "$patch" | git -C "$wt" apply --binary - \
                || die "could not replay the primary's changes onto $base. $wt exists but is empty of them."
        fi
        local rel
        while read -r rel; do
            [ -z "$rel" ] && continue
            mkdir -p "$wt/$(dirname "$rel")" && cp -p "$PRIMARY/$rel" "$wt/$rel"
        done <<< "$untracked"
        git -C "$PRIMARY" stash push -u -q -m "adopted into $name" \
            || die "changes were copied to $wt but the primary could not be stashed clean. Tidy $PRIMARY by hand."
        ok "Adopted. The primary is clean; its previous state is in: git -C $PRIMARY stash list"
    fi

    ok "Worktree ready: $wt"
    say "${C_DIM}  branch:  $name (local only, never pushed to origin)${C_OFF}"
    say "${C_DIM}  base:    $base @ $(git -C "$wt" rev-parse --short HEAD)${C_OFF}"
    say ""
    if [ "$start" = true ]; then
        start_stack "$wt"
    else
        say "Next:  cd $wt"
        say "       ./tools/worktree.sh up        # when you need the app running"
        say "       ./tools/worktree.sh verify    # build + unit tests"
        say "       ./tools/worktree.sh land      # rebase, verify, merge to local main, clean up"
    fi
}

cmd_up() {
    require_linked
    local args=()
    while [ $# -gt 0 ]; do
        case "$1" in
            --skip-seed) args+=(--skip-seed) ;;
            *) die "unknown option for up: $1" ;;
        esac
        shift
    done
    start_stack "$HERE" "${args[@]}"
}

cmd_down() {
    require_linked
    info "Stopping this worktree's stack..."
    stop_stack "$HERE"
}

cmd_list() {
    say "=== Worktrees of $WT_PREFIX ==="
    printf "%-34s %-24s %-7s %-40s %s\n" "WORKTREE" "BRANCH" "AHEAD" "STACK" "STATE"
    local p
    while read -r p; do
        [ -z "$p" ] && continue
        local name branch ahead url state stack
        name="$(basename "$p")"
        branch="$(git -C "$p" symbolic-ref --quiet --short HEAD 2>/dev/null || echo '(detached)')"
        ahead="$(git -C "$p" rev-list --count main.."$branch" 2>/dev/null || echo '-')"
        [ "$p" = "$PRIMARY" ] && ahead='-'
        url="$(instance_url "$p")"
        if [ -z "$url" ]; then stack='(not started)'
        elif [ -n "$(own_stack_url "$p")" ]; then stack="$url"
        elif [ "$(slot_owner "$p")" = other ]; then stack="$url (down, slot taken)"
        else stack="$url (down)"; fi
        if [ -n "$(git -C "$p" status --porcelain 2>/dev/null)" ]; then state='dirty'; else state='clean'; fi
        [ "$p" = "$PRIMARY" ] && state="$state, primary"
        printf "%-34s %-24s %-7s %-40s %s\n" "$name" "$branch" "$ahead" "$stack" "$state"
    done < <(git -C "$PRIMARY" worktree list --porcelain | awk '/^worktree /{print $2}')
    say ""
    say "${C_DIM}cap: $MAX_WORKTREES feature worktrees; each running stack is ~3 GB${C_OFF}"
}

# The gate's stamp: the tree that last passed build + every unit test in this worktree, as git would
# commit it (untracked files in, ignored files out). land skips its post-rebase rerun when the rebased
# commit is that same tree: the final run already tested exactly this code.
verified_stamp() { git -C "$HERE" rev-parse --path-format=absolute --git-path templateapp-verified-tree; }
worktree_tree() {
    local dir rc
    dir="$(mktemp -d)" || return 1
    ( cd "$HERE" && export GIT_INDEX_FILE="$dir/index" \
        && git read-tree HEAD && git add -A && git write-tree )
    rc=$?
    rm -rf "$dir"
    return "$rc"
}
already_verified() {
    local stamp; stamp="$(cat "$(verified_stamp)" 2>/dev/null)"
    [ -n "$stamp" ] && [ "$stamp" = "$(git -C "$HERE" rev-parse 'HEAD^{tree}')" ]
}

run_verify() {
    local e2e_filter="$1" e2e_all="$2" integration_filter="${3:-}" unit="${4:-all}"

    # Taken before the build, so an edit made while the tests run isn't stamped as verified.
    local tree=""
    [ "$unit" = all ] && tree="$(worktree_tree 2>/dev/null)"

    info "[1/2] Building $CI_SOLUTION..."
    ( cd "$HERE" && dotnet build "$CI_SOLUTION" --nologo -v minimal ) || return 1

    # Integration tests are excluded here by category: they start SQL Server containers and are run
    # by name (--integration) for the classes a change touches, never as part of the default gate.
    # Then the cheap-to-expensive order: unit, integration, E2E last.
    case "$unit" in
        all)
            info "[2/2] Running unit tests..."
            ( cd "$HERE" && dotnet test "$UNIT_TESTS" --no-build --nologo -v minimal \
                --filter "TestCategory!=Integration" ) || return 1
            [ -n "$tree" ] && echo "$tree" > "$(verified_stamp)" ;;
        none)
            warn "[2/2] Skipping the unit tests (--no-unit). This is not the gate." ;;
        *)
            info "[2/2] Running the named unit tests ($unit)..."
            ( cd "$HERE" && dotnet test "$UNIT_TESTS" --no-build --nologo -v minimal \
                --filter "TestCategory!=Integration&($unit)" ) || return 1
            warn "Only the named unit tests ran. This is not the gate." ;;
    esac

    if [ -n "$integration_filter" ]; then
        info "SQL integration tests ($integration_filter)..."
        ( cd "$HERE" && dotnet test "$UNIT_TESTS" --no-build --nologo -v minimal \
            --filter "TestCategory=Integration&($integration_filter)" ) || return 1
    fi

    if [ -n "$e2e_filter" ] || [ "$e2e_all" = true ]; then
        ensure_stack || return 1
        local url="$STACK_URL"
        info "E2E against this worktree's own stack: $url"
        local args=(test "$E2E_TESTS" --logger "console;verbosity=normal")
        if [ -n "$e2e_filter" ]; then
            args+=(--filter "$e2e_filter")
        else
            warn "The full E2E suite on one stack runs one test at a time. ./tools/e2e-shard.py is the fast way."
        fi
        ( cd "$HERE" && E2E_BASE_URL="$url" dotnet "${args[@]}" ) || return 1
    fi
    return 0
}

cmd_verify() {
    require_linked
    local e2e_filter="" e2e_all=false integration_filter="" unit=all
    while [ $# -gt 0 ]; do
        case "$1" in
            --unit)        shift; [ "$unit" = all ] || die "use --unit or --no-unit, not both."
                           unit="${1:-}"; [ -n "$unit" ] && [ "$unit" != all ] && [ "$unit" != none ] \
                               || die "--unit needs a filter expression, e.g. \"ClassName~InvoiceServiceTests\"." ;;
            --no-unit)     [ "$unit" = all ] || die "use --unit or --no-unit, not both."; unit=none ;;
            --e2e)         shift; e2e_filter="${1:-}"; [ -n "$e2e_filter" ] || die "--e2e needs a filter expression." ;;
            --e2e-all)     e2e_all=true ;;
            --integration) shift; integration_filter="${1:-}"; [ -n "$integration_filter" ] || die "--integration needs a filter expression, e.g. \"ClassName~FooSqlIntegrationTests\"." ;;
            *)             die "unknown option for verify: $1" ;;
        esac
        shift
    done
    if [ "$unit" = none ] && [ -z "$integration_filter" ] && [ -z "$e2e_filter" ] && [ "$e2e_all" = false ]; then
        die "--no-unit runs nothing but the build without --integration or --e2e."
    fi
    run_verify "$e2e_filter" "$e2e_all" "$integration_filter" "$unit" || die "verification failed. Nothing was merged."
    if [ "$unit" = all ]; then ok "Verified."; else ok "The named tests passed (not the full gate)."; fi
}

cmd_land() {
    require_linked
    local keep=false verify=true
    while [ $# -gt 0 ]; do
        case "$1" in
            --keep)      keep=true ;;
            --no-verify) verify=false ;;
            --push)      die "land never pushes. Landing is not shipping: run ./tools/worktree.sh ship from the primary afterward." ;;
            *)           die "unknown option for land: $1" ;;
        esac
        shift
    done

    local branch; branch="$(current_branch)"
    [ -n "$branch" ] || die "this worktree is on a detached HEAD; nothing to land."
    [ "$branch" = "main" ] && die "this worktree is on main. Feature work belongs on its own branch."
    [ -z "$(git -C "$HERE" status --porcelain)" ] || die "the working tree has uncommitted changes. Commit them first:
$(git -C "$HERE" status --short | sed 's/^/       /')"

    local primary_branch; primary_branch="$(git -C "$PRIMARY" symbolic-ref --quiet --short HEAD)"
    [ "$primary_branch" = "main" ] || die "the primary checkout is on '$primary_branch', not main.
       Land needs it on main to fast-forward. Fix $PRIMARY first."

    info "[1/6] Fetching origin..."
    local fetched=0
    fetch_origin "$HERE" || fetched=$?
    case "$fetched" in
        0) ;;
        1) say "${C_DIM}       no origin remote; landing on local main${C_OFF}" ;;
        *) die "could not fetch origin. Land decides what to rebase onto from it; try again when it's reachable." ;;
    esac

    # Whichever main is ahead. Rebasing onto origin/main while local main had landed-but-unshipped
    # commits would quietly drop them.
    local trunk; trunk="$(resolve_trunk "$HERE")" || die "local main and origin/main have diverged.
       Reconcile $PRIMARY first:  git -C $PRIMARY log --oneline origin/main..main"

    local ahead; ahead="$(git -C "$HERE" rev-list --count "$trunk".."$branch")"
    [ "$ahead" -gt 0 ] || die "'$branch' has no commits that $trunk doesn't already have."
    say "${C_DIM}       $ahead commit(s) to land on $trunk${C_OFF}"

    # The fast-forward at step 4 fails if a file this branch touches is also modified or untracked in
    # the primary checkout. Catch that here, in seconds, rather than after a full test run.
    local collisions
    collisions="$(comm -12 \
        <(git -C "$HERE" diff --name-only "$trunk".."$branch" | sort -u) \
        <(git -C "$PRIMARY" status --porcelain | sed 's/^...//' | sed 's/.* -> //' | sort -u))"
    [ -z "$collisions" ] || die "the primary checkout has uncommitted work on files this branch also changes:
$(echo "$collisions" | sed 's/^/       /')
       main cannot be fast-forwarded over those. Clean up $PRIMARY first."

    info "[2/6] Rebasing '$branch' onto $trunk..."
    if ! git -C "$HERE" rebase "$trunk"; then
        git -C "$HERE" rebase --abort 2>/dev/null
        die "rebase hit conflicts and was aborted; nothing changed.
       Resolve by hand:  git rebase $trunk
       Then re-run:      ./tools/worktree.sh land"
    fi

    if [ "$verify" = true ] && already_verified; then
        info "[3/6] Not re-verifying: this exact code already passed build + every unit test here,"
        say "${C_DIM}       and the rebase brought in nothing new${C_OFF}"
    elif [ "$verify" = true ]; then
        info "[3/6] Re-verifying on top of the rebase..."
        run_verify "" false || die "verification failed after the rebase. Nothing was merged.
       The branch is rebased and intact: fix, commit, and re-run land."
    else
        warn "[3/6] Skipping verification (--no-verify)."
    fi

    info "[4/6] Fast-forwarding main..."
    git -C "$PRIMARY" merge --ff-only "$branch" || die "main could not be fast-forwarded to '$branch'.
       Nothing was pushed. Check $PRIMARY for local commits or a dirty tree."

    info "[5/6] Not pushing. main is merged locally only."

    if [ "$keep" = true ]; then
        ok "Landed. Worktree kept at $HERE (--keep)."
        return 0
    fi

    info "[6/6] Stopping the stack and removing the worktree..."
    ( cd "$HERE" && ./tools/run-dev.sh --stop >/dev/null 2>&1 )
    cd "$PRIMARY" || die "could not enter $PRIMARY"
    git -C "$PRIMARY" worktree remove --force "$HERE" || die "could not remove $HERE; remove it by hand."
    git -C "$PRIMARY" branch -d "$branch" >/dev/null 2>&1 || git -C "$PRIMARY" branch -D "$branch" >/dev/null 2>&1
    git -C "$PRIMARY" worktree prune

    ok "Landed '$branch' on main."
    say "${C_DIM}  worktree removed, branch deleted, containers gone${C_OFF}"
    say "${C_DIM}  this directory no longer exists: cd $PRIMARY${C_OFF}"
    say ""
    say "${C_YELLOW}  main is ahead of origin and nothing has deployed.${C_OFF}"
    say "${C_DIM}  When you want it live:  ./tools/worktree.sh ship${C_OFF}"
}

# The range ship would push: origin/main..main, or all of main on a first push.
ship_range() { if has_origin_main "$PRIMARY"; then echo "origin/main..main"; else echo "main"; fi; }

# Refuses a push that carries a new EF migration unless the caller says they have applied it to a
# database holding the pre-migration rows. Prints what it found so the refusal names the file rather
# than the rule.
assert_migrations_verified() {
    local acknowledged="$1"
    [ "$acknowledged" = true ] && return 0

    local added
    added="$(git -C "$PRIMARY" log --format= --name-only --diff-filter=A "$(ship_range)" \
             -- 'src/*/Migrations/*.cs' 2>/dev/null \
             | grep -v -e 'ModelSnapshot\.cs$' -e '\.Designer\.cs$' -e '^$' | sort -u || true)"
    [ -n "$added" ] || return 0

    warn "This push adds a migration:"
    say "$(echo "$added" | sed 's/^/       /')"
    say ""
    say "       A migration is not tested until it has run against data shaped like"
    say "       production's. A freshly seeded database does not carry the rows a data"
    say "       migration rewrites, so its UPDATEs match nothing and it passes for the"
    say "       wrong reason. Apply it to a copy of the pre-migration data:"
    say ""
    say "${C_DIM}         ./tools/backup-prod.sh           # read-only export, imports into this checkout's SQL${C_OFF}"
    say "${C_DIM}         ./tools/run-dev.sh --skip-seed   # let it migrate that data${C_OFF}"
    say ""
    say "       Then re-run with --migration-verified."
    return 1
}

# True when the range touches a path deploy-prod.yml deploys on. The paths come from the workflow's
# own on.push.paths (read by require-current-commit.sh), so this list can't drift from the filter:
# in TurfHand a hand-kept copy here missed paths, and a push that missed the filter landed on origin
# and shipped nothing.
push_deploys() {
    local range="$1" p hit
    local workflow="$PRIMARY/$DEPLOY_WORKFLOW"
    [ -f "$workflow" ] || return 1
    local specs=()
    while read -r p; do
        [ -n "$p" ] && specs+=(":(glob)$p")
    done < <("$PRIMARY/tools/require-current-commit.sh" "$workflow" --print-paths 2>/dev/null)
    [ "${#specs[@]}" -gt 0 ] || return 0   # can't tell: assume it deploys
    hit="$(git -C "$PRIMARY" log --format= --name-only "$range" -- "${specs[@]}" 2>/dev/null | grep -m1 .)"
    [ -n "$hit" ]
}

cmd_ship() {
    local migration_verified=false
    while [ $# -gt 0 ]; do
        case "$1" in
            --migration-verified) migration_verified=true ;;
            *) die "unknown option for ship: $1" ;;
        esac
        shift
    done

    has_origin || die "there is no origin remote to ship to. Add the GitHub remote first."
    local primary_branch; primary_branch="$(git -C "$PRIMARY" symbolic-ref --quiet --short HEAD)"
    [ "$primary_branch" = "main" ] || die "the primary checkout is on '$primary_branch', not main."

    fetch_origin "$PRIMARY" || die "could not fetch origin."
    resolve_trunk "$PRIMARY" >/dev/null || die "local main and origin/main have diverged.
       Reconcile $PRIMARY first:  git -C $PRIMARY log --oneline origin/main..main"

    local range; range="$(ship_range)"
    local ahead; ahead="$(git -C "$PRIMARY" rev-list --count "$range")"
    [ "$ahead" -gt 0 ] || { ok "origin/main is already up to date. Nothing to ship."; return 0; }

    local deploys=false
    push_deploys "$range" && deploys=true

    # Ship pushes main, so it carries everything ANY agent has landed since the last ship, not just
    # this session's work. Read the list. In TurfHand a ship chained after a failed land tried to
    # push another agent's finished phase, migration and all.
    if [ "$deploys" = true ]; then
        info "Shipping $ahead commit(s) to origin/main. This DEPLOYS to production:"
    else
        info "Shipping $ahead commit(s) to origin/main (no deploying paths touched):"
    fi
    say "$(git -C "$PRIMARY" log --format='%h %an  %s' "$range" | sed 's/^/       /')"
    assert_migrations_verified "$migration_verified" || die "nothing was pushed."

    git -C "$PRIMARY" push origin main || die "push failed."

    if [ "$deploys" = true ]; then
        local app="${AZURE_WEB_APP:-<web-app>}" rg="${AZURE_RESOURCE_GROUP:-<resource-group>}"
        ok "Pushed. The deploy workflow should be starting:"
        # By this push's commit, never "--limit 1": right after a push the newest run listed can still be the previous one,
        # which is already green. A later push makes this run refuse as stale; then watch that one instead.
        say "${C_DIM}  gh run watch --exit-status \$(gh run list --workflow=deploy-prod.yml --commit $(git -C "$PRIMARY" rev-parse main) --limit 1 --json databaseId -q '.[0].databaseId')${C_OFF}"
        say "${C_DIM}  (if it lists nothing, the run hasn't registered yet: wait a few seconds; if it ends refusing a stale deploy, a later push carries this commit)${C_OFF}"
        say "${C_YELLOW}  A green workflow is not proof the new code is running.${C_OFF}"
        say "${C_DIM}  Confirm the newest revision came up and serves this commit:${C_OFF}"
        say "${C_DIM}    ./tools/verify-revision.sh $app $rg $(git -C "$PRIMARY" rev-parse main) --require-traffic${C_OFF}"
        [ -n "${PRODUCTION_URL:-}" ] && say "${C_DIM}    curl -s ${PRODUCTION_URL%/}/health/version${C_OFF}"
    else
        ok "Pushed. Nothing deploys from this one; it touches no path in the workflow's filter."
    fi
}

cmd_abandon() {
    require_linked
    local yes=false
    while [ $# -gt 0 ]; do
        case "$1" in --yes|-y) yes=true ;; *) die "unknown option for abandon: $1" ;; esac
        shift
    done

    local branch; branch="$(current_branch)"
    local ahead; ahead="$(git -C "$HERE" rev-list --count main..HEAD 2>/dev/null || echo 0)"
    if [ "$yes" = false ]; then
        warn "This throws away $ahead commit(s) on '$branch' and deletes $HERE."
        printf "Type the branch name to confirm: "
        read -r reply
        [ "$reply" = "$branch" ] || die "not confirmed; nothing was touched."
    fi

    info "Stopping the stack and removing the worktree..."
    ( cd "$HERE" && ./tools/run-dev.sh --stop >/dev/null 2>&1 )
    cd "$PRIMARY" || die "could not enter $PRIMARY"
    git -C "$PRIMARY" worktree remove --force "$HERE" || die "could not remove $HERE; remove it by hand."
    git -C "$PRIMARY" branch -D "$branch" >/dev/null 2>&1
    git -C "$PRIMARY" worktree prune
    ok "Abandoned '$branch'."
    say "${C_DIM}  this directory no longer exists: cd $PRIMARY${C_OFF}"
}

# ------------------------------------------------------------------- dispatch

# Sourced (by tools/test-worktree.sh) for its functions only; run nothing.
(return 0 2>/dev/null) && return 0

CMD="${1:-}"; [ $# -gt 0 ] && shift

# land and abandon delete the worktree this script lives in. Re-exec from a copy so the running
# script is never the file being removed.
case "$CMD" in
    land|abandon)
        if [ "${TEMPLATEAPP_WT_REEXEC:-}" != "1" ]; then
            TMP="$(mktemp /tmp/templateapp-worktree-XXXXXX.sh)" || die "could not stage a temp copy."
            { cp "${BASH_SOURCE[0]}" "$TMP" && chmod +x "$TMP"; } || die "could not stage a temp copy."
            TEMPLATEAPP_WT_REEXEC=1 TEMPLATEAPP_WT_TMP="$TMP" exec "$TMP" "$CMD" "$@"
        fi
        trap '[ -n "${TEMPLATEAPP_WT_TMP:-}" ] && rm -f "$TEMPLATEAPP_WT_TMP"' EXIT
        ;;
esac

case "$CMD" in
    new)     cmd_new "$@" ;;
    up)      cmd_up "$@" ;;
    down)    cmd_down "$@" ;;
    list)    cmd_list "$@" ;;
    verify)  cmd_verify "$@" ;;
    land)    cmd_land "$@" ;;
    ship)    cmd_ship "$@" ;;
    abandon) cmd_abandon "$@" ;;
    ""|-h|--help|help)
        awk 'NR>1 && /^#/ { sub(/^# ?/, ""); print; next } NR>1 { exit }' "${BASH_SOURCE[0]}"
        ;;
    *) die "unknown command '$CMD'. Try --help." ;;
esac
