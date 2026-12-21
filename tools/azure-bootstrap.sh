#!/usr/bin/env bash
#
# Stand up (or update) production in Azure, and wire GitHub Actions to deploy to it. Idempotent:
# every step checks what exists first, so re-running it after a change to infra/main.bicep is the
# normal way to apply that change.
#
#   ./tools/azure-bootstrap.sh --plan     Print what it would create or change, then stop
#   ./tools/azure-bootstrap.sh            Do it (asks once before changing anything)
#   ./tools/azure-bootstrap.sh --yes      Do it without asking
#   ./tools/azure-bootstrap.sh --infra    Only re-deploy infra/main.bicep (keeps the running images)
#
# What it does, in order:
#   1. Checks az and gh are signed in, and finds the GitHub repo from the origin remote
#   2. Creates the resource group (AZURE_RESOURCE_GROUP in tools/project.conf)
#   3. Creates the Entra group that administers Azure SQL and adds you to it
#   4. Creates the deploy identity: an Entra app + service principal with a federated credential
#      that trusts ONLY GitHub Actions jobs in this repo's `production` environment. No secret.
#   5. Creates the `production` environment in GitHub, deployable from main only, and sets its
#      AZURE_CLIENT_ID / AZURE_TENANT_ID / AZURE_SUBSCRIPTION_ID variables, plus a repository-level
#      AZURE_CLIENT_ID that the deploy workflow's job-level if can see
#   6. Adds a ruleset on main: no force pushes, no deletion (tools/require-current-commit.sh rests
#      on main's history being append-only)
#   7. Deploys infra/main.bicep without the apps, adds the apps' managed identities to the SQL admin
#      group, builds the first images in the registry if there are none (az acr build), then deploys
#      again with the apps. The images already running are passed back in, so a re-run never rolls
#      the code back.
#
# Requires: az (signed in to the target subscription, with Owner on it or on the resource group,
# and the right to create Entra groups and app registrations), gh (signed in, admin on the repo),
# jq. Works with the Linux az or the Windows az.exe from WSL.

set -uo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
cd "$ROOT" || exit 1
# shellcheck source=tools/project.conf
. "$SCRIPT_DIR/project.conf"

PLAN=false; YES=false; INFRA_ONLY=false
for arg in "$@"; do
    case "$arg" in
        --plan)   PLAN=true ;;
        --yes|-y) YES=true ;;
        --infra)  INFRA_ONLY=true ;;
        -h|--help) sed -n '2,32p' "${BASH_SOURCE[0]}" | sed 's/^# \?//'; exit 0 ;;
        *) echo "Unknown argument: $arg (try --help)"; exit 1 ;;
    esac
done

C_RED='\e[31m'; C_GREEN='\e[32m'; C_YELLOW='\e[33m'; C_CYAN='\e[36m'; C_DIM='\e[90m'; C_OFF='\e[0m'
info() { echo -e "${C_CYAN}$1${C_OFF}"; }
ok()   { echo -e "${C_GREEN}$1${C_OFF}"; }
warn() { echo -e "${C_YELLOW}$1${C_OFF}"; }
die()  { echo -e "${C_RED}Error: $1${C_OFF}" >&2; exit 1; }

# The Windows az CLI, which WSL often finds first, ends every -o tsv line with \r. Left in, the next
# call fails with a misleading "not found". Every query goes through this.
azq() { az "$@" 2>/dev/null | tr -d '\r'; }

DEPLOY_APP_NAME="$AZURE_NAME_PREFIX-github-deploy"
HAS_FUNCTIONS=false
[ -d "$ROOT/src/TemplateApp.Functions" ] && HAS_FUNCTIONS=true

# ── 1. Who and where ──────────────────────────────────────────────────────────────────────────────

command -v az >/dev/null || die "az is not installed."
command -v gh >/dev/null || die "gh is not installed."
command -v jq >/dev/null || die "jq is not installed."

SUBSCRIPTION_ID="$(azq account show --query id -o tsv)"
[ -n "$SUBSCRIPTION_ID" ] || die "az is not signed in. Run: az login"
SUBSCRIPTION_NAME="$(azq account show --query name -o tsv)"
TENANT_ID="$(azq account show --query tenantId -o tsv)"
ME_ID="$(azq ad signed-in-user show --query id -o tsv)"
ME_NAME="$(azq ad signed-in-user show --query userPrincipalName -o tsv)"
[ -n "$ME_ID" ] || die "could not read your Entra user (az ad signed-in-user show)."

