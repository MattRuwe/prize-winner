#!/usr/bin/env bash
# Variables set here are read by the sourced scripts, which shellcheck cannot follow.
# shellcheck disable=SC2034,SC1091
#
# Tests for tools/env.sh's own decisions, against a fake `az` and `gh` on PATH: names, what expire
# takes down, and the parameters a deployment hands infra/main.bicep (checked against the compiled
# template, with and without the Functions app). Nothing here reaches Azure or GitHub.
#
# Run: tools/env/tests/run.sh (or this file alone).

set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
TOOLS="$(cd "$HERE/../.." && pwd)"
ROOT="$(cd "$TOOLS/.." && pwd)"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

PASS=0
FAIL=0
check() { # check <name> <expected> <actual>
    if [[ "$2" == "$3" ]]; then
        PASS=$((PASS + 1)); echo "ok   $1"
    else
        FAIL=$((FAIL + 1)); echo "FAIL $1"; echo "     expected: $2"; echo "     actual:   $3"
    fi
}

# The template's parameter names, compiled with the real az before the fake goes on PATH. Skipped
# (with a note) where there is no az bicep.
TEMPLATE_PARAMS=""
if az bicep build --file "$(if [[ "$(command -v az)" == /mnt/* ]]; then wslpath -w "$ROOT/infra/main.bicep"; else echo "$ROOT/infra/main.bicep"; fi)" --stdout > "$WORK/main.json" 2>/dev/null; then
    TEMPLATE_PARAMS="$(jq -r '.parameters | keys[]' "$WORK/main.json" | sort)"
fi

# Fakes. az answers by command; gh answers PR states from FAKE_PR_STATES ("12=OPEN 13=MERGED").
mkdir -p "$WORK/bin"
cat > "$WORK/bin/az" <<'FAKE'
#!/usr/bin/env bash
(IFS='|'; echo "$*") >> "$FAKE_AZ_LOG"
case "$1 $2" in
    "group list") cat "$FAKE_GROUPS" ;;
    "account show") echo "user" ;;
    *) echo "{}" ;;
esac
FAKE
cat > "$WORK/bin/gh" <<'FAKE'
#!/usr/bin/env bash
# gh pr view <n> --json state --jq .state
for pair in $FAKE_PR_STATES; do
    [[ "${pair%%=*}" == "$3" ]] && { echo "${pair#*=}"; exit 0; }
done
exit 1
FAKE
chmod +x "$WORK/bin/az" "$WORK/bin/gh"
export PATH="$WORK/bin:$PATH"
export FAKE_AZ_LOG="$WORK/calls" FAKE_GROUPS="$WORK/groups.json"
echo '[]' > "$FAKE_GROUPS"

# The script under test, sourced for its functions, with a subscription set.
load() {
    # shellcheck source=/dev/null
    source "$TOOLS/env.sh"
    NONPROD_SUBSCRIPTION_ID="11111111-1111-1111-1111-111111111111"
    set +e
}
# outcome <command...>: "ok" or "refused", in a subshell (die exits)
outcome() { if ( load; "$@" ) > /dev/null 2>&1; then echo ok; else echo refused; fi; }

echo "Names"
check "a short lowercase name is fine"          ok      "$(outcome validate_name try1)"
check "an uppercase name is refused"            refused "$(outcome validate_name Try1)"
check "a name starting with a digit is refused" refused "$(outcome validate_name 1try)"
check "a two-letter name is refused"            refused "$(outcome validate_name ab)"
check "an 11-letter name is refused"            refused "$(outcome validate_name abcdefghijk)"
check "a reserved name is refused"              refused "$(outcome validate_name prod)"

echo "What expire takes down"
TODAY="$(date -u +%F)"; YESTERDAY="$(date -u -d '-1 day' +%F)"; TOMORROW="$(date -u -d '+1 day' +%F)"
cat > "$FAKE_GROUPS" <<EOF
[ {"env-name": "old",    "expires": "$YESTERDAY"},
  {"env-name": "today",  "expires": "$TODAY"},
  {"env-name": "fresh",  "expires": "$TOMORROW"},
  {"env-name": "merged", "expires": "$TOMORROW", "pr": "13"},
  {"env-name": "open",   "expires": "$TOMORROW", "pr": "12"},
  {"env-name": "lookup", "expires": "$TOMORROW", "pr": "99"} ]
EOF
export FAKE_PR_STATES="12=OPEN 13=MERGED"
CANDIDATES="$( load; expire_candidates | cut -f1 | paste -sd ' ' )"
check "past its date and merged PRs go; today, fresh, open and an unreadable PR stay" "old merged" "$CANDIDATES"

echo "Deployment parameters"
TAGS='{"ephemeral-env":"true","env-name":"try1","data-mode":"seed","expires":"2026-12-01","sql-admin-group":"g","maintainer":"m","admin-email":"admin@try1.invalid"}'
params_for() {   # params_for <apps true|false> <has functions true|false> -> the parameter names, sorted
    ( load; HAS_FUNCTIONS="$2"; deploy_infra try1 "$TAGS" "$1" "reg/web:sha" "reg/func:sha" > /dev/null
      jq -r '.parameters | keys[]' "$PRIVATE_DIR/parameters-$1.json" | sort )
}
WITH="$(params_for true true)"
WITHOUT="$(params_for true false)"
check "with Functions, its app name and image are passed" "yes" "$(grep -qx functionsImage <<< "$WITH" && grep -qx functionsAppName <<< "$WITH" && echo yes)"
check "without Functions, neither is (main.bicep has no such parameters then)" "" "$(grep -E '^functions' <<< "$WITHOUT" || true)"
VALUES="$( load; HAS_FUNCTIONS=false; deploy_infra try1 "$TAGS" false > /dev/null; cat "$PRIVATE_DIR/parameters-false.json" )"
check "environmentKind is ephemeral"                    ephemeral "$(jq -r .parameters.environmentKind.value <<< "$VALUES")"
check "the name prefix is <project prefix>-<name>"      "$( source "$TOOLS/project.conf"; echo "$AZURE_NAME_PREFIX-try1")" "$(jq -r .parameters.namePrefix.value <<< "$VALUES")"
check "the web app runs as Staging"                     Staging "$(jq -r '.parameters.webExtraSettings.value[] | select(.name=="ASPNETCORE_ENVIRONMENT") | .value' <<< "$VALUES")"
check "the first pass deploys no apps"                  false "$(jq -r .parameters.deployApps.value <<< "$VALUES")"
check "the first pass passes no image"                  "" "$(jq -r '.parameters.webImage.value // ""' <<< "$VALUES")"

if [[ -n "$TEMPLATE_PARAMS" ]]; then
    UNKNOWN="$(comm -23 <(echo "$WITH") <(echo "$TEMPLATE_PARAMS"))"
    check "every parameter passed exists in the compiled infra/main.bicep" "" "$UNKNOWN"
else
    echo "skip: no 'az bicep' here, so the parameters weren't checked against the template"
fi

echo "Identity password hashes"
HASH="$(printf 'Secret123!' | python3 -I "$TOOLS/env/identity-hash.py")"
check "the hash is format v3: marker, HMAC-SHA512, 100,000 iterations, 16-byte salt, 61 bytes" "01 00000002 000186a0 00000010 61" \
    "$(base64 -d <<< "$HASH" | od -An -tx1 -v | tr -d ' \n' | sed -E 's/^(..)(........)(........)(........).*/\1 \2 \3 \4/') $(base64 -d <<< "$HASH" | wc -c)"

echo
echo "$PASS passed, $FAIL failed"
[[ $FAIL -eq 0 ]]
