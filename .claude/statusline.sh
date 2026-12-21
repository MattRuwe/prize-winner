#!/usr/bin/env bash
# Claude Code status line: folder, model, the flow item this worktree is working on, and, when
# this worktree's Aspire stack is up, the dashboard login URL with its browser token.
#
# Why /proc rather than a log scrape: the dashboard token is regenerated on every AppHost start,
# so a log goes stale the moment the stack restarts and hands out a dead URL without saying so.
# The running processes can't be wrong.
#
# Two processes hold the two halves, and neither has both: the token is on the dashboard process
# (Aspire.Dashboard), and the browsable address is the AppHost's ASPNETCORE_URLS. With several
# worktrees running stacks at once, only the AppHost built from THIS worktree counts, and only the
# dashboard that is its descendant.
#
# Reads the session JSON on stdin; the first line of stdout becomes the status line.

set -uo pipefail

input=$(cat)

env_of() { # pid, var -> value
    local f="/proc/$1/environ"
    [ -r "$f" ] || return 0
    tr '\0' '\n' < "$f" 2>/dev/null | sed -n "s/^$2=//p" | head -1
}
descendants() { # pid -> every descendant pid
    local kids; kids=$(pgrep -P "$1" 2>/dev/null) || return 0
    for k in $kids; do echo "$k"; descendants "$k"; done
}

read -r dir model < <(
    printf '%s' "$input" \
        | jq -r '[(.workspace.current_dir // .cwd // ""), (.model.display_name // "")] | @tsv' \
          2>/dev/null
)
dir=${dir:-$PWD}; model=${model:-}
root=$(git -C "$dir" rev-parse --show-toplevel 2>/dev/null || echo "$dir")

dim=$'\033[2m'; cyan=$'\033[36m'; yellow=$'\033[33m'; reset=$'\033[0m'

left="${dim}${root##*/}${reset}"
[ -n "$model" ] && left="${left} ${dim}· ${model}${reset}"

flow=""
if [ -x "$root/tools/flow.sh" ]; then
    item=$(cd "$root" && ./tools/flow.sh current --oneline 2>/dev/null | head -1)
    [ -n "$item" ] && flow="  ${yellow}${item}${reset}"
fi

base="" token=""
for pid in $(pgrep -f 'AppHost' 2>/dev/null | head -20); do
    exe=$(readlink "/proc/$pid/exe" 2>/dev/null || true)
    cmd=$(tr '\0' ' ' < "/proc/$pid/cmdline" 2>/dev/null || true)
    case "$exe $cmd" in *"$root/"*) ;; *) continue ;; esac
    urls=$(env_of "$pid" 'ASPNETCORE_URLS')
    [ -n "$urls" ] || continue
    base="${urls%%;*}"
    for d in $(descendants "$pid"); do
        grep -qa 'Aspire.Dashboard' "/proc/$d/cmdline" 2>/dev/null || continue
        token=$(env_of "$d" 'DASHBOARD__FRONTEND__BROWSERTOKEN')
        [ -n "$token" ] && break
    done
    break
done

if [ -n "$base" ]; then
    aspire="${cyan}aspire${reset} ${base}/login"
    [ -n "$token" ] && aspire="${aspire}?t=${token}"
else
    aspire="${dim}aspire stopped${reset}"
fi

printf '%s%s  %s\n' "$left" "$flow" "$aspire"
