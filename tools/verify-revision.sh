#!/usr/bin/env bash
#
# Verify that a Container App revision actually came up AND is the one serving.
#
# A green deploy is not proof the new code is running: `az containerapp update` returns as soon as
# Azure accepts the request, and a revision that crash-loops on startup — a bad migration, a DI
# container that fails validation, a missing app setting — leaves the PREVIOUS revision happily
# serving traffic. The workflow goes green, the site stays up, and the change silently is not live.
# That is how a data migration once went from "tests pass" to crash-looping in production without
# anybody noticing.
#
# This script fails the deploy in every case we can actually detect:
#
#   1. The newest revision never reaches a Running state (crash loop, image pull failure, timeout).
#   2. Its provisioning outright failed.
#   3. It is Running but has no replicas.
#   4. It is Running but is NOT the active revision, or is not taking all the traffic — so the old
#      code is still what users get.
#   5. It is Running but carries a DIFFERENT image tag than the one this build just pushed, which
#      means something else deployed over us, or the update silently no-op'd.
#
# On any failure it prints the revision's own view of itself and the tail of its console log,
# because the real error — a migration exception, or the SIGSEGV that shows up only as exit code
# 139 — is in the container's output and nowhere else.
#
# Usage:
#   tools/verify-revision.sh <app-name> <resource-group> <expected-image-tag> [--require-traffic]
#                            [--subscription <id>]
#
#   --require-traffic   Also assert the revision is active and serving 100% of traffic. Use it for
#                       an app with ingress; the Functions host has none, so it is omitted there.
#   --subscription      The subscription the app is in. Omitted, the CLI's default, as the
#                       production deploy uses it; tools/env.sh (ephemeral environments) always
#                       names the non-production one.

set -euo pipefail

APP="${1:?app name required}"
RG="${2:?resource group required}"
EXPECTED_TAG="${3:?expected image tag required}"
REQUIRE_TRAFFIC=""
SUBSCRIPTION=""
shift 3
while [ $# -gt 0 ]; do
    case "$1" in
        --require-traffic) REQUIRE_TRAFFIC="--require-traffic"; shift ;;
        --subscription) SUBSCRIPTION="${2:?--subscription needs an id}"; shift 2 ;;
        *) echo "Unknown argument: $1" >&2; exit 2 ;;
    esac
done

# Every az call, in the named subscription when there is one.
az_app() { az containerapp "$@" ${SUBSCRIPTION:+--subscription "$SUBSCRIPTION"}; }

# 30 attempts x 10s. A cold start that pulls an image and applies migrations can legitimately take
# a couple of minutes; a crash loop is usually decided well before this runs out.
ATTEMPTS="${VERIFY_REVISION_ATTEMPTS:-30}"
SLEEP_SECONDS="${VERIFY_REVISION_SLEEP:-10}"

# The newest revision BY CREATION TIME. Never index [0] off `revision list` — its order is not
# documented to be newest-first, and reading the wrong revision is the one failure mode this whole
# script exists to prevent: an old, healthy revision reports Running and the gate passes while the
# revision we just deployed is crash-looping beside it.
newest_revision_json() {
    # Never let a transient failure here abort the script. Azure Resource Manager returns a 503
    # often enough that the first real run of this gate hit one mid-poll: the az CLI crashed with a
    # traceback, `set -e` turned that into a failed step, and a perfectly healthy deploy was
    # reported as broken. A gate that fails deploys for reasons unrelated to the deploy gets
    # switched off, so a query failure is a retry, not a verdict.
    az_app revision list \
        --name "$APP" --resource-group "$RG" \
        --query "sort_by([],&properties.createdTime)[-1]" -o json 2>/dev/null || true
}

# True when the value is a JSON object we can actually read a revision name out of.
usable_json() {
    [ -n "$1" ] && echo "$1" | jq -e '.name? // empty' >/dev/null 2>&1
}

dump_diagnostics() {
    local rev="$1"
    echo "::group::Revision detail for $rev"
    az_app revision show --name "$APP" --resource-group "$RG" --revision "$rev" -o json \
        || echo "(could not read revision detail)"
    echo "::endgroup::"

    echo "::group::Console log tail for $rev"
    # The migration exception or startup stack trace lives here. Exit code 139 in particular shows
    # up in Azure as an unremarkable restart and says nothing at all about the cause.
    az_app logs show \
        --name "$APP" --resource-group "$RG" --revision "$rev" \
        --type console --tail 200 2>/dev/null \
        || echo "(no console logs available — the container may never have started)"
    echo "::endgroup::"

    echo "::group::System log tail for $rev"
    az_app logs show \
        --name "$APP" --resource-group "$RG" --revision "$rev" \
        --type system --tail 50 2>/dev/null \
        || echo "(no system logs available)"
    echo "::endgroup::"
}

echo "Verifying '$APP' is running image tag '$EXPECTED_TAG'..."

