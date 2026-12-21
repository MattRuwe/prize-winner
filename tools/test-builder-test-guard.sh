#!/usr/bin/env bash
#
# Tests for tools/builder-test-guard.py, the builder agent's PreToolUse hook (PR-TEST-15). Feeds it
# the JSON Claude Code sends and checks what it refuses (exit 2) and allows (exit 0).
#
# Usage:
#   ./tools/test-builder-test-guard.sh

set -uo pipefail

GUARD="$(dirname "${BASH_SOURCE[0]}")/builder-test-guard.py"
PASS=0; FAIL=0

decide() {   # decide <command>: "allow" or "refuse"
    python3 -c 'import json,sys; print(json.dumps({"tool_name": "Bash", "tool_input": {"command": sys.argv[1]}}))' "$1" \
        | python3 "$GUARD" 2>/dev/null
    case $? in 0) echo allow ;; 2) echo refuse ;; *) echo "error $?" ;; esac
}
check() {   # check <expected> <command>
    local got; got="$(decide "$2")"
    if [ "$got" = "$1" ]; then PASS=$((PASS + 1)); echo "  ok    $1: $2"
    else FAIL=$((FAIL + 1)); echo "  FAIL  expected $1, got $got: $2"; fi
}

WT="cd /home/dev/app-x &&"
echo "targeted runs are allowed"
check allow  "$WT ./tools/worktree.sh verify --unit \"ClassName~InvoiceServiceTests\""
check allow  "$WT ./tools/worktree.sh verify --unit \"ClassName~A|ClassName~B\" --integration \"ClassName~InvoiceSqlTests\""
check allow  "$WT ./tools/worktree.sh verify --no-unit --integration \"ClassName~InvoiceSqlTests\""
check allow  "$WT dotnet test tests/TemplateApp.Tests --no-build --filter \"ClassName~InvoiceServiceTests\""
check allow  "$WT dotnet test tests/TemplateApp.Tests --filter:ClassName~X"
check allow  "$WT dotnet build TemplateApp.CI.slnf"
check allow  "$WT ./tools/worktree.sh up && git status"
check allow  "grep -n 'worktree.sh verify' docs/principles/testing.md"
check allow  "echo run dotnet test later"
check allow  "git commit -m 'worktree.sh verify ran'"

echo "full and E2E runs are refused"
check refuse "$WT ./tools/worktree.sh verify"
check refuse "$WT ./tools/worktree.sh verify --integration \"ClassName~InvoiceSqlTests\""
check refuse "$WT ./tools/worktree.sh verify --unit \"ClassName~X\" --e2e \"ClassName~InvoiceTests\""
check refuse "$WT ./tools/worktree.sh verify --no-unit --e2e \"ClassName~InvoiceTests\""
check refuse "$WT ./tools/worktree.sh verify --e2e-all"
check refuse "$WT tools/worktree.sh verify 2>&1 | tail -20"
check refuse "$WT dotnet test"
check refuse "$WT dotnet test tests/TemplateApp.Tests --no-build"
check refuse "$WT dotnet test tests/TemplateApp.E2ETests --filter \"ClassName~InvoiceTests\""
check refuse "$WT E2E_BASE_URL=http://localhost:6180 dotnet test --filter X; dotnet test"
check refuse "$WT setsid nohup ./tools/e2e-shard.py -n 6 > /tmp/e2e.log 2>&1 < /dev/null & disown"
check refuse "$WT python3 tools/e2e-shard.py -n 2"
check refuse "$WT timeout 600 dotnet test"
check refuse "$WT bash ./tools/worktree.sh verify"

echo "input it can't read is allowed"
got="$(echo 'not json' | python3 "$GUARD" 2>/dev/null; echo $?)"
if [ "$got" = 0 ]; then PASS=$((PASS + 1)); echo "  ok    allow: bad JSON"; else FAIL=$((FAIL + 1)); echo "  FAIL  bad JSON: $got"; fi

echo ""
echo "$PASS passed, $FAIL failed"
[ "$FAIL" -eq 0 ]
