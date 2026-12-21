#!/usr/bin/env bash
# shellcheck disable=SC2086  # stage and type lists are space-separated words, split on purpose
#
# The flow tracker: which piece of work is at which step.
#
# The person driving this project shouldn't have to remember the process or name a step. Every
# piece of work is an item with a type and a stage, and every Claude Code session is shown the open
# items when it starts (the SessionStart hook runs `flow.sh hook`). The agent picks up the stage,
# runs the skill that stage names, and moves the item on when the stage's exit criteria are met.
# docs/WORKFLOW.md is the human-readable version of the stage tables below.
#
# Usage:
#   flow.sh status                         Open items, their stage, skill and next step
#   flow.sh new <slug> --type T --title "..." [--stage S] [--cap CAP-NN] [--next "..."]
#   flow.sh set <slug> key=value ...       stage, phase (n/m), plan, plan_view, worktree, capabilities,
#                                          next, title
#   flow.sh advance <slug> [--next "..."]  Move to the stage after this one (phases loop build..verify)
#   flow.sh back <slug> <stage> --reason "..."   Send the work back to an earlier layer
#   flow.sh log <slug> "message"           Add a line to the item's history
#   flow.sh show <slug>                    The whole item, history included
#   flow.sh done <slug>                    Close the item (moves it to the done folder)
#   flow.sh current [--oneline]            The item for this worktree, for the status line
#   flow.sh hook                           What the SessionStart hook prints into the session
#   flow.sh stages [type]                  The stage sequence for a type, or for all types
#
# Where the state lives: in the git common directory (`.git/flow/` of the primary checkout), so
# every worktree sees the same items, nothing ever needs a commit, and the primary checkout stays
# clean. The durable record of the work is still in the repo: specs, the plan's phase table and
# status header, and git history. If this folder is ever lost, rebuild the items from those.

set -euo pipefail

# ---------------------------------------------------------------------------
# The process, as data. Keep docs/WORKFLOW.md in step with these tables.
# ---------------------------------------------------------------------------

TYPES="project feature enhancement bug change"

stages_for() {
    case "$1" in
        project)              echo "setup discovery done" ;;
        feature|enhancement)  echo "interview plan review build land ship verify done" ;;
        bug)                  echo "triage build land ship verify record done" ;;
        change)               echo "build land ship verify done" ;;
        *) return 1 ;;
    esac
}

ALL_STAGES="setup discovery interview plan review triage build land ship verify record done"

skill_for() {
    case "$1" in
        setup)      echo "project-setup" ;;
        discovery)  echo "discovery" ;;
        interview)  echo "interview" ;;
        plan)       echo "write-plan" ;;
        review)     echo "review-loop" ;;
        triage)     echo "fix-bug" ;;
        build)      echo "build-phase" ;;
        land|ship|verify) echo "land-and-ship" ;;
        record)     echo "record-lesson" ;;
        done)       echo "-" ;;
    esac
}

# Who the stage is waiting on when it is not finished: the stakeholder (answers or approval) or the
# agent (work it can do without asking). Shown so the agent knows whether to keep going.
gate_for() {
    case "$1" in
        setup|discovery|interview) echo "stakeholder answers" ;;
        plan)       echo "agent" ;;
        review)     echo "agent, then stakeholder answers and commit approval" ;;
        triage)     echo "agent (stakeholder only if the spec can't answer)" ;;
        build)      echo "agent, then stakeholder commit approval" ;;
        land)       echo "stakeholder approval" ;;
        ship)       echo "stakeholder approval" ;;
        verify)     echo "agent" ;;
        record)     echo "agent" ;;
        done)       echo "-" ;;
    esac
}

# ---------------------------------------------------------------------------

die()  { echo "flow: $*" >&2; exit 1; }
now()  { date '+%Y-%m-%d %H:%M'; }

repo_root() { git rev-parse --show-toplevel 2>/dev/null || die "not inside a git repository"; }
state_dir() {
    local common
    common="$(git rev-parse --path-format=absolute --git-common-dir 2>/dev/null)" || die "not inside a git repository"
    echo "$common/flow"
}
primary_root() { dirname "$(git rev-parse --path-format=absolute --git-common-dir)"; }

ITEMS="" DONE_DIR=""
init_dirs() {
    local s; s="$(state_dir)"
    ITEMS="$s/items"; DONE_DIR="$s/done"
    mkdir -p "$ITEMS" "$DONE_DIR"
}

