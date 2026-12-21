#!/usr/bin/env bash
#
# Test tools/init.sh the way a new project will run it: copy the template (tracked and new files,
# nothing ignored) into a scratch repository, run init, and check the result.
#
#   tools/init/test-init.sh [--build] [--keep] [--with "a b"]...
#
# Without --with it runs two cases: every option off, and every option on. --build also builds the
# CI solution filter and runs the unit tests in each result. --keep leaves the scratch copies.
#
# Template-only: init deletes this folder.

set -euo pipefail

ROOT="$(git rev-parse --show-toplevel)"
BUILD=0 KEEP=0 CASES=()
while [ $# -gt 0 ]; do
    case "$1" in
        --build) BUILD=1; shift ;;
        --keep) KEEP=1; shift ;;
        --with) CASES+=("$2"); shift 2 ;;
        *) echo "unknown option $1" >&2; exit 2 ;;
    esac
done
[ ${#CASES[@]} -gt 0 ] || CASES=("" "functions mobile multitenancy ephemeral mcp")

WORK="$(mktemp -d "${TMPDIR:-/tmp}/init-test.XXXXXX")"
[ "$KEEP" -eq 1 ] || trap 'rm -rf "$WORK"' EXIT
fail=0

for with in "${CASES[@]}"; do
    label="${with:-none}"; label="${label// /-}"
    dest="$WORK/acme-$label"
    mkdir -p "$dest"
    (cd "$ROOT" && git ls-files -z --cached --others --exclude-standard | xargs -0 -I{} cp --parents {} "$dest/" 2>/dev/null || true)
    (cd "$dest" && git init -q -b main && git add -A && git -c user.email=t@t -c user.name=t commit -qm "from template")

    echo "== case: ${with:-no options}"
    if ! (cd "$dest" && ./tools/init.sh --name AcmeField --display "Acme Field" --with "$with" --yes > "$WORK/$label.log" 2>&1); then
        echo "FAIL init exited non-zero:"; tail -20 "$WORK/$label.log"; fail=1; continue
    fi

    check() { if eval "$2"; then echo "  ok   $1"; else echo "  FAIL $1"; fail=1; fi; }
    check "no TEMPLATE.md or init files" "[ ! -e '$dest/TEMPLATE.md' ] && [ ! -e '$dest/tools/init.sh' ] && [ ! -e '$dest/tools/init' ]"
    check "no marker lines left" "! grep -rIl '\[/\?opt:[a-z]*\]' '$dest' --exclude-dir=.git >/dev/null"
    check "no placeholders left" "! grep -rIlE 'TemplateApp|templateapp|TEMPLATEAPP|Template App' '$dest' --exclude-dir=.git >/dev/null"
    check "no placeholder in file names" "[ -z \"\$(find '$dest' -path '$dest/.git' -prune -o \\( -name '*TemplateApp*' -o -name '*templateapp*' \\) -print)\" ]"
    check "solution renamed" "ls '$dest'/AcmeField.* >/dev/null 2>&1"
    check "flow hook sees a set-up project" "(cd '$dest' && ./tools/flow.sh hook | grep -q 'Open work\|No open work')"
    for o in functions mobile multitenancy ephemeral mcp; do
        if [[ " $with " == *" $o "* ]]; then
            case "$o" in
                functions) check "functions kept" "[ -d '$dest/src/AcmeField.Functions' ]" ;;
                mobile) check "mobile kept" "[ -d '$dest/src/AcmeField.Mobile' ]" ;;
                ephemeral) check "ephemeral kept" "[ -e '$dest/tools/env.sh' ]" ;;
            esac
        else
            case "$o" in
                functions) check "functions removed" "[ ! -e '$dest/src/AcmeField.Functions' ] && ! grep -rIq 'Functions' '$dest/src/AcmeField.AppHost' 2>/dev/null" ;;
                mobile) check "mobile removed" "[ ! -e '$dest/src/AcmeField.Mobile' ]" ;;
                ephemeral) check "ephemeral removed" "[ ! -e '$dest/tools/env.sh' ] && [ ! -e '$dest/tools/env' ]" ;;
                multitenancy) check "multitenancy removed" "! grep -rIlq 'ITenantScoped' '$dest/src' 2>/dev/null" ;;
                mcp) check "mcp removed" "! grep -rIlq 'ModelContextProtocol' '$dest/src' '$dest/Directory.Packages.props' 2>/dev/null" ;;
            esac
        fi
    done

    if [ "$BUILD" -eq 1 ]; then
        if (cd "$dest" && dotnet build AcmeField.CI.slnf -v q -nologo > "$WORK/$label.build.log" 2>&1); then
            echo "  ok   build"
            if (cd "$dest" && dotnet test AcmeField.CI.slnf --no-build --filter "TestCategory!=Integration&FullyQualifiedName!~E2ETests" -v q -nologo > "$WORK/$label.test.log" 2>&1); then
                echo "  ok   unit tests ($(grep -hoE 'Passed: *[0-9]+|total: *[0-9]+' "$WORK/$label.test.log" | tail -1))"
            else
                echo "  FAIL unit tests (log: $WORK/$label.test.log)"; tail -15 "$WORK/$label.test.log"; fail=1
            fi
        else
            echo "  FAIL build (log: $WORK/$label.build.log)"; grep -E 'error' "$WORK/$label.build.log" | sort -u | head -15; fail=1
        fi
    fi
done

[ "$KEEP" -eq 1 ] && echo "Copies kept in $WORK"
exit $fail
