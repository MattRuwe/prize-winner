#!/usr/bin/env bash
#
# Tests for tools/require-current-commit.sh, against a throwaway git repo. Never test that script
# by re-running an old production deploy: if the check were broken, that would roll production
# back. Run by deploy-prod.yml's build job, and by hand: ./tools/test-require-current-commit.sh

set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SCRIPT="$HERE/require-current-commit.sh"
REAL_WORKFLOW="$HERE/../.github/workflows/deploy-prod.yml"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

PASS=0
FAIL=0
# Never read the real production version from a test. "none" isn't a SHA, so the script takes its
# can't-read path; the cases about production's version set their own.
export REQUIRE_COMMIT_SERVED_SHA=none
expect() { # expect <pass|refuse> <name> <sha> [extra args...]; env vars come from the caller
    local want="$1" name="$2" sha="$3"; shift 3
    local got
    if (cd "$WORK/repo" && GITHUB_SHA="$sha" REQUIRE_COMMIT_SKIP_FETCH=1 REQUIRE_COMMIT_MAIN_REF=main \
            "$SCRIPT" "$WORK/repo/workflow.yml" "$@" >"$WORK/out" 2>&1); then got=pass; else got=refuse; fi
    if [ "$got" = "$want" ]; then
        PASS=$((PASS + 1)); echo "ok   $name"
    else
        FAIL=$((FAIL + 1)); echo "FAIL $name: wanted $want, got $got"; sed 's/^/     /' "$WORK/out"
    fi
}

mkdir -p "$WORK/repo"
cd "$WORK/repo"
git init --quiet --initial-branch=main
git config user.email test@example.invalid
git config user.name test
# The same shape as deploy-prod.yml's trigger, comments between entries included.
cat > workflow.yml <<'YAML'
name: Deploy

on:
  push:
    branches:
      - main
    paths:
      - 'src/**'
      # a comment between entries
      - 'tests/**'
      - 'TemplateApp.slnx'
  workflow_dispatch:

jobs:
  deploy:
    runs-on: ubuntu-latest
YAML
commit() { mkdir -p "$(dirname "$1")"; echo "$RANDOM" >> "$1"; git add -A; git commit --quiet -m "$2"; git rev-parse HEAD; }

C1="$(commit src/a.txt 'code one')"
_C2="$(commit docs/notes.md 'docs only')"
expect pass   "an older commit with only a docs commit after it"       "$C1"
C3="$(commit src/b.txt 'code two')"
expect refuse "an older commit with a later deploying commit after it" "$C1"
expect pass   "main's tip"                                             "$C3"
C4="$(commit tests/t.txt 'test only')"
expect refuse "an older commit with a later tests-only commit after it" "$C3"
git checkout --quiet -b side "$C1"
SIDE="$(commit src/side.txt 'not on main')"
git checkout --quiet main
expect refuse "a commit that isn't on main"                            "$SIDE"

REQUIRE_COMMIT_SERVED_SHA="$C1" expect pass   "production serves an older commit"        "$C4"
REQUIRE_COMMIT_SERVED_SHA="$C4" expect pass   "production serves this same commit"       "$C4"
C5="$(commit docs/more.md 'docs again')"
REQUIRE_COMMIT_SERVED_SHA="$C5" expect refuse "production serves a later commit"         "$C4"
REQUIRE_COMMIT_SERVED_SHA="unknown" expect pass "production's version is unreadable"     "$C4"
REQUIRE_COMMIT_SERVED_SHA="$SIDE" expect pass  "production serves a commit not on main"  "$C4"
export REQUIRE_COMMIT_SERVED_SHA="$C4"

expect pass   "--tip on main's tip"                                    "$C5" --tip
expect refuse "--tip on an older commit"                               "$C4" --tip

# The real workflow's paths must parse: a list this script can't read would refuse every deploy.
mapfile -t REAL < <("$SCRIPT" "$REAL_WORKFLOW" --print-paths)
for want in 'src/**' 'tests/**' '.github/workflows/deploy-prod.yml' 'tools/require-current-commit.sh'; do
    if printf '%s\n' "${REAL[@]}" | grep -qxF "$want"; then
        PASS=$((PASS + 1)); echo "ok   deploy-prod.yml's paths include $want"
    else
        FAIL=$((FAIL + 1)); echo "FAIL deploy-prod.yml's paths don't include $want (read: ${REAL[*]})"
    fi
done

echo "$PASS passed, $FAIL failed"
[ "$FAIL" -eq 0 ]
