#!/usr/bin/env bash
#
# Turn a fresh copy of the project template into a named project. Run once, by the project-setup
# skill (or by hand), from the root of a repository created from the template.
#
#   tools/init.sh --name Acme [--display "Acme Field"] [--with "functions mcp"] [--yes]
#
#   --name     PascalCase identifier for namespaces, projects and containers
#   --display  The name people see (default: --name)
#   --with     Optional components to keep, space or comma separated. Anything not listed is
#              removed: functions mobile multitenancy ephemeral mcp
#   --yes      Don't ask for confirmation
#
# What it does, in order:
#   1. Deletes every file and folder owned by an option that wasn't picked (tools/init/manifest.sh)
#   2. Strips the [opt:NAME] marker blocks: kept options lose the marker lines, dropped ones lose
#      the whole block (tools/init/strip-optional.sh)
#   3. Replaces the placeholders in file contents and in file and folder names
#   4. Picks port bases no other project from this template is likely to use (tools/project.conf)
#   5. Replaces the template's README and deletes the template-only files, this script included
#
# It changes the working tree only. Nothing is committed; the skill asks before committing.

set -euo pipefail

die() { echo "init: $*" >&2; exit 1; }

NAME="" DISPLAY="" WITH="" YES=0
while [ $# -gt 0 ]; do
    case "$1" in
        --name) NAME="${2:-}"; shift 2 ;;
        --display) DISPLAY="${2:-}"; shift 2 ;;
        --with) WITH="${2:-}"; shift 2 ;;
        --yes|-y) YES=1; shift ;;
        -h|--help) sed -n '2,/^set -euo/{/^set -euo/d;s/^# \{0,1\}//;p}' "$0"; exit 0 ;;
        *) die "unknown option $1 (--help)" ;;
    esac
done

ROOT="$(git rev-parse --show-toplevel 2>/dev/null)" || die "run this inside the repository"
cd "$ROOT"

[ -f TEMPLATE.md ] && [ -f tools/init/manifest.sh ] || die "this project is already set up (TEMPLATE.md is gone)"
[ -n "$NAME" ] || die "--name is required"
[[ "$NAME" =~ ^[A-Z][A-Za-z0-9]{1,39}$ ]] || die "--name must be PascalCase letters and digits, starting with a capital (got '$NAME')"
case "$NAME" in *TemplateApp*|*Templateapp*) die "--name can't contain the placeholder itself" ;; esac
[ -n "$DISPLAY" ] || DISPLAY="$NAME"
case "$DISPLAY" in *'|'*|*'\'*) die "--display can't contain | or \\" ;; esac
LOWER="$(printf '%s' "$NAME" | tr '[:upper:]' '[:lower:]')"
UPPER="$(printf '%s' "$NAME" | tr '[:lower:]' '[:upper:]')"

# shellcheck source=init/manifest.sh
source tools/init/manifest.sh

WITH="$(printf '%s' "$WITH" | tr ',' ' ')"
KEEP="" DROP=""
for w in $WITH; do
    printf '%s\n' "${OPTIONS[@]}" | grep -qx "$w" || die "unknown option '$w' (options: ${OPTIONS[*]})"
done
for o in "${OPTIONS[@]}"; do
    if printf '%s\n' $WITH | grep -qx "$o"; then KEEP="$KEEP $o"; else DROP="$DROP $o"; fi
done
KEEP="${KEEP# }"; DROP="${DROP# }"

if [ -n "$(git status --porcelain)" ]; then
    die "the working tree has uncommitted changes; commit or stash them first so init's changes can be reviewed on their own"
fi

echo "Project:   $NAME  (display: $DISPLAY; lower: $LOWER; env prefix: ${UPPER}_)"
echo "Keeping:   ${KEEP:-none of the optional components}"
echo "Removing:  ${DROP:-nothing}"
if [ "$YES" -ne 1 ]; then
    read -r -p "Go ahead? [y/N] " answer
    [[ "$answer" =~ ^[Yy] ]] || die "stopped; nothing was changed"
fi

# The template-only files, read before anything is deleted.
README_PROJECT="$(cat tools/init/README.project.md)"
STRIP="$(mktemp)"; cp tools/init/strip-optional.sh "$STRIP"; chmod +x "$STRIP"
trap 'rm -f "$STRIP"' EXIT

# 1. Paths owned by dropped options.
for o in $DROP; do
    var="OPT_PATHS_${o}[@]"
    for p in "${!var}"; do
        [ -e "$p" ] && rm -rf -- "$p" && echo "  removed $p"
    done
done

