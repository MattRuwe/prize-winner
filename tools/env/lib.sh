# shellcheck shell=bash
# Shared helpers for tools/env.sh. Sourced after config.sh, never run.
#
# THE RULE: nothing in tools/env* calls `az` directly. Every call goes through a wrapper that picks
# the subscription itself:
#
#   az_            the non-production subscription, always
#   az_prod_read   production, and only the reads on its list (a production copy's export)
#
# The CLI's default subscription is usually production, so an unqualified call lands there. And
# `az account set` changes the default for every other shell and session on the machine, so nothing
# here ever runs it. tools/env/tests/run.sh fails on a bare `az` call and on `az account set`.
#
# Both strip the carriage returns the Windows `az` adds when run from WSL.

C_RED='\e[31m'; C_GREEN='\e[32m'; C_YELLOW='\e[33m'; C_CYAN='\e[36m'; C_OFF='\e[0m'

# Inside a GitHub Actions job (.github/workflows/ephemeral-env.yml), which has no production access
# and whose log anyone with read access to the repository can read.
in_workflow() { [[ -n "${GITHUB_ACTIONS:-}" ]]; }

say()  { echo -e "$1"; }
step() { echo -e "${C_CYAN}$1${C_OFF}"; }
ok()   { echo -e "${C_GREEN}$1${C_OFF}"; }
warn() { echo -e "${C_YELLOW}$1${C_OFF}" >&2; }
# In a workflow, an error annotation, so the reason shows on the run's summary page.
die()  {
    if in_workflow; then echo "::error::$1" >&2; else echo -e "${C_RED}Error: $1${C_OFF}" >&2; fi
    exit 1
}

# In a workflow, GitHub shows *** wherever the value would print. Elsewhere it does nothing. Never
# inside $(...): the runner only reads the command from the step's own output.
mask() { if in_workflow; then echo "::add-mask::$1"; fi; }

# The one place `az` runs. Strips \r and keeps az's exit status.
_az() {
    command az "$@" | tr -d '\r'
    return "${PIPESTATUS[0]}"
}

_refuse_account_set() {
    if [[ "${1:-}" == "account" && "${2:-}" == "set" ]]; then
        die "refusing 'az account set': it changes the default subscription for every shell on this machine."
    fi
}

# A caller never picks a subscription; the wrapper does.
_refuse_subscription_arg() {
    local arg
    for arg in "$@"; do
        case "$arg" in
            --subscription|--subscription=*) die "refusing a --subscription argument; the wrapper sets it." ;;
        esac
    done
}

az_() {
    [[ $# -gt 0 ]] || die "az_: no command"
    [[ -n "$NONPROD_SUBSCRIPTION_ID" ]] || die "NONPROD_SUBSCRIPTION_ID isn't set in tools/env/config.sh."
    _refuse_account_set "$@"
    _refuse_subscription_arg "$@"
    case "$1" in
        # These take no --subscription.
        ad|bicep|version) _az "$@" ;;
        *) _az "$@" --subscription "$NONPROD_SUBSCRIPTION_ID" ;;
    esac
}

# Production, read-only: a production copy's export, and finding production's images. Each entry
# is the only command allowed; anything else is refused before it runs.
az_prod_read() {
    [[ $# -ge 2 ]] || die "az_prod_read: no command"
    [[ -n "$PROD_SUBSCRIPTION_ID" ]] || die "PROD_SUBSCRIPTION_ID isn't set in tools/env/config.sh."
    _refuse_account_set "$@"
    _refuse_subscription_arg "$@"
    case "$1 $2" in
        "sql server"|"containerapp show"|"acr list"|"acr show") ;;
        *) die "az_prod_read: 'az $1 $2' isn't one of the production reads on its list." ;;
    esac
    # "sql server" means list or show only.
    if [[ "$1 $2" == "sql server" && "${3:-}" != "list" && "${3:-}" != "show" ]]; then
        die "az_prod_read: only 'sql server list' and 'sql server show' read production's SQL server."
    fi
    _az "$@" --subscription "$PROD_SUBSCRIPTION_ID"
}

# An Entra access token for Azure SQL, for sqlpackage. Tokens aren't per subscription, so this is a
# read of nothing; it is here so the rule above ("no bare az") holds.
sql_access_token() { _az account get-access-token --resource https://database.windows.net/ --query accessToken -o tsv; }

# A path in the form this az can open: the Windows az run from WSL needs a Windows path.
az_path() {
    local path="$1"
    if [[ "$(command -v az)" == /mnt/* ]] && command -v wslpath >/dev/null 2>&1; then
        wslpath -w "$path"
    else
        echo "$path"
    fi
}

# A file argument for az ("@path").
az_file() { echo "@$(az_path "$1")"; }

need_tools() {
    local tool missing=()
    for tool in "$@"; do command -v "$tool" >/dev/null 2>&1 || missing+=("$tool"); done
    [[ ${#missing[@]} -eq 0 ]] || die "missing: ${missing[*]}"
}

# A password of <length> characters from [A-Za-z0-9], with at least one of each class, so it meets
# ASP.NET Core Identity's default rules plus one symbol appended.
generate_password() {
    local length="${1:-20}" p
    while :; do
        p="$(LC_ALL=C tr -dc 'A-Za-z0-9' < /dev/urandom | head -c "$length")"
        [[ "$p" =~ [A-Z] && "$p" =~ [a-z] && "$p" =~ [0-9] ]] && break
    done
    echo "${p}!"
}
