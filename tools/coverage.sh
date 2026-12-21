#!/usr/bin/env bash
#
# Unit-test coverage report for TemplateApp.
#
#   ./tools/coverage.sh            # run the tests, print a summary, write an HTML report
#   ./tools/coverage.sh --open     # same, then print the path to open in a browser
#
# Runs the same tests the gate runs (integration tests excluded by category), collects
# line and branch coverage with coverlet, and renders it with ReportGenerator.
#
# Two things are filtered out of the report on purpose:
#   - EF migrations, which are generated and would swamp everything else (700k+ lines at 0%)
#   - Razor components, which unit tests never touch — E2E covers those
#
# Reading it: the service layer is what these numbers are about. A service under ~60% is usually
# missing tests rather than being simple, and a class at 0% has none at all.

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT_DIR="${TEMPLATEAPP_COVERAGE_DIR:-$REPO_ROOT/TestResults/coverage}"
OPEN_AFTER=0

for arg in "$@"; do
    case "$arg" in
        --open) OPEN_AFTER=1 ;;
        -h|--help) sed -n '2,20p' "${BASH_SOURCE[0]}" | sed 's/^# \?//'; exit 0 ;;
        *) echo "unknown option: $arg" >&2; exit 2 ;;
    esac
done

if ! command -v reportgenerator >/dev/null 2>&1; then
    echo "reportgenerator not found. Install it with:"
    echo "  dotnet tool install --global dotnet-reportgenerator-globaltool"
    exit 1
fi

rm -rf "$OUT_DIR"
mkdir -p "$OUT_DIR/raw"

echo "Running unit tests with coverage (this takes a few minutes)..."
dotnet test "$REPO_ROOT/tests/TemplateApp.Tests/TemplateApp.Tests.csproj" \
    --filter "TestCategory!=Integration" \
    --collect:"XPlat Code Coverage" \
    --results-directory "$OUT_DIR/raw" \
    -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=cobertura

echo "Building the report..."
reportgenerator \
    -reports:"$OUT_DIR/raw/*/coverage.cobertura.xml" \
    -targetdir:"$OUT_DIR/report" \
    -reporttypes:"TextSummary;Html" \
    -assemblyfilters:"+TemplateApp.*" \
    -classfilters:"-TemplateApp.*.Migrations.*" \
    -filefilters:"-*.razor;-*/Migrations/*" \
    -verbosity:Warning >/dev/null

echo
sed -n '1,20p' "$OUT_DIR/report/Summary.txt"
echo
echo "Full report: $OUT_DIR/report/index.html"

if [[ $OPEN_AFTER -eq 1 ]]; then
    echo "Open it with:  explorer.exe \"\$(wslpath -w '$OUT_DIR/report/index.html')\""
fi