REV_NAME=""
TRANSIENT_FAILURES=0
SETTLED=false
for i in $(seq 1 "$ATTEMPTS"); do
    REV_JSON="$(newest_revision_json)"

    if ! usable_json "$REV_JSON"; then
        TRANSIENT_FAILURES=$((TRANSIENT_FAILURES + 1))
        echo "  Attempt $i/$ATTEMPTS: could not read revision state (transient Azure error #$TRANSIENT_FAILURES) — retrying"
        [ "$i" -eq "$ATTEMPTS" ] || sleep "$SLEEP_SECONDS"
        continue
    fi

    REV_NAME="$(echo "$REV_JSON" | jq -r '.name // empty')"
    RUNNING="$(echo "$REV_JSON" | jq -r '.properties.runningState // "Unknown"')"
    PROVISIONING="$(echo "$REV_JSON" | jq -r '.properties.provisioningState // "Unknown"')"
    REPLICAS="$(echo "$REV_JSON" | jq -r '.properties.replicas // 0')"

    echo "  Attempt $i/$ATTEMPTS: revision=$REV_NAME running=$RUNNING provisioning=$PROVISIONING replicas=$REPLICAS"

    # Fail fast rather than burning the full timeout on a revision Azure has already given up on.
    if [ "$PROVISIONING" = "Failed" ] || [ "$RUNNING" = "Failed" ]; then
        echo "::error::Revision $REV_NAME failed to start (running=$RUNNING provisioning=$PROVISIONING)."
        dump_diagnostics "$REV_NAME"
        exit 1
    fi

    # RunningAtMaxScale is a normal healthy state for an app pinned to one replica, so match the
    # prefix rather than the exact string.
    if [[ "$RUNNING" == Running* ]] && [ "$PROVISIONING" = "Provisioned" ] && [ "$REPLICAS" -ge 1 ]; then
        echo "Revision $REV_NAME is up (running=$RUNNING, replicas=$REPLICAS)."
        SETTLED=true
        break
    fi

    [ "$i" -eq "$ATTEMPTS" ] || sleep "$SLEEP_SECONDS"
done

if [ "$SETTLED" != true ]; then
    # Say WHICH of the two happened. "Azure would not tell us" and "the revision never came up"
    # need different responses from whoever reads this, and conflating them sends people hunting
    # through container logs for an outage.
    if [ -z "$REV_NAME" ]; then
        echo "::error::Could not read the revision state for '$APP' at all after $ATTEMPTS attempts ($TRANSIENT_FAILURES transient Azure errors). The deploy is UNVERIFIED — check it by hand before trusting it."
        exit 1
    fi
    echo "::error::Revision $REV_NAME did not reach a Running state with at least one replica within the timeout."
    dump_diagnostics "$REV_NAME"
    exit 1
fi

# Re-read once settled: traffic weight and active flag are set as the revision takes over, and
# reading them from the polling snapshot can catch them mid-transition.
# Same tolerance on the settled read: a 503 here would otherwise fail a deploy that just passed
# every check above.
REV_JSON=""
for attempt in 1 2 3 4 5; do
    REV_JSON="$(az_app revision show --name "$APP" --resource-group "$RG" --revision "$REV_NAME" -o json 2>/dev/null || true)"
    usable_json "$REV_JSON" && break
    echo "  Could not re-read $REV_NAME (attempt $attempt/5) — retrying"
    sleep "$SLEEP_SECONDS"
done
if ! usable_json "$REV_JSON"; then
    echo "::error::Revision $REV_NAME came up, but its details could not be read back to confirm image and traffic. The deploy is UNVERIFIED — check it by hand."
    exit 1
fi
IMAGE="$(echo "$REV_JSON" | jq -r '.properties.template.containers[0].image // ""')"
ACTIVE="$(echo "$REV_JSON" | jq -r '.properties.active // false')"
TRAFFIC="$(echo "$REV_JSON" | jq -r '.properties.trafficWeight // 0')"

# The image check is what turns "a revision is running" into "OUR code is running". Without it a
# no-op update, or somebody else's deploy landing between our push and this check, both look
# identical to success.
if [[ "$IMAGE" != *":$EXPECTED_TAG" ]]; then
    echo "::error::Revision $REV_NAME is running '$IMAGE', which is not the image this build pushed (:$EXPECTED_TAG). The deploy did not take."
    dump_diagnostics "$REV_NAME"
    exit 1
fi
echo "Image confirmed: $IMAGE"

# A revision can report Running while its replica restarts in a loop — it comes up, throws on
# startup, and gets restarted, over and over. Each individual poll catches it in a good moment.
# Restart count is what exposes it, and this runs within minutes of the revision being created,
# so anything above zero is a crash loop rather than accumulated wear.
# JMESPath sum() comes back as a float in TSV ("0.0"), and an empty replica list yields nothing at
# all — normalize both to a plain integer before comparing, or `[ -gt ]` errors out and the check
# silently stops being a check.
RESTARTS_RAW="$(az_app replica list \
    --name "$APP" --resource-group "$RG" --revision "$REV_NAME" \
    --query "sum([].properties.containers[0].restartCount)" -o tsv 2>/dev/null || true)"
RESTARTS="$(printf '%s' "${RESTARTS_RAW}" | tr -d '[:space:]' | cut -d. -f1)"
case "$RESTARTS" in
    ''|*[!0-9]*) RESTARTS=0 ;;
esac

if [ "$RESTARTS" -gt 0 ]; then
    echo "::error::Revision $REV_NAME reports Running but its replicas have restarted $RESTARTS time(s) — it is crash-looping, and the previous revision is what users are getting."
    dump_diagnostics "$REV_NAME"
    exit 1
fi
echo "Replica restarts: $RESTARTS."

if [ "$REQUIRE_TRAFFIC" = "--require-traffic" ]; then
    # Checked only AFTER running state and replica count above: trafficWeight is aspirational and
    # reads 100 for a revision with no running replica at all, so on its own it proves nothing.
    if [ "$ACTIVE" != "true" ]; then
        echo "::error::Revision $REV_NAME is running but is not active — users are being served by an older revision."
        dump_diagnostics "$REV_NAME"
        exit 1
    fi
    if [ "$TRAFFIC" != "100" ]; then
        echo "::error::Revision $REV_NAME is active but takes $TRAFFIC% of traffic, not 100% — some or all users are still on the old code."
        dump_diagnostics "$REV_NAME"
        exit 1
    fi
    echo "Traffic confirmed: $REV_NAME is active and serving 100%."
fi

echo "'$APP' verified: $REV_NAME is live and serving $EXPECTED_TAG."
