#!/usr/bin/env bash
#
# Runs every tools/env test. Nothing here reaches Azure or GitHub.
#
#   tools/env/tests/run.sh

set -uo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
failed=()
for test in "$HERE"/test-*.sh; do
    echo "== $(basename "$test")"
    "$test" || failed+=("$(basename "$test")")
    echo
done

if [[ ${#failed[@]} -gt 0 ]]; then
    echo "Failed: ${failed[*]}"
    exit 1
fi
echo "All tools/env tests passed."
