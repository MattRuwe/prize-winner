#!/usr/bin/env bash
#
# Refuse to deploy anything but the newest deployable commit on main.
#
# Why: a branch pushed to origin can run its own workflows with GITHUB_TOKEN, and with
# `actions: write` it can drive main's workflows: dispatch them, re-run old runs (a re-run keeps
# its original commit), and delete runs. A re-run of an old deploy-prod.yml run would roll
# production back to a build from weeks ago on top of a newer schema, and verify-revision.sh and
# the smoke test would pass it, because they check the run's own SHA. What a branch can't change
# is main's history (a ruleset protects main), so this check rests on that and never on run
# history. Run-history checks don't work: "the newest run" can be faked by deleting the newer runs.
# Protect main with a ruleset (no force push, no deletion); tools/azure-bootstrap.sh sets one.
#
# Usage, as a workflow's first step after a full-history checkout (fetch-depth: 0):
#   tools/require-current-commit.sh <workflow-file>          deploy-prod.yml
#   tools/require-current-commit.sh <workflow-file> --tip    deploy-mobile.yml
#   tools/require-current-commit.sh <workflow-file> --print-paths   what it reads as the paths
#
# Default mode refuses unless
#   (a) $GITHUB_SHA is on main, and
#   (b) no commit on main after it touches the workflow's own `on.push.paths`,
# and also refuses when production's /health/version names a commit later on main than this one:
# a deploy never goes backward. Docs-only ships don't touch the paths, so they don't block the
# deploy they land after, and `gh run rerun --failed` on the latest deploy still works.
#
# --tip refuses unless $GITHUB_SHA is main's tip. For workflows that only ever run by deliberate
# dispatch, where any older commit is stale.
#
# The production read never refuses on its own: production sleeps at night (a cold read took 32 s
# on 2026-11-01), and refusing because it's down would block the deploy that fixes it.
#
# Settings (tests override them): REQUIRE_COMMIT_MAIN_REF (default origin/main),
# REQUIRE_COMMIT_VERSION_URL (default PRODUCTION_URL from tools/project.conf + /health/version; with
# neither set, the production read is skipped with a warning), REQUIRE_COMMIT_SERVED_SHA (skip the
# read and use this), REQUIRE_COMMIT_SKIP_FETCH=1.

set -euo pipefail

WORKFLOW="${1:?workflow file required}"
MODE="${2:-}"

# The workflow's own push paths, read from the checked-out file so a copy here can't drift.
read_paths() {
    awk '
        /^on:/                       { on = 1; next }
        on && /^  push:/             { push = 1; next }
        push && /^    paths:/        { inpaths = 1; next }
        inpaths && /^[[:space:]]*#/  { next }
        inpaths && /^[[:space:]]*$/  { next }
        inpaths && /^      - /       { sub(/^      - /, ""); sub(/[[:space:]]+#.*$/, ""); gsub(/["\047]/, ""); print; next }
        inpaths                      { exit }
    ' "$WORKFLOW"
}

if [ "$MODE" = "--print-paths" ]; then
    read_paths
    exit 0
fi

SHA="${GITHUB_SHA:?GITHUB_SHA is not set}"
MAIN_REF="${REQUIRE_COMMIT_MAIN_REF:-origin/main}"
CONF="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/project.conf"
PRODUCTION_URL=""
# shellcheck source=tools/project.conf
[ -f "$CONF" ] && . "$CONF"
VERSION_URL="${REQUIRE_COMMIT_VERSION_URL:-${PRODUCTION_URL:+${PRODUCTION_URL%/}/health/version}}"

refuse() {
    echo "::error::Refusing to deploy $SHA: $*"
    echo "If this is wrong, deploy main's tip with: gh workflow run $(basename "$WORKFLOW") --ref main"
    exit 1
}

if [ "${REQUIRE_COMMIT_SKIP_FETCH:-}" != "1" ]; then
    git fetch --quiet --no-tags origin main
fi
MAIN="$(git rev-parse "$MAIN_REF")"

if [ "$MODE" = "--tip" ]; then
    [ "$SHA" = "$MAIN" ] || refuse "it isn't main's tip ($MAIN)."
    echo "Deploying main's tip $SHA."
    exit 0
fi

git merge-base --is-ancestor "$SHA" "$MAIN" 2>/dev/null || refuse "it isn't on main."

# Each path becomes a :(glob) pathspec, which matches the way GitHub's `paths` filter does.
mapfile -t PATHS < <(read_paths)
[ "${#PATHS[@]}" -gt 0 ] || refuse "found no on.push.paths in $WORKFLOW, so it can't tell what deploys."

PATHSPECS=()
for p in "${PATHS[@]}"; do PATHSPECS+=(":(glob)$p"); done

LATER="$(git log --format='%h %s' "$SHA..$MAIN" -- "${PATHSPECS[@]}")"
[ -z "$LATER" ] || refuse "main has later commits that deploy:
$LATER"

# Never go backward. Unreadable or unknown versions are a warning, never a refusal.
SERVED="${REQUIRE_COMMIT_SERVED_SHA:-}"
if [ -z "$SERVED" ] && [ -n "$VERSION_URL" ]; then
    for attempt in 1 2 3 4 5 6; do
        SERVED="$(curl -s --max-time 40 "$VERSION_URL" | jq -r '.sha // empty' 2>/dev/null || true)"
        [ -n "$SERVED" ] && break
        [ "$attempt" -eq 6 ] || sleep 10
    done
fi
if [[ ! "$SERVED" =~ ^[0-9a-f]{40}$ ]]; then
    echo "::warning::Couldn't read the served build from ${VERSION_URL:-production (no PRODUCTION_URL in tools/project.conf)}; deciding on main's history alone."
elif ! git cat-file -e "$SERVED^{commit}" 2>/dev/null || ! git merge-base --is-ancestor "$SERVED" "$MAIN" 2>/dev/null; then
    echo "::warning::Production serves $SERVED, which isn't on main; deciding on main's history alone."
elif [ "$SERVED" != "$SHA" ] && git merge-base --is-ancestor "$SHA" "$SERVED"; then
    refuse "production already serves $SERVED, a later commit on main."
fi

echo "Deploying $SHA: on main, nothing later on main deploys, and production isn't ahead of it."
