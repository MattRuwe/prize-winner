#!/usr/bin/env bash
# Variables set here are read by the sourced scripts, which shellcheck cannot follow.
# shellcheck disable=SC2034,SC1091
#
# Tests for the az wrappers in tools/env/lib.sh, against a fake `az` on PATH that records every call.
# Nothing here reaches Azure.
#
# Run: tools/env/tests/run.sh (or this file alone).

set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ENV_DIR="$(cd "$HERE/.." && pwd)"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

# The fake: one line per call, arguments separated by "|", and output with the \r the Windows az adds.
mkdir -p "$WORK/bin"
cat > "$WORK/bin/az" <<'FAKE'
#!/usr/bin/env bash
(IFS='|'; echo "$*") >> "$FAKE_AZ_LOG"
printf '%s\r\n' "${FAKE_AZ_OUT:-out}"
exit "${FAKE_AZ_EXIT:-0}"
FAKE
chmod +x "$WORK/bin/az"
export PATH="$WORK/bin:$PATH"
export FAKE_AZ_LOG="$WORK/calls"

PASS=0
FAIL=0
check() { # check <name> <expected> <actual>
    if [[ "$2" == "$3" ]]; then
        PASS=$((PASS + 1)); echo "ok   $1"
    else
        FAIL=$((FAIL + 1)); echo "FAIL $1"; echo "     expected: $2"; echo "     actual:   $3"
    fi
}

NONPROD="11111111-1111-1111-1111-111111111111"
PROD="22222222-2222-2222-2222-222222222222"
# run <wrapper and args...>: in a subshell (die exits), with the subscriptions set. Sets OUT, STATUS, CALLS.
run() {
    : > "$FAKE_AZ_LOG"
    set +e
    OUT="$(AZURE_NAME_PREFIX=app; source "$ENV_DIR/config.sh"; NONPROD_SUBSCRIPTION_ID="$NONPROD"; PROD_SUBSCRIPTION_ID="$PROD"
           source "$ENV_DIR/lib.sh"; "$@" 2>&1)"
    STATUS=$?
    set -e
    CALLS="$(cat "$FAKE_AZ_LOG")"
}

# ----- az_: the non-production subscription, always -----

run az_ group list --query x
check "az_ adds the non-production subscription" "group|list|--query|x|--subscription|$NONPROD" "$CALLS"
check "az_ strips the Windows az's carriage return" "out" "$OUT"

run az_ account set --subscription "$PROD"
check "az_ refuses account set" "1" "$STATUS"
check "and never runs it" "" "$CALLS"

run az_ group list --subscription "$PROD"
check "az_ refuses a --subscription argument" "1" "$STATUS"
run az_ group list --subscription="$PROD"
check "az_ refuses --subscription=..." "1" "$STATUS"
check "and never runs it" "" "$CALLS"

run az_ ad group list --display-name x
check "az_ ad takes no --subscription (Graph has none)" "ad|group|list|--display-name|x" "$CALLS"

FAKE_AZ_EXIT=3 run az_ group show --name x
check "az_ keeps az's exit status" "3" "$STATUS"

# ----- az_prod_read: production, its short list only -----

run az_prod_read sql server list --resource-group app-prod
check "az_prod_read runs a listed read in production" "sql|server|list|--resource-group|app-prod|--subscription|$PROD" "$CALLS"
run az_prod_read acr list --resource-group app-prod
check "az_prod_read lists production's registry" "0" "$STATUS"
for bad in "sql server delete --name x" "sql db export --name x" "group delete --name x" "containerapp update --name x" "keyvault secret show --name x"; do
    # shellcheck disable=SC2086
    run az_prod_read $bad
    check "az_prod_read refuses '$bad'" "1:" "$STATUS:$CALLS"
done

# ----- with no subscription configured, nothing runs -----

: > "$FAKE_AZ_LOG"
set +e
OUT="$(AZURE_NAME_PREFIX=app; source "$ENV_DIR/config.sh"; source "$ENV_DIR/lib.sh"; az_ group list 2>&1)"; STATUS=$?
set -e
check "az_ refuses to run without NONPROD_SUBSCRIPTION_ID" "1:" "$STATUS:$(cat "$FAKE_AZ_LOG")"

# ----- generate_password -----

ok_count=0
for _ in $(seq 1 200); do
    p="$(source "$ENV_DIR/lib.sh"; generate_password 20)"
    [[ ${#p} -eq 21 && "$p" =~ [A-Z] && "$p" =~ [a-z] && "$p" =~ [0-9] && "$p" == *! ]] && ok_count=$((ok_count + 1))
done
check "200 passwords: 21 characters, upper, lower, digit and a symbol" "200" "$ok_count"

echo
echo "$PASS passed, $FAIL failed"
[[ $FAIL -eq 0 ]]