# Text files the rest of the steps touch: tracked or new, not ignored, not binary.
text_files() {
    git ls-files -z --cached --others --exclude-standard \
        | while IFS= read -r -d '' f; do
            [ -f "$f" ] || continue
            case "$f" in TEMPLATE.md|tools/init.sh|tools/init/*) continue ;; esac
            grep -Iq . "$f" 2>/dev/null && printf '%s\0' "$f"
        done
}

# 2. Marker blocks. One run over every file, so an unbalanced marker anywhere stops init before
# any placeholder is renamed.
mapfile -d '' FILES < <(text_files)
"$STRIP" --keep "$KEEP" --drop "$DROP" "${FILES[@]}" || die "a marker block is malformed (see above); fix it in the template"
if grep -l '\[/\?opt:[a-z]*\]' "${FILES[@]}" 2>/dev/null | head -5 | grep -q .; then
    die "markers are left after stripping: $(grep -l '\[/\?opt:[a-z]*\]' "${FILES[@]}" | head -5 | tr '\n' ' ')"
fi

# 3. Placeholders in contents, longest and most specific first.
for f in "${FILES[@]}"; do
    [ -f "$f" ] || continue
    grep -qE 'Template App|TemplateApp|templateapp|TEMPLATEAPP' "$f" || continue
    sed -i \
        -e "s|Template App|${DISPLAY}|g" \
        -e "s|TemplateApp|${NAME}|g" \
        -e "s|templateapp|${LOWER}|g" \
        -e "s|TEMPLATEAPP|${UPPER}|g" \
        "$f"
done

# ... and in names, deepest first so a parent is renamed after its children.
while IFS= read -r -d '' p; do
    base="$(basename "$p")"
    new="${base//TemplateApp/$NAME}"; new="${new//templateapp/$LOWER}"
    [ "$new" = "$base" ] || mv -- "$p" "$(dirname "$p")/$new"
done < <(find . -depth \( -name '*TemplateApp*' -o -name '*templateapp*' \) -not -path './.git/*' -print0)

# 4. Port bases. Slot N of a stack is BASE + N*100, so two projects collide only when their bases
# share the same last two digits. Pick an offset at random, avoiding TurfHand's (34 and 77) and
# the template's own default.
if [ -f tools/project.conf ]; then
    offset=$(( RANDOM % 100 ))
    while [ "$offset" -eq 34 ] || [ "$offset" -eq 77 ] || [ "$offset" -eq 80 ] || [ "$offset" -eq 0 ]; do offset=$(( RANDOM % 100 )); done
    old_ui="$(sed -n 's/^UI_PORT_BASE=\([0-9]*\).*/\1/p' tools/project.conf | head -1)"
    for key in UI_PORT_BASE DASHBOARD_PORT_BASE OTLP_PORT_BASE RESOURCE_PORT_BASE DATA_PORT_BASE; do
        cur="$(sed -n "s/^${key}=\([0-9]*\).*/\1/p" tools/project.conf | head -1)"
        [ -n "$cur" ] || continue
        new=$(( cur / 100 * 100 + offset ))
        sed -i "s/^${key}=[0-9]*/${key}=${new}/" tools/project.conf
    done
    # The two places that carry the UI port as a literal fallback (the mobile build reads
    # tools/project.conf, and E2E reads .aspire-instance.json, when they can).
    new_ui="$(sed -n 's/^UI_PORT_BASE=\([0-9]*\).*/\1/p' tools/project.conf | head -1)"
    if [ -n "$old_ui" ] && [ -n "$new_ui" ]; then
        for f in tests/*.E2ETests/appsettings.E2ETests.json src/*.Mobile/*.Mobile.csproj; do
            [ -f "$f" ] && sed -i -e "s|localhost:${old_ui}|localhost:${new_ui}|g" -e "s|>${old_ui}</UiPortBase>|>${new_ui}</UiPortBase>|g" "$f"
        done
    fi
    if grep -q '^OPTIONS=' tools/project.conf; then
        sed -i "s/^OPTIONS=.*/OPTIONS=\"${KEEP}\"/" tools/project.conf
    else
        printf '\n# Optional components chosen at setup (tools/init.sh).\nOPTIONS="%s"\n' "$KEEP" >> tools/project.conf
    fi
fi

# 5. The project's README, and the template-only files go.
printf '%s\n' "$README_PROJECT" \
    | sed -e "s|Template App|${DISPLAY}|g" -e "s|TemplateApp|${NAME}|g" -e "s|templateapp|${LOWER}|g" -e "s|TEMPLATEAPP|${UPPER}|g" \
    > README.md
rm -rf -- TEMPLATE.md tools/init tools/init.sh

left="$(grep -rIlE 'TemplateApp|templateapp|TEMPLATEAPP|Template App' . \
    --exclude-dir=.git --exclude-dir=bin --exclude-dir=obj --exclude-dir=node_modules 2>/dev/null || true)"
echo
echo "Done. $NAME is set up."
[ -n "$left" ] && echo "Placeholders still found in (check these by hand): $(echo "$left" | tr '\n' ' ')"
echo "Port bases: $(grep -E '^(UI|DASHBOARD|OTLP|RESOURCE|DATA)_PORT_BASE=' tools/project.conf 2>/dev/null | tr '\n' ' ')"
echo "Next: build and test ($NAME.CI.slnf), then commit."
