#!/usr/bin/env bash
#
# Nothing in tools/env* calls `az` directly, runs `az account set`, or replaces a group's tags with
# `group update --tags` (that drops the ephemeral-env tag, and down, expire and the cap stop seeing
# the environment). Every `az` call goes through az_ or az_prod_read in tools/env/lib.sh, whose one
# `command az` is the only exception.
#
# Run: tools/env/tests/run.sh (or this file alone).

set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
TOOLS="$(cd "$HERE/../.." && pwd)"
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

# Prints "file:line: rule" for every violation in the given files.
#
# Comments are dropped, and so are message lines (say, warn, die, ok, step, echo, printf), which
# may quote a command for the maintainer to run by hand. What's left is matched for `az` in
# command position: the start of a line, or after ; & | ( { ` $(, past any if, then, do, else,
# while, until, ! and a `command` or `exec` prefix.
scan() {
    local file n line code
    for file in "$@"; do
        n=0
        while IFS= read -r line || [[ -n "$line" ]]; do
            n=$((n + 1))
            code="$(sed -E 's/(^|[[:space:]])#.*$//' <<< "$line")"
            [[ "$code" =~ ^[[:space:]]*(say|warn|die|ok|step|echo|printf)([[:space:]]|$) ]] && continue
            if [[ "$code" =~ (^|[\;\&\|\(\{\`]|\$\()[[:space:]]*((if|elif|then|do|else|while|until|!)[[:space:]]+)*((command|exec)[[:space:]]+)?az([[:space:]]|$) ]]; then
                # The one allowed call: _az in lib.sh.
                if [[ "$(basename "$file")" != "lib.sh" || ! "$code" =~ ^[[:space:]]*command\ az\ \"\$@\"\ \|\ tr\ -d ]]; then
                    echo "$file:$n: bare az call"
                fi
            fi
            [[ "$code" =~ account[[:space:]]+set([[:space:]]|$) ]] && echo "$file:$n: az account set"
            [[ "$code" =~ group[[:space:]]+update.*--tags ]] && echo "$file:$n: group update --tags"
        done < "$file"
    done
    return 0
}

# ----- The checker catches what it should, and nothing else -----

cat > "$WORK/bad.sh" <<'EOF'
az group list
x="$(az account show)"
if az group exists --name x; then :; fi
true && az vm list
while az group exists --name y; do :; done
command az storage account list
az_ account set --subscription x
az_ group update --name g --tags a=b
EOF
cat > "$WORK/good.sh" <<'EOF'
az_ group show --name x
id="$(az_ ad app list --query x)"
az_prod_read sql server list --resource-group x
say "  run az login first"
die "the CLI can't see it. Run 'az login'."
# az group delete --yes, in a comment
azure=1
lazy_az=2
echo "printf az"
EOF
check "the checker flags each kind of violation, by line" \
    "$WORK/bad.sh:1: bare az call|$WORK/bad.sh:2: bare az call|$WORK/bad.sh:3: bare az call|$WORK/bad.sh:4: bare az call|$WORK/bad.sh:5: bare az call|$WORK/bad.sh:6: bare az call|$WORK/bad.sh:7: az account set|$WORK/bad.sh:8: group update --tags" \
    "$(scan "$WORK/bad.sh" | paste -sd '|')"
check "the checker leaves wrapper calls, messages and comments alone" "" "$(scan "$WORK/good.sh")"

# A copy of lib.sh's line elsewhere is still a bare call.
echo 'command az "$@" | tr -d '"'"'\r'"'"'' > "$WORK/not-lib.sh"
check "the lib.sh exception applies to lib.sh only" "$WORK/not-lib.sh:1: bare az call" "$(scan "$WORK/not-lib.sh")"

# ----- The real files -----

mapfile -t FILES < <(find "$TOOLS/env.sh" "$TOOLS/env" -name '*.sh' -not -path '*/tests/*' | sort)
# Floors, so a scan that found nothing can't pass.
check "it scans env.sh, config.sh, lib.sh and prod-copy.sh at least" "yes" \
    "$( [[ ${#FILES[@]} -ge 4 ]] && echo yes || echo "no: ${FILES[*]}")"
WRAPPER_CALLS="$(cat "${FILES[@]}" | grep -cE '(^|[^[:alnum:]_])(az_|az_prod_read) [a-z]' || true)"
check "the scanned files make at least 20 wrapper calls ($WRAPPER_CALLS)" "yes" "$( (( WRAPPER_CALLS >= 20 )) && echo yes || echo no)"
check "lib.sh has exactly one direct az call" "1" "$(grep -cE '^[[:space:]]*command az ' "$TOOLS/env/lib.sh")"

VIOLATIONS="$(scan "${FILES[@]}")"
check "no bare az call, az account set, or group update --tags in tools/env*" "" "$VIOLATIONS"
if [[ -n "$VIOLATIONS" ]]; then
    echo "     Route every az call through az_ or az_prod_read (tools/env/lib.sh)."
fi

echo
echo "$PASS passed, $FAIL failed"
[[ $FAIL -eq 0 ]]