gh auth status >/dev/null 2>&1 || die "gh is not signed in. Run: gh auth login"
REPO="$(gh repo view --json nameWithOwner -q .nameWithOwner 2>/dev/null)"
[ -n "$REPO" ] || die "no GitHub repo found for this checkout. Push it to GitHub first (gh repo create)."

SHA="$(git rev-parse HEAD)"

echo "=== Azure bootstrap ==="
echo "  Subscription:   $SUBSCRIPTION_NAME ($SUBSCRIPTION_ID)"
echo "  You:            $ME_NAME"
echo "  GitHub repo:    $REPO"
echo "  Resource group: $AZURE_RESOURCE_GROUP ($AZURE_LOCATION)"
echo "  Apps:           $AZURE_WEB_APP$([ "$HAS_FUNCTIONS" = true ] && echo ", $AZURE_FUNCTIONS_APP")"
echo "  SQL database:   $AZURE_SQL_DATABASE, administered by the Entra group $AZURE_SQL_ADMIN_GROUP"
echo "  Deploy identity: $DEPLOY_APP_NAME (federated: repo:$REPO:environment:production)"
echo ""

if [ "$PLAN" = true ]; then
    RG_EXISTS="$(azq group exists -n "$AZURE_RESOURCE_GROUP")"
    echo "Resource group exists: $RG_EXISTS"
    echo "SQL admin group exists: $([ -n "$(azq ad group list --display-name "$AZURE_SQL_ADMIN_GROUP" --query '[0].id' -o tsv)" ] && echo yes || echo no)"
    echo "Deploy app exists: $([ -n "$(azq ad app list --display-name "$DEPLOY_APP_NAME" --query '[0].appId' -o tsv)" ] && echo yes || echo no)"
    if [ "$RG_EXISTS" = true ]; then
        info "What infra/main.bicep would change (what-if):"
        az deployment group what-if -g "$AZURE_RESOURCE_GROUP" -f infra/main.bicep \
            -p namePrefix="$AZURE_NAME_PREFIX" databaseName="$AZURE_SQL_DATABASE" \
               sqlAdminGroupName="$AZURE_SQL_ADMIN_GROUP" sqlAdminGroupObjectId="00000000-0000-0000-0000-000000000000" \
               deployApps=false
    fi
    exit 0
fi

if [ "$YES" = false ]; then
    printf "This creates or updates Azure resources and GitHub settings. Continue? [y/N] "
    read -r reply
    [ "$reply" = y ] || [ "$reply" = Y ] || die "not confirmed; nothing was changed."
fi

# ── 2. Resource group ─────────────────────────────────────────────────────────────────────────────

if [ "$(azq group exists -n "$AZURE_RESOURCE_GROUP")" != true ]; then
    info "Creating resource group $AZURE_RESOURCE_GROUP..."
    az group create -n "$AZURE_RESOURCE_GROUP" -l "$AZURE_LOCATION" -o none || die "could not create the resource group."
fi

# ── 3. SQL admin group ────────────────────────────────────────────────────────────────────────────

SQL_GROUP_ID="$(azq ad group list --display-name "$AZURE_SQL_ADMIN_GROUP" --query '[0].id' -o tsv)"
if [ -z "$SQL_GROUP_ID" ]; then
    info "Creating Entra group $AZURE_SQL_ADMIN_GROUP..."
    SQL_GROUP_ID="$(azq ad group create --display-name "$AZURE_SQL_ADMIN_GROUP" --mail-nickname "$AZURE_SQL_ADMIN_GROUP" --query id -o tsv)"
    [ -n "$SQL_GROUP_ID" ] || die "could not create the SQL admin group."
fi
add_to_group() {   # add_to_group <object id> <label>
    if [ "$(azq ad group member check --group "$SQL_GROUP_ID" --member-id "$1" --query value -o tsv)" != true ]; then
        info "Adding $2 to $AZURE_SQL_ADMIN_GROUP..."
        az ad group member add --group "$SQL_GROUP_ID" --member-id "$1" -o none 2>/dev/null || warn "could not add $2 to the group; add it by hand."
    fi
}
add_to_group "$ME_ID" "you"

# ── 4. Deploy identity (OIDC, no secret) ──────────────────────────────────────────────────────────

