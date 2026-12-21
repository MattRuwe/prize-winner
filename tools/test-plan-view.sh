#!/usr/bin/env bash
#
# Tests for tools/plan-view.py and the plan_view field in tools/flow.sh. Self-contained: it builds a
# throwaway repo in a temp directory, copies both scripts into it, and never touches this
# repository's flow items.
#
# Usage:
#   ./tools/test-plan-view.sh

set -uo pipefail

TOOLS="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
TMP="$(mktemp -d "${TMPDIR:-/tmp}/templateapp-plan-view-test-XXXXXX")"
trap 'rm -rf "$TMP"' EXIT

PASS=0; FAIL=0
check() {   # check <description> <expected> <actual>
    if [ "$2" = "$3" ]; then PASS=$((PASS + 1)); echo "  ok    $1"
    else FAIL=$((FAIL + 1)); echo "  FAIL  $1"; echo "        expected: $2"; echo "        actual:   $3"; fi
}

REPO="$TMP/repo"
mkdir -p "$REPO/tools" "$REPO/docs/plans"
cp "$TOOLS/flow.sh" "$TOOLS/plan-view.py" "$REPO/tools/"
cd "$REPO" || exit 2
git init -q -b main && git config user.email t@example.com && git config user.name Test

cat > docs/plans/demo-implementation.md <<'EOF'
# Implementation Plan — CAP-09 Demo

> **Status: In progress**

<!-- TEMPLATE: a note with a checkbox that must not count:
- [ ] not real
-->

## Before any code

- [x] Ask the vendor for a key

## Phases

### Phase 1 — Data

- [x] Add the `Widget` table
- [x] Migration

### Phase 2 — Screens

- [x] The list page
- [ ] The edit page, which mentions </script> and <!-- in its text
- [ ] E2E for the edit page

```text
- [ ] inside a code fence, must not count
```

### Phase 3 — Reports

- [ ] The report

## Risks

None.
EOF
git add -A && git commit -qm plan

echo "flow.sh plan_view"
tools/flow.sh new demo --type feature --title "CAP-09 Demo" >/dev/null
tools/flow.sh set demo plan=docs/plans/demo-implementation.md phase=2/3 stage=build >/dev/null
tools/flow.sh set demo plan_view=not-a-link >/dev/null 2>&1
check "refuses a plan_view that isn't a link" 1 $?
tools/flow.sh set demo plan_view=https://claude.ai/code/artifact/abc >/dev/null
check "status shows the plan view link" 1 "$(tools/flow.sh status | grep -c 'plan view: https://claude.ai/code/artifact/abc')"
tools/flow.sh set demo plan_view= >/dev/null
check "plan_view clears" 0 "$(tools/flow.sh status | grep -c 'plan view:')"
tools/flow.sh set demo plan_view=https://claude.ai/code/artifact/abc >/dev/null

echo "plan-view.py from the item"
out="$(tools/plan-view.py demo --out "$TMP/view.html")"
check "counts the plan's checklist, not comments or code" "CAP-09 Demo: 4 of 7 checklist items done" "$(echo "$out" | sed -n 2p)"
check "groups by section, then by phase" "Before any code: 1/1|Phase 1 — Data: 2/2|Phase 2 — Screens: 1/3  <- current|Phase 3 — Reports: 0/1" \
    "$(echo "$out" | tail -n +3 | sed 's/^  //' | paste -sd'|')"
check "titles the page for the plan" 1 "$(grep -c '^<title>CAP-09 Demo plan</title>$' "$TMP/view.html")"
check "the plan's own </script> can't end the data block" 4 "$(grep -o '</script>' "$TMP/view.html" | wc -l | tr -d ' ')"

data() { python3 -c '
import json, re, sys
page = open(sys.argv[1], encoding="utf-8").read()
d = json.loads(re.search(r"<script type=\"application/json\" id=\"plan-data\">(.*?)</script>", page, re.S).group(1))
print(eval(sys.argv[2], {"d": d}))' "$TMP/view.html" "$1"; }
check "carries the stage and phase" "build 2/3" "$(data 'd["stage"] + " " + d["phase"]')"
check "the current group is the item's phase" "Phase 2 — Screens" "$(data '[g["name"] for g in d["groups"] if g["anchor"] == d["current"]][0]')"
check "anchors each group's heading" 4 "$(data 'sum(d["markdown"].count("<a id=\"" + g["anchor"] + "\">") for g in d["groups"])')"
check "drops HTML comments" False "$(data '"not real" in d["markdown"]')"
check "shows recent activity, newest first" True "$(data '"plan_view" in d["activity"][0]')"

echo "plan-view.py reads the plan in the item's worktree"
git worktree add -q -b demo-p2 "$TMP/wt" main
sed -i 's/- \[ \] The edit page/- [x] The edit page/' "$TMP/wt/docs/plans/demo-implementation.md"
tools/flow.sh set demo worktree="$TMP/wt" >/dev/null
out="$(tools/plan-view.py demo --out "$TMP/view.html")"
check "counts the worktree's ticks" "CAP-09 Demo: 5 of 7 checklist items done" "$(echo "$out" | sed -n 2p)"
check "flags uncommitted edits" True "$(data 'd["uncommitted"]')"

echo "plan-view.py --plan"
out="$(tools/plan-view.py --plan docs/plans/demo-implementation.md --out "$TMP/plain.html")"
check "renders a plan with no item" "CAP-09 Demo: 4 of 7 checklist items done" "$(echo "$out" | sed -n 2p)"
tools/plan-view.py nosuch --out "$TMP/x.html" >/dev/null 2>&1
check "refuses an unknown item" 1 $?

echo
echo "$PASS passed, $FAIL failed"
[ "$FAIL" -eq 0 ]
