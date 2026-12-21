#!/usr/bin/env bash
#
# Strip optional-component markers from files.
#
#   strip-optional.sh --keep "functions mcp" --drop "mobile multitenancy ephemeral" FILE...
#
# A marker line contains [opt:NAME] (start) or [/opt:NAME] (end). Kept options lose only their
# marker lines; dropped options lose the markers and everything between them. Blocks for different
# options may nest. An unbalanced or unknown marker fails the run and leaves the file untouched.
set -euo pipefail

keep=""; drop=""; files=()
while [ $# -gt 0 ]; do
    case "$1" in
        --keep) keep="$2"; shift 2 ;;
        --drop) drop="$2"; shift 2 ;;
        *) files+=("$1"); shift ;;
    esac
done

status=0
for f in "${files[@]}"; do
    grep -q '\[/\?opt:' "$f" 2>/dev/null || continue
    tmp="$(mktemp)"
    if awk -v keep=" $keep " -v drop=" $drop " -v file="$f" '
        function fail(msg) { printf "%s:%d: %s\n", file, NR, msg > "/dev/stderr"; bad = 1; exit 1 }
        {
            if (match($0, /\[opt:[a-z]+\]/)) {
                name = substr($0, RSTART + 5, RLENGTH - 6)
                if (index($0, "[/opt:")) fail("start and end marker on one line")
                if (index(keep, " " name " ") == 0 && index(drop, " " name " ") == 0) fail("unknown option " name)
                stack[++depth] = name
                if (index(drop, " " name " ")) dropping++
                next
            }
            if (match($0, /\[\/opt:[a-z]+\]/)) {
                name = substr($0, RSTART + 6, RLENGTH - 7)
                if (depth == 0 || stack[depth] != name) fail("unbalanced end marker for " name)
                if (index(drop, " " name " ")) dropping--
                depth--
                next
            }
            if (!dropping) print
        }
        END { if (!bad && depth != 0) { printf "%s: unclosed marker for %s\n", file, stack[depth] > "/dev/stderr"; exit 1 } }
    ' "$f" > "$tmp"; then
        cat "$tmp" > "$f"
    else
        status=1
    fi
    rm -f "$tmp"
done
exit $status