if [ "$INFRA_ONLY" = false ]; then
    APP_ID="$(azq ad app list --display-name "$DEPLOY_APP_NAME" --query '[0].appId' -o tsv)"
    if [ -z "$APP_ID" ]; then
        info "Creating app registration $DEPLOY_APP_NAME..."
        APP_ID="$(azq ad app create --display-name "$DEPLOY_APP_NAME" --query appId -o tsv)"
        [ -n "$APP_ID" ] || die "could not create the app registration."
    fi
    SP_ID="$(azq ad sp show --id "$APP_ID" --query id -o tsv)"
    if [ -z "$SP_ID" ]; then
        SP_ID="$(azq ad sp create --id "$APP_ID" --query id -o tsv)"
        [ -n "$SP_ID" ] || die "could not create the service principal."
    fi
    SUBJECT="repo:$REPO:environment:production"
    if [ -z "$(azq ad app federated-credential list --id "$APP_ID" --query "[?subject=='$SUBJECT'].name" -o tsv)" ]; then
        info "Adding the federated credential for $SUBJECT..."
        CRED_FILE="$(mktemp)"
        jq -n --arg s "$SUBJECT" '{name:"github-production", issuer:"https://token.actions.githubusercontent.com", subject:$s, audiences:["api://AzureADTokenExchange"]}' > "$CRED_FILE"
        # A Windows az.exe can't read a Linux path; hand it the file's Windows path when it is one.
        CRED_ARG="$CRED_FILE"
        if command -v wslpath >/dev/null && [[ "$(command -v az)" == /mnt/* ]]; then
            CRED_ARG="$(wslpath -w "$CRED_FILE")"
        fi
        az ad app federated-credential create --id "$APP_ID" --parameters "@$CRED_ARG" -o none || die "could not add the federated credential."
        rm -f "$CRED_FILE"
    fi

    # ── 5. GitHub environment and its variables ───────────────────────────────────────────────────

    info "Configuring the GitHub 'production' environment (deployable from main only)..."
    gh api -X PUT "repos/$REPO/environments/production" --input - >/dev/null <<'EOF' || die "could not create the GitHub environment."
{ "deployment_branch_policy": { "protected_branches": false, "custom_branch_policies": true } }
EOF
    if ! gh api "repos/$REPO/environments/production/deployment-branch-policies" -q '.branch_policies[].name' 2>/dev/null | grep -qx main; then
        gh api -X POST "repos/$REPO/environments/production/deployment-branch-policies" -f name=main -f type=branch >/dev/null \
            || die "could not limit the environment to main."
    fi
    gh variable set AZURE_CLIENT_ID --env production --body "$APP_ID" -R "$REPO" >/dev/null || die "could not set AZURE_CLIENT_ID."
    gh variable set AZURE_TENANT_ID --env production --body "$TENANT_ID" -R "$REPO" >/dev/null || die "could not set AZURE_TENANT_ID."
    gh variable set AZURE_SUBSCRIPTION_ID --env production --body "$SUBSCRIPTION_ID" -R "$REPO" >/dev/null || die "could not set AZURE_SUBSCRIPTION_ID."
    # The same client id again at repository level. The deploy workflow decides whether Azure is set
    # up with a job-level `if: vars.AZURE_CLIENT_ID`, and a job-level if can't see environment
    # variables, so without this every push ran "Deploy (not configured)" and skipped Deploy. It is
    # an identifier, not a secret; sign-in still goes through the production environment, whose
    # federated credential is the only one Azure trusts.
    gh variable set AZURE_CLIENT_ID --body "$APP_ID" -R "$REPO" >/dev/null || die "could not set the repository's AZURE_CLIENT_ID."

    # ── 6. Protect main's history ─────────────────────────────────────────────────────────────────

    if ! gh api "repos/$REPO/rulesets" -q '.[].name' 2>/dev/null | grep -qx 'protect-main'; then
        info "Adding the protect-main ruleset (no force push, no deletion)..."
        gh api -X POST "repos/$REPO/rulesets" --input - >/dev/null <<'EOF' || warn "could not add the ruleset (it needs a public repo or a paid plan); protect main by hand."
{
  "name": "protect-main",
  "target": "branch",
  "enforcement": "active",
  "conditions": { "ref_name": { "include": ["refs/heads/main"], "exclude": [] } },
  "rules": [ { "type": "non_fast_forward" }, { "type": "deletion" } ]
}
EOF
    fi
else
    APP_ID="$(azq ad app list --display-name "$DEPLOY_APP_NAME" --query '[0].appId' -o tsv)"
    SP_ID="$([ -n "$APP_ID" ] && azq ad sp show --id "$APP_ID" --query id -o tsv)"
fi

# ── 7. Infrastructure ─────────────────────────────────────────────────────────────────────────────

common_params=(
    namePrefix="$AZURE_NAME_PREFIX"
    location="$AZURE_LOCATION"
    webAppName="$AZURE_WEB_APP"
    databaseName="$AZURE_SQL_DATABASE"
    sqlAdminGroupName="$AZURE_SQL_ADMIN_GROUP"
    sqlAdminGroupObjectId="$SQL_GROUP_ID"
    maintainerObjectId="$ME_ID"
    deployerPrincipalId="${SP_ID:-}"
)
[ "$HAS_FUNCTIONS" = true ] && common_params+=(functionsAppName="$AZURE_FUNCTIONS_APP")

deploy() {   # deploy <name> <params...>; prints the outputs JSON
    az deployment group create -g "$AZURE_RESOURCE_GROUP" -n "$1" -f infra/main.bicep \
        -p "${@:2}" --query properties.outputs -o json 2>/dev/null | tr -d '\r'
}

info "Deploying infra/main.bicep (pass 1: everything but the apps)..."
OUT="$(deploy "bootstrap-infra" "${common_params[@]}" deployApps=false)"
[ -n "$OUT" ] || die "the infrastructure deployment failed. See: az deployment group show -g $AZURE_RESOURCE_GROUP -n bootstrap-infra"
REGISTRY_NAME="$(jq -r .registryName.value <<<"$OUT")"
REGISTRY="$(jq -r .registryLoginServer.value <<<"$OUT")"
add_to_group "$(jq -r .webIdentityPrincipalId.value <<<"$OUT")" "the web app's identity"
[ "$HAS_FUNCTIONS" = true ] && add_to_group "$(jq -r .funcIdentityPrincipalId.value <<<"$OUT")" "the Functions app's identity"

# The image to run: what the app runs now, or a fresh build of HEAD when the app doesn't exist yet.
# Passing a placeholder would fail the first revision's probes; passing nothing on a re-run would
# roll production back to whatever this file last named.
image_for() {   # image_for <app> <image name> <dockerfile>
    local current
    current="$(azq containerapp show -n "$1" -g "$AZURE_RESOURCE_GROUP" --query 'properties.template.containers[0].image' -o tsv)"
    if [ -n "$current" ]; then echo "$current"; return 0; fi
    info "No $1 yet; building $2:$SHA in the registry (az acr build)..." >&2
    az acr build -r "$REGISTRY_NAME" -t "$2:$SHA" -f "$3" --build-arg "SOURCE_COMMIT=$SHA" . >&2 \
        || die "the image build failed."
    echo "$REGISTRY/$2:$SHA"
}
[ -n "$(git status --porcelain)" ] && warn "The working tree has uncommitted changes; a first image build includes them."

WEB_IMAGE="$(image_for "$AZURE_WEB_APP" "$AZURE_NAME_PREFIX-web" src/TemplateApp.UI/Dockerfile)"
app_params=(webImage="$WEB_IMAGE")
if [ "$HAS_FUNCTIONS" = true ]; then
    FUNC_IMAGE="$(image_for "$AZURE_FUNCTIONS_APP" "$AZURE_NAME_PREFIX-func" src/TemplateApp.Functions/Dockerfile)"
    app_params+=(functionsImage="$FUNC_IMAGE")
fi

info "Deploying infra/main.bicep (pass 2: the apps, on $WEB_IMAGE)..."
OUT="$(deploy "bootstrap-apps" "${common_params[@]}" deployApps=true "${app_params[@]}")"
[ -n "$OUT" ] || die "the app deployment failed. See: az deployment group show -g $AZURE_RESOURCE_GROUP -n bootstrap-apps"
FQDN="$(jq -r .webFqdn.value <<<"$OUT")"

echo ""
ok "Production is up: https://$FQDN"
echo -e "${C_DIM}  The first start applies every migration; give it a few minutes, then check:${C_OFF}"
echo -e "${C_DIM}    ./tools/verify-revision.sh $AZURE_WEB_APP $AZURE_RESOURCE_GROUP ${WEB_IMAGE##*:} --require-traffic${C_OFF}"
echo -e "${C_DIM}    curl -s https://$FQDN/health/version${C_OFF}"
echo -e "${C_DIM}  A new identity's SQL rights can take a few minutes to apply; a startup that fails to sign in to SQL retries.${C_OFF}"
if [ -z "${PRODUCTION_URL:-}" ]; then
    echo ""
    warn "Set PRODUCTION_URL=\"https://$FQDN\" in tools/project.conf (and commit it), so the deploy"
    warn "guard can refuse a deploy that would go backward."
fi
echo ""
echo "From now on a push to main deploys (./tools/worktree.sh ship)."