valid_slug() { [[ "$1" =~ ^[a-z0-9][a-z0-9-]{0,62}$ ]]; }
item_path()  { valid_slug "$1" || die "bad slug '$1' (lowercase letters, digits and dashes)"; echo "$ITEMS/$1.md"; }
need_item()  { local p; p="$(item_path "$1")"; [ -f "$p" ] || die "no open item '$1' (flow.sh status lists them)"; echo "$p"; }

# Header fields are "key: value" lines before the first "---" line.
get_field() { sed -n "1,/^---\$/{s/^$2: //p}" "$1" | head -1; }
set_field() {
    local file="$1" key="$2" value="$3" tmp
    tmp="$(mktemp)"
    awk -v k="$key" -v v="$value" '
        BEGIN { done = 0; inhdr = 1 }
        inhdr && /^---$/ { if (!done) print k ": " v; done = 1; inhdr = 0; print; next }
        inhdr && index($0, k ": ") == 1 { if (!done) print k ": " v; done = 1; next }
        { print }
    ' "$file" > "$tmp"
    cat "$tmp" > "$file"; rm -f "$tmp"
}
add_log() { echo "- $(now) $2" >> "$1"; }

# The lists are space-separated words on purpose, so callers pass them unquoted.
# shellcheck disable=SC2048,SC2086
in_list() { local x="$1"; shift; for y in $*; do [ "$x" = "$y" ] && return 0; done; return 1; }

next_stage() { # type stage -> following stage
    local seq prev=""; seq="$(stages_for "$1")"
    for s in $seq; do
        [ "$prev" = "$2" ] && { echo "$s"; return; }
        prev="$s"
    done
    echo "done"
}

print_item_line() {
    local f="$1" slug type stage phase next wt view skill flag=""
    slug="$(basename "$f" .md)"
    type="$(get_field "$f" type)"; stage="$(get_field "$f" stage)"
    phase="$(get_field "$f" phase)"; next="$(get_field "$f" next)"; wt="$(get_field "$f" worktree)"
    view="$(get_field "$f" plan_view)"
    skill="$(skill_for "$stage")"
    [ -n "$wt" ] && [ ! -d "$wt" ] && flag=" (worktree missing: $wt)"
    printf -- '- %s [%s] stage: %s%s  skill: %s  waits on: %s\n' \
        "$slug" "$type" "$stage" "${phase:+ (phase $phase)}" "$skill" "$(gate_for "$stage")"
    printf '    %s\n' "$(get_field "$f" title)"
    [ -n "$next" ] && printf '    next: %s\n' "$next"
    [ -n "$wt" ] && printf '    worktree: %s%s\n' "$wt" "$flag"
    [ -n "$view" ] && printf '    plan view: %s (republish after every plan change: docs/dev/plan-view.md)\n' "$view"
    return 0
}

open_items() { ls -1t "$ITEMS"/*.md 2>/dev/null || true; }

cmd_status() {
    init_dirs
    local items; items="$(open_items)"
    if [ -z "$items" ]; then
        echo "No open work items."
        return
    fi
    echo "Open work items (most recently updated first):"
    while IFS= read -r f; do print_item_line "$f"; done <<< "$items"
}

cmd_new() {
    init_dirs
    local slug="${1:-}"; shift || true
    [ -n "$slug" ] || die "usage: flow.sh new <slug> --type T --title \"...\""
    local type="" title="" stage="" cap="" next=""
    while [ $# -gt 0 ]; do
        case "$1" in
            --type) type="$2"; shift 2 ;;
            --title) title="$2"; shift 2 ;;
            --stage) stage="$2"; shift 2 ;;
            --cap) cap="$2"; shift 2 ;;
            --next) next="$2"; shift 2 ;;
            *) die "unknown option $1" ;;
        esac
    done
    in_list "$type" $TYPES || die "--type must be one of: $TYPES"
    [ -n "$title" ] || die "--title is required"
    local seq; seq="$(stages_for "$type")"
    [ -z "$stage" ] && stage="${seq%% *}"
    in_list "$stage" $seq || die "stage '$stage' isn't part of a $type: $seq"
    local p; p="$(item_path "$slug")"
    [ -f "$p" ] && die "item '$slug' already exists"
    [ -f "$DONE_DIR/$slug.md" ] && die "a closed item is already called '$slug'; pick another name"
    {
        echo "title: $title"
        echo "type: $type"
        echo "stage: $stage"
        echo "phase: "
        echo "capabilities: $cap"
        echo "plan: "
        echo "plan_view: "
        echo "worktree: "
        echo "next: $next"
        echo "created: $(now)"
        echo "updated: $(now)"
        echo "---"
    } > "$p"
    add_log "$p" "created at $stage"
    echo "Created $slug [$type] at stage $stage. Run the $(skill_for "$stage") skill."
}

cmd_set() {
    init_dirs
    local slug="${1:-}"; shift || true
    local p; p="$(need_item "$slug")"
    [ $# -gt 0 ] || die "usage: flow.sh set <slug> key=value ..."
    local type; type="$(get_field "$p" type)"
    for kv in "$@"; do
        local k="${kv%%=*}" v="${kv#*=}"
        [ "$k" = "$kv" ] && die "expected key=value, got '$kv'"
        case "$k" in
            stage)
                in_list "$v" $ALL_STAGES || die "unknown stage '$v' (stages: $ALL_STAGES)" ;;
            phase)
                [ -z "$v" ] || [[ "$v" =~ ^[0-9]+/[0-9]+$ ]] || die "phase is n/m, like 2/5" ;;
            worktree)
                [ -z "$v" ] || [[ "$v" = /* ]] || die "worktree must be an absolute path" ;;
            plan_view)
                [ -z "$v" ] || [[ "$v" =~ ^https:// ]] || die "plan_view is the Artifact's https:// link" ;;
            title|plan|capabilities|next) ;;
            *) die "unknown key '$k' (stage, phase, plan, plan_view, worktree, capabilities, next, title)" ;;
        esac
        set_field "$p" "$k" "$v"
        [ "$k" = next ] || add_log "$p" "$k = ${v:-(cleared)}"
    done
    set_field "$p" updated "$(now)"
    echo "Updated $slug: stage $(get_field "$p" stage)$( ph="$(get_field "$p" phase)"; [ -n "$ph" ] && echo " (phase $ph)")."
}

cmd_advance() {
    init_dirs
    local slug="${1:-}"; shift || true
    local p; p="$(need_item "$slug")"
    local next=""
    while [ $# -gt 0 ]; do
        case "$1" in --next) next="$2"; shift 2 ;; *) die "unknown option $1" ;; esac
    done
    local type stage phase to
    type="$(get_field "$p" type)"; stage="$(get_field "$p" stage)"; phase="$(get_field "$p" phase)"
    to="$(next_stage "$type" "$stage")"
    # Each plan phase ships on its own: after a phase is verified in production, the next phase
    # starts at build. Only after the last phase does the item move past verify.
    if [ "$stage" = verify ] && [[ "$phase" =~ ^([0-9]+)/([0-9]+)$ ]]; then
        local n="${BASH_REMATCH[1]}" m="${BASH_REMATCH[2]}"
        if [ "$n" -lt "$m" ]; then
            to="build"; set_field "$p" phase "$((n + 1))/$m"
            add_log "$p" "phase $n/$m verified; phase $((n + 1))/$m next"
        fi
    fi
    set_field "$p" stage "$to"
    set_field "$p" next "$next"
    set_field "$p" updated "$(now)"
    add_log "$p" "$stage -> $to"
    if [ "$to" = "done" ]; then
        echo "$slug reached done. Close it with: tools/flow.sh done $slug"
    else
        echo "$slug: $stage -> $to. Next skill: $(skill_for "$to") (waits on: $(gate_for "$to"))."
    fi
}

cmd_back() {
    init_dirs
    local slug="${1:-}" to="${2:-}"; shift 2 || die "usage: flow.sh back <slug> <stage> --reason \"...\""
    local p; p="$(need_item "$slug")"
    local reason=""
    while [ $# -gt 0 ]; do
        case "$1" in --reason) reason="$2"; shift 2 ;; *) die "unknown option $1" ;; esac
    done
    [ -n "$reason" ] || die "--reason is required: say what sent the work back"
    in_list "$to" $ALL_STAGES || die "unknown stage '$to'"
    local from; from="$(get_field "$p" stage)"
    # A bug or change whose fix needs a product decision goes to the interview like a feature does.
    set_field "$p" stage "$to"
    set_field "$p" updated "$(now)"
    add_log "$p" "back: $from -> $to ($reason)"
    echo "$slug sent back: $from -> $to. Next skill: $(skill_for "$to"). After it, climb forward one layer at a time."
}

cmd_log() {
    init_dirs
    local p; p="$(need_item "${1:-}")"
    [ -n "${2:-}" ] || die "usage: flow.sh log <slug> \"message\""
    add_log "$p" "$2"; set_field "$p" updated "$(now)"
}

cmd_show() { init_dirs; cat "$(need_item "${1:-}")"; }

cmd_done() {
    init_dirs
    local slug="${1:-}"; local p; p="$(need_item "$slug")"
    add_log "$p" "closed"
    set_field "$p" stage "done"
    mv "$p" "$DONE_DIR/$slug.md"
    echo "Closed $slug."
}

cmd_current() {
    init_dirs
    local here; here="$(repo_root)"
    local match="" count=0
    while IFS= read -r f; do
        [ -n "$f" ] || continue
        count=$((count + 1))
        [ "$(get_field "$f" worktree)" = "$here" ] && match="$f"
    done <<< "$(open_items)"
    if [ -z "$match" ] && [ "$count" -eq 1 ]; then match="$(open_items)"; fi
    if [ "${1:-}" = --oneline ]; then
        if [ -n "$match" ]; then
            local ph; ph="$(get_field "$match" phase)"
            printf '%s: %s%s\n' "$(basename "$match" .md)" "$(get_field "$match" stage)" "${ph:+ $ph}"
        elif [ "$count" -gt 0 ]; then
            printf '%d open items\n' "$count"
        fi
        return 0
    fi
    [ -n "$match" ] && print_item_line "$match" || echo "No item is tied to this worktree."
}

# Is this checkout the template itself (being maintained), or a project made from it that has not
# been set up yet? A project made with GitHub's "Use this template" gets a new repository name, so
# the template's own name in the origin URL or the folder name means maintenance mode.
template_state() {
    local root; root="$(primary_root)"
    [ -f "$root/TEMPLATE.md" ] || { echo "project"; return; }
    local origin; origin="$(git -C "$root" remote get-url origin 2>/dev/null || true)"
    if [[ "$origin" == *"/ai-project-template"* ]] || [[ "$(basename "$root")" == *project-template ]]; then
        echo "template"
    else
        echo "uninitialized"
    fi
}

cmd_hook() {
    init_dirs
    case "$(template_state)" in
        template)
            echo "## Flow"
            echo "This checkout is the project template itself. TEMPLATE.md explains how it is built; the flow is not used here."
            return ;;
        uninitialized)
            echo "## Flow"
            echo "This repository was created from the project template and hasn't been set up yet."
            echo "Before anything else, load and follow the project-setup skill: it asks the stakeholder for the project's name and optional components, runs tools/init.sh, and then starts product discovery."
            echo "Do this even if the stakeholder's first message is about something else; say in one line why setup comes first."
            return ;;
    esac
    echo "## Flow (from tools/flow.sh; CLAUDE.md \"The Flow\" says how to use it)"
    cmd_status
    echo
    echo "For each request: continue the matching item at its stage by loading that stage's skill, or classify new work and create an item. Tell the stakeholder in one line where the work is and what comes next. Update the item whenever a stage's exit criteria are met."
    local wts; wts="$(git worktree list --porcelain 2>/dev/null | sed -n 's/^worktree //p' | tail -n +2)"
    if [ -n "$wts" ]; then
        echo
        echo "Feature worktrees: $(echo "$wts" | tr '\n' ' ')"
    fi
}

cmd_stages() {
    if [ -n "${1:-}" ]; then
        stages_for "$1" || die "unknown type '$1' (types: $TYPES)"
        return
    fi
    for t in $TYPES; do
        printf '%-12s' "$t"
        for s in $(stages_for "$t"); do printf ' %s(%s)' "$s" "$(skill_for "$s")"; done
        echo
    done
}

cmd="${1:-status}"; shift || true
case "$cmd" in
    status)  cmd_status ;;
    new)     cmd_new "$@" ;;
    set)     cmd_set "$@" ;;
    advance) cmd_advance "$@" ;;
    back)    cmd_back "$@" ;;
    log)     cmd_log "$@" ;;
    show)    cmd_show "$@" ;;
    done)    cmd_done "$@" ;;
    current) cmd_current "$@" ;;
    hook)    cmd_hook ;;
    stages)  cmd_stages "$@" ;;
    -h|--help|help) sed -n '2,/^set -euo/{/^set -euo/d;s/^# \{0,1\}//;p}' "$0" ;;
    *) die "unknown command '$cmd' (flow.sh help)" ;;
esac
