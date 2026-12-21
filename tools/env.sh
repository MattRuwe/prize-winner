#!/usr/bin/env bash
#
# Ephemeral environments: a complete copy of the app in the cloud, made from code and thrown away
# in days, in the non-production subscription. For testing a risky change against a real deployment,
# a demo, or anything a laptop can't show. The guide is docs/dev/ephemeral-environments.md.
#
#   tools/env.sh up <name> --data seed|prod-copy [--days N] [--build prod|pr:<n>|<sha>]
#                                    A new environment, on production's build by default.
#                                    prod-copy reads production: your own login only, never a workflow
#   tools/env.sh deploy <name> [--build ...]   Another build; the data stays (web, then Functions)
#   tools/env.sh extend <name> --days N        Move the expiry
#   tools/env.sh down <name>                   Delete it: its group, logs and vault
#   tools/env.sh expire [--names]              Down everything past its date or whose PR closed
#                                              (--names: only list them, as JSON)
#   tools/env.sh list | status <name> | password <name> | logs <name> [web|func] [--follow]
#   tools/env.sh bootstrap                     Once: the non-production subscription's shared pieces
#
# After a failed up: down, then up.
#
# Every environment is deployed from infra/main.bicep, the same file as production, with
# environmentKind=ephemeral. Nothing here touches production except the reads in tools/env/lib.sh's
# az_prod_read and production's public /health/version; nothing calls `az` directly or runs
# `az account set`.
#
# up, deploy, down and bootstrap create or delete Azure resources: an agent asks first.

set -euo pipefail
# A failure inside $(...) stops the script too, not just the substitution.
shopt -s inherit_errexit

TOOLS="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$TOOLS/.." && pwd)"
ENV_HERE="$TOOLS/env"
# shellcheck source=tools/project.conf
source "$TOOLS/project.conf"
# shellcheck source=tools/env/config.sh
source "$ENV_HERE/config.sh"
# shellcheck source=tools/env/lib.sh
source "$ENV_HERE/lib.sh"

TEMPLATE="$ROOT/infra/main.bicep"
HAS_FUNCTIONS=false
[[ -d "$ROOT/src/TemplateApp.Functions" ]] && HAS_FUNCTIONS=true
TAG_KEY="ephemeral-env"

usage() { sed -n '3,24p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; }

env_group()   { echo "$ENV_GROUP_PREFIX-$1"; }
env_prefix()  { echo "$AZURE_NAME_PREFIX-$1"; }
web_app()     { echo "$(env_prefix "$1")-web"; }
func_app()    { echo "$(env_prefix "$1")-func"; }
group_id()    { echo "/subscriptions/$NONPROD_SUBSCRIPTION_ID/resourceGroups/$1"; }

# ----- Checks -------------------------------------------------------------------------------------

preflight() {
    need_tools az jq curl gh git
    local id
    id="$(az_ account show --query id -o tsv 2>/dev/null)" \
        || die "the CLI can't see subscription $NONPROD_SUBSCRIPTION_ID. Run 'az login'."
    [[ "$id" == "$NONPROD_SUBSCRIPTION_ID" ]] || die "expected subscription $NONPROD_SUBSCRIPTION_ID, got '$id'."
}

# 3-10 lowercase letters and digits, starting with a letter, and not a reserved word. Short because
# it becomes part of every resource name, and Container Apps names stop at 32 characters.
validate_name() {
    local name="${1:-}" reserved
    [[ "$name" =~ ^[a-z][a-z0-9]{2,9}$ ]] \
        || die "an environment name is 3-10 lowercase letters and digits, starting with a letter: '$name'."
    for reserved in "${RESERVED_NAMES[@]}"; do
        [[ "$name" != "$reserved" ]] || die "'$name' is reserved."
    done
    (( ${#AZURE_NAME_PREFIX} + 1 + ${#name} <= 27 )) \
        || die "'$AZURE_NAME_PREFIX-$name' is longer than 27 characters; use a shorter name."
}

# The group's tags as JSON, or nothing when it doesn't exist.
group_tags() { az_ group show --name "$(env_group "$1")" --query tags -o json 2>/dev/null || true; }
tag() { jq -r --arg k "$2" '.[$k] // ""' <<< "$1"; }

# Only an environment's own group, by its tag. down never deletes a group without it.
require_environment() {
    local name="$1" tags
    tags="$(group_tags "$name")"
    [[ -n "$tags" ]] || die "there's no environment named '$name' ($(env_group "$name") doesn't exist)."
    [[ "$(tag "$tags" "$TAG_KEY")" == "true" ]] \
        || die "$(env_group "$name") isn't tagged $TAG_KEY=true, so it isn't an environment; refusing."
    echo "$tags"
}

# In the workflow, a production copy only goes down. Anyone who can push a branch can dispatch the
# workflow, and a deploy there would put that branch's code next to real names and addresses.
refuse_prod_copy_in_workflow() {
    if in_workflow && [[ "$(tag "$2" data-mode)" == "prod-copy" ]]; then
        die "$1 is a production copy. The workflow only takes one down; $3 it from your own login (tools/env.sh $3 $1)."
    fi
}

# Every tag write merges. A replace would drop $TAG_KEY, and down, expire and the cap would stop
# seeing the environment.
merge_tags() {
    local group="$1"; shift
    az_ tag update --resource-id "$(group_id "$group")" --operation Merge --tags "$@" > /dev/null
}

environment_count() { az_ group list --tag "$TAG_KEY=true" --query 'length(@)' -o tsv; }

# The object id of whoever az is signed in as: the oid claim in its own access token. Microsoft Graph
# would say the same, but a workflow's service principal has no Graph permission to ask.
signed_in_object_id() {
    local token payload
    token="$(az_ account get-access-token --query accessToken -o tsv)"
    payload="$(cut -d. -f2 <<< "$token" | tr '_-' '/+')"
    while (( ${#payload} % 4 )); do payload+="="; done
    base64 -d <<< "$payload" 2> /dev/null | jq -r '.oid // empty' 2> /dev/null || true
}

# ----- Builds -------------------------------------------------------------------------------------

github_repo() { gh repo view --json nameWithOwner -q .nameWithOwner; }

# Production's build is what its /health/version reports: the process actually answering.
production_sha() {
    [[ -n "$PRODUCTION_URL" ]] || die "--build prod needs PRODUCTION_URL in tools/project.conf."
    local attempt sha
    for attempt in $(seq 1 12); do
        sha="$(curl -s --max-time 30 "${PRODUCTION_URL%/}/health/version" | jq -r '.sha // empty' 2>/dev/null || true)"
        if [[ "$sha" =~ ^[0-9a-f]{40}$ ]]; then echo "$sha"; return 0; fi
        sleep 10
    done
    die "couldn't read production's /health/version."
}

# resolve_build <prod|pr:<n>|<sha>>: the commit, resolved once so nothing moves under the build.
resolve_build() {
    local spec="$1" sha
    case "$spec" in
        prod) sha="$(production_sha)" ;;
        pr:*)
            local number="${spec#pr:}" state
            [[ "$number" =~ ^[0-9]+$ ]] || die "a PR is pr:<number>, not '$spec'."
            state="$(gh pr view "$number" --json state --jq .state)" || die "couldn't read PR #$number."
            [[ "$state" == "OPEN" ]] || die "PR #$number is $state."
            sha="$(gh pr view "$number" --json headRefOid --jq .headRefOid)"
            ;;
        *) sha="$spec" ;;
    esac
    [[ "$sha" =~ ^[0-9a-f]{40}$ ]] || die "a build is prod, pr:<number> or a 40-character commit SHA, not '$spec'."
    echo "$sha"
}

registry_of() { az_ acr list --resource-group "$(env_group "$1")" --query '[0].name' -o tsv; }
image_exists() { az_ acr repository show --name "$1" --image "$2" > /dev/null 2>&1; }

# ensure_images <name> <sha> <spec>: the images in the environment's own registry, tagged with the
# commit. Production's exact images when the build is production's; otherwise built from source in
# the registry (az acr build), from a clean export of that commit, never the working tree.
ensure_images() {
    local name="$1" sha="$2" spec="$3" registry repos=("$AZURE_NAME_PREFIX-web") repo
    [[ "$HAS_FUNCTIONS" == true ]] && repos+=("$AZURE_NAME_PREFIX-func")
    registry="$(registry_of "$name")"
    [[ -n "$registry" ]] || die "no registry in $(env_group "$name")."
    local missing=()
    for repo in "${repos[@]}"; do image_exists "$registry" "$repo:$sha" || missing+=("$repo"); done
    if [[ ${#missing[@]} -eq 0 ]]; then say "  images for ${sha:0:8} are in $registry"; return 0; fi

    if [[ "$spec" == "prod" && -n "$PROD_SUBSCRIPTION_ID" ]] && ! in_workflow; then
        local source_id
        source_id="$(az_prod_read acr list --resource-group "$AZURE_RESOURCE_GROUP" --query '[0].id' -o tsv)"
        if [[ -n "$source_id" ]]; then
            say "  importing production's images for ${sha:0:8}..."
            local imported=true
            for repo in "${missing[@]}"; do
                az_ acr import --name "$registry" --registry "$source_id" --source "$repo:$sha" --image "$repo:$sha" --force > /dev/null \
                    || { imported=false; break; }
            done
            [[ "$imported" == true ]] && return 0
            warn "  the import didn't work; building ${sha:0:8} from source instead."
        fi
    fi

    local src
    src="$(mktemp -d)"
    git -C "$ROOT" cat-file -e "$sha^{commit}" 2>/dev/null || git -C "$ROOT" fetch --quiet origin "$sha" \
        || die "commit $sha isn't here and couldn't be fetched."
    git -C "$ROOT" archive "$sha" | tar -x -C "$src"
    for repo in "${missing[@]}"; do
        local dockerfile="src/TemplateApp.UI/Dockerfile"
        [[ "$repo" == *-func ]] && dockerfile="src/TemplateApp.Functions/Dockerfile"
        say "  building $repo:${sha:0:8} in $registry (several minutes)..."
        ( cd "$src" && az_ acr build --registry "$registry" --image "$repo:$sha" --file "$dockerfile" \
            --build-arg "SOURCE_COMMIT=$sha" "$(az_path "$src")" > /dev/null ) \
            || { rm -rf "$src"; die "the build of $repo failed."; }
    done
    rm -rf "$src"
}

# ----- Deployments --------------------------------------------------------------------------------

# deploy_infra <name> <tags json> <deployApps true|false> [webImage funcImage]
# infra/main.bicep, ephemeral. Retries the apps twice, two minutes apart, when provisioning fails on
# the vault or the registry: a role that hasn't propagated yet fails a revision outright.
deploy_infra() {
    local name="$1" tags="$2" apps="$3" web_image="${4:-}" func_image="${5:-}"
    local deployer="" me
    me="$(signed_in_object_id)"
    [[ "$(az_ account show --query user.type -o tsv)" == "servicePrincipal" ]] && deployer="$me"
    # A parameters file, not key=value arguments: the Windows az from WSL mangles the double quotes
    # in an inline JSON array.
    local params="$PRIVATE_DIR/parameters-$apps.json"
    jq -n --arg prefix "$(env_prefix "$name")" --arg location "$LOCATION" --arg web "$(web_app "$name")" \
          --arg db "$AZURE_SQL_DATABASE" --arg sqlGroupName "$NONPROD_SQL_ADMIN_GROUP" \
          --arg sqlGroup "$(tag "$tags" sql-admin-group)" --arg maintainer "$(tag "$tags" maintainer)" \
          --arg deployer "$deployer" --argjson apps "$apps" \
          --arg email "$(tag "$tags" admin-email)" --arg banner "$(banner_text "$name" "$tags")" \
          --arg func "$(func_app "$name")" --arg hasFunctions "$HAS_FUNCTIONS" \
          --arg webImage "$web_image" --arg funcImage "$func_image" '
        def v($x): {value: $x};
        {"$schema": "https://schema.management.azure.com/schemas/2019-04-01/deploymentParameters.json#",
         contentVersion: "1.0.0.0",
         parameters: ({
            namePrefix: v($prefix), location: v($location), environmentKind: v("ephemeral"),
            webAppName: v($web), databaseName: v($db),
            sqlAdminGroupName: v($sqlGroupName), sqlAdminGroupObjectId: v($sqlGroup),
            maintainerObjectId: v($maintainer), deployerPrincipalId: v($deployer), deployApps: v($apps),
            webExtraSettings: v([
                {name: "ASPNETCORE_ENVIRONMENT", value: "Staging"},
                {name: "Seed__AdminEmail", value: $email},
                {name: "EnvironmentBanner__Text", value: $banner}])}
          + (if $webImage != "" then {webImage: v($webImage)} else {} end)
          + (if $hasFunctions == "true" then {functionsAppName: v($func)} else {} end)
          + (if $hasFunctions == "true" and $funcImage != "" then {functionsImage: v($funcImage)} else {} end))}' > "$params"
    local attempt error out
    for attempt in 1 2 3; do
        if out="$(az_ deployment group create --resource-group "$(env_group "$name")" --name "env-$apps" \
                --template-file "$(az_path "$TEMPLATE")" --parameters "$(az_file "$params")" \
                --query properties.outputs -o json 2>"$PRIVATE_DIR/deploy.err")"; then
            echo "$out"
            return 0
        fi
        error="$(cat "$PRIVATE_DIR/deploy.err")"
        if [[ "$apps" == true ]] && (( attempt < 3 )) && grep -qiE 'vault|registry|azurecr|unauthorized|pull' <<< "$error"; then
            warn "  provisioning failed on the vault or the registry (roles still propagating?); trying again in 2 minutes."
            sleep 120
            continue
        fi
        echo "$error" >&2
        die "the deployment failed. After a failed up: down, then up."
    done
}

# The yellow banner every page shows, naming the environment and its expiry.
banner_text() {
    local name="$1" tags="$2" expires mode
    expires="$(tag "$tags" expires)"; mode="$(tag "$tags" data-mode)"
    case "$mode" in
        prod-copy) echo "Test environment $name - production copy from $(tag "$tags" exported) - expires $expires" ;;
        *) echo "Test environment $name - seed data - expires $expires" ;;
    esac
}

# A private directory for intermediate files, gone when the script exits however it exits.
PRIVATE_DIR="$(mktemp -d)"
chmod 700 "$PRIVATE_DIR"
on_exit() {
    if declare -F copy_cleanup > /dev/null; then copy_cleanup; fi
    rm -rf "$PRIVATE_DIR"
}
trap on_exit EXIT

# Waits on the web app's own address for readiness and this build, then verifies the revision.
wait_for_web() {
    local name="$1" sha="$2" url attempt served=""
    url="https://$(az_ containerapp show --name "$(web_app "$name")" --resource-group "$(env_group "$name")" \
        --query properties.configuration.ingress.fqdn -o tsv)"
    say "  waiting for $url (a first start runs every migration and the seed)..."
    for attempt in $(seq 1 66); do
        if [[ "$(curl -s -o /dev/null -w '%{http_code}' --max-time 20 "$url/health/ready" || true)" == "200" ]]; then
            served="$(curl -s --max-time 20 "$url/health/version" | jq -r '.sha // empty' 2>/dev/null || true)"
            [[ "$served" == "$sha" ]] && break
        fi
        sleep 10
    done
    [[ "$served" == "$sha" ]] || die "$url didn't serve ${sha:0:8} within 11 minutes (it serves '${served:-nothing}'). See: tools/env.sh logs $name web"
    VERIFY_REVISION_ATTEMPTS=66 "$TOOLS/verify-revision.sh" "$(web_app "$name")" "$(env_group "$name")" "$sha" \
        --require-traffic --subscription "$NONPROD_SUBSCRIPTION_ID" > /dev/null \
        || die "the web revision didn't verify. See: tools/env.sh logs $name web"
    ok "  web serves ${sha:0:8}: $url"
}

wait_for_functions() {
    local name="$1" sha="$2"
    [[ "$HAS_FUNCTIONS" == true ]] || return 0
    VERIFY_REVISION_ATTEMPTS=30 "$TOOLS/verify-revision.sh" "$(func_app "$name")" "$(env_group "$name")" "$sha" \
        --subscription "$NONPROD_SUBSCRIPTION_ID" > /dev/null \
        || die "the Functions revision didn't verify. See: tools/env.sh logs $name func"
    ok "  Functions runs ${sha:0:8}"
}

# add_to_sql_group <group id> <principal id> <label>
add_to_sql_group() {
    if [[ "$(az_ ad group member check --group "$1" --member-id "$2" --query value -o tsv 2>/dev/null)" != true ]]; then
        az_ ad group member add --group "$1" --member-id "$2" > /dev/null \
            || die "couldn't add $3 to $NONPROD_SQL_ADMIN_GROUP."
    fi
}

# set_secret <vault> <name> <value>: from a file, never the command line. Retries for a minute: the
# vault role the deployment just gave can take that long to apply.
set_secret() {
    local file="$PRIVATE_DIR/secret" attempt
    ( umask 077; printf '%s' "$3" > "$file" )
    for attempt in $(seq 1 12); do
        if az_ keyvault secret set --vault-name "$1" --name "$2" --file "$(az_path "$file")" > /dev/null 2>&1; then
            rm -f "$file"; return 0
        fi
        sleep 10
    done
    rm -f "$file"
    die "couldn't write $2 to $1."
}

vault_of() { az_ keyvault list --resource-group "$(env_group "$1")" --query '[0].name' -o tsv; }

# ----- Commands -----------------------------------------------------------------------------------

env_up() {
    local name="${1:-}"; shift || true
    local data="" days="" build="prod"
    while [[ $# -gt 0 ]]; do
        case "$1" in
            --data) data="${2:-}"; shift 2 ;;
            --days) days="${2:-}"; shift 2 ;;
            --build) build="${2:-}"; shift 2 ;;
            *) die "usage: tools/env.sh up <name> --data seed|prod-copy [--days N] [--build prod|pr:<n>|<sha>]" ;;
        esac
    done
    validate_name "$name"
    # An up adds the environment's identities to the SQL admin group, a Microsoft Graph write. The
    # workflow's identity has no Graph permission on purpose: one that can change group membership
    # could add itself to production's SQL admin group.
    in_workflow && die "up runs from your own login, not the workflow (it changes Entra group membership)."
    case "$data" in
        seed) [[ "$build" == pr:* ]] && days="${days:-$DEFAULT_DAYS_PR}"; days="${days:-$DEFAULT_DAYS_SEED}" ;;
        prod-copy) days="${days:-$DEFAULT_DAYS_PROD_COPY}" ;;
        *) die "--data is required: seed or prod-copy." ;;
    esac
    [[ "$days" =~ ^[0-9]{1,2}$ && "$days" -ge 1 ]] || die "--days is 1-99, not '$days'."
    if [[ "$data" == "prod-copy" ]] && (( days > MAX_DAYS_PROD_COPY )); then
        die "a production copy can't live past $MAX_DAYS_PROD_COPY days."
    fi
    preflight

    local group; group="$(env_group "$name")"
    step "[1/6] Checks"
    local count; count="$(environment_count)"
    (( count < MAX_ENVIRONMENTS )) || die "$count environments are running; the cap is $MAX_ENVIRONMENTS. Take one down first."
    local sha; sha="$(resolve_build "$build")"
    say "  build ${sha:0:8} ($build), $count of $MAX_ENVIRONMENTS environments running"
    local sql_group me
    sql_group="$(az_ ad group list --display-name "$NONPROD_SQL_ADMIN_GROUP" --query '[0].id' -o tsv)"
    [[ -n "$sql_group" ]] || die "no Entra group $NONPROD_SQL_ADMIN_GROUP. Run: tools/env.sh bootstrap"
    me="$(signed_in_object_id)"
    if [[ "$data" == "prod-copy" ]]; then
        # shellcheck source=tools/env/prod-copy.sh
        source "$ENV_HERE/prod-copy.sh"
        prod_copy_checks
    fi

    # Checked right before the group is created, and the group is created before any slow step: a
    # repeat up would rewrite the tags, the password and the data.
    step "[2/6] Group $group"
    [[ "$(az_ group exists --name "$group")" == "false" ]] \
        || die "$group already exists. An environment is never brought up twice; take it down first."
    local created expires who
    created="$(date -u +%F)"; expires="$(date -u -d "+$days days" +%F)"
    who="$(az_ account show --query user.name -o tsv)"
    local tags=("$TAG_KEY=true" "env-name=$name" "data-mode=$data" "created=$created" "expires=$expires"
                "created-by=$who" "build-pending=$sha" "sql-admin-group=$sql_group" "maintainer=$me"
                "admin-email=admin@$name.invalid")
    [[ "$build" == pr:* ]] && tags+=("pr=${build#pr:}")
    az_ group create --name "$group" --location "$LOCATION" --tags "${tags[@]}" > /dev/null
    ok "  created, expires $expires"

    step "[3/6] Infrastructure: identities, registry, SQL, storage, vault, logs (several minutes)"
    local out; out="$(deploy_infra "$name" "$(group_tags "$name")" false)"
    add_to_sql_group "$sql_group" "$(jq -r .webIdentityPrincipalId.value <<< "$out")" "the web identity"
    [[ "$HAS_FUNCTIONS" == true ]] && add_to_sql_group "$sql_group" "$(jq -r .funcIdentityPrincipalId.value <<< "$out")" "the Functions identity"
    add_to_sql_group "$sql_group" "$me" "you"
    local password; password="$(generate_password 20)"
    set_secret "$(jq -r .keyVaultName.value <<< "$out")" "Seed--AdminPassword" "$password"
    ok "  done"

    step "[4/6] Images"
    ensure_images "$name" "$sha" "$build"

    if [[ "$data" == "prod-copy" ]]; then
        step "[4b/6] Production's database: export, scrub locally, verify, import"
        copy_database "$name" "$password" "$(jq -r .sqlServerName.value <<< "$out")" "$(jq -r .sqlServerFqdn.value <<< "$out")"
        merge_tags "$group" "scrubbed=$(date -u +%F)" "exported=$(date -u +%F)"
        ok "  scrubbed, verified and imported"
    fi

    local registry; registry="$(jq -r .registryLoginServer.value <<< "$out")"
    step "[5/6] Apps"
    deploy_infra "$name" "$(group_tags "$name")" true "$registry/$AZURE_NAME_PREFIX-web:$sha" "$registry/$AZURE_NAME_PREFIX-func:$sha" > /dev/null
    wait_for_web "$name" "$sha"
    wait_for_functions "$name" "$sha"
    merge_tags "$group" "build-sha=$sha"

    step "[6/6] Done"
    summary "$name"
}

env_deploy() {
    local name="${1:-}"; shift || true
    local build="prod"
    while [[ $# -gt 0 ]]; do
        case "$1" in
            --build) build="${2:-}"; shift 2 ;;
            *) die "usage: tools/env.sh deploy <name> [--build prod|pr:<n>|<sha>]" ;;
        esac
    done
    validate_name "$name"
    preflight
    local tags; tags="$(require_environment "$name")"
    refuse_prod_copy_in_workflow "$name" "$tags" deploy
    # A production copy runs nothing until its scrub verified.
    if [[ "$(tag "$tags" data-mode)" == "prod-copy" && -z "$(tag "$tags" scrubbed)" ]]; then
        die "$name is a production copy without a scrubbed tag; it runs nothing. down, then up."
    fi
    local sha; sha="$(resolve_build "$build")"
    step "Deploying ${sha:0:8} to $name"
    # Before anything moves, so a purge keeps these images even if this stops halfway.
    merge_tags "$(env_group "$name")" "build-pending=$sha"
    ensure_images "$name" "$sha" "$build"
    local registry; registry="$(az_ acr show --name "$(registry_of "$name")" --query loginServer -o tsv)"
    deploy_infra "$name" "$(group_tags "$name")" true "$registry/$AZURE_NAME_PREFIX-web:$sha" "$registry/$AZURE_NAME_PREFIX-func:$sha" > /dev/null
    wait_for_web "$name" "$sha"
    wait_for_functions "$name" "$sha"
    merge_tags "$(env_group "$name")" "build-sha=$sha"
    ok "$name runs ${sha:0:8}."
}

env_extend() {
    local name="${1:-}" days=""
    shift || true
    [[ "${1:-}" == "--days" ]] && days="${2:-}"
    validate_name "$name"
    [[ "$days" =~ ^[0-9]{1,2}$ && "$days" -ge 1 ]] || die "usage: tools/env.sh extend <name> --days N"
    preflight
    local tags expires; tags="$(require_environment "$name")"
    refuse_prod_copy_in_workflow "$name" "$tags" extend
    expires="$(date -u -d "+$days days" +%F)"
    if [[ "$(tag "$tags" data-mode)" == "prod-copy" ]]; then
        local limit; limit="$(date -u -d "$(tag "$tags" created) +$MAX_DAYS_PROD_COPY days" +%F)"
        [[ ! "$expires" > "$limit" ]] || die "a production copy can't live past $MAX_DAYS_PROD_COPY days ($limit)."
    fi
    merge_tags "$(env_group "$name")" "expires=$expires"
    ok "$name now expires $expires. (The banner shows the new date after the next deploy.)"
}

env_down() {
    local name="${1:-}"
    validate_name "$name"
    preflight
    local group vault workspace
    require_environment "$name" > /dev/null
    group="$(env_group "$name")"
    step "Taking $name down"
    vault="$(vault_of "$name")"
    # The workspace for good, before the group: a group delete only soft-deletes it for 14 days, and
    # an up of the same name in that window would recover it, data included.
    for workspace in $(az_ monitor log-analytics workspace list --resource-group "$group" --query '[].name' -o tsv 2>/dev/null); do
        az_ monitor log-analytics workspace delete --resource-group "$group" --workspace-name "$workspace" --force true --yes > /dev/null
    done
    say "  logs deleted"
    # Deleting a group also deletes its identities, and Entra drops their group memberships with them.
    az_ group delete --name "$group" --yes
    say "  group deleted"
    # Ephemeral vaults have no purge protection, so the name can be reused at once.
    if [[ -n "$vault" && "$(az_ keyvault list-deleted --query "[?name=='$vault'] | length(@)" -o tsv)" != "0" ]]; then
        az_ keyvault purge --name "$vault" --location "$LOCATION" > /dev/null
    fi
    say "  vault purged"
    ok "$name is gone."
}

# What expire takes down, one "<name><tab><reason>" line each: every environment past its date, and
# every PR environment whose PR is no longer open. A PR lookup that fails for any reason means KEEP,
# or one bad token would delete them all.
expire_candidates() {
    local today rows row name expires pr state
    today="$(date -u +%F)"
    rows="$(az_ group list --tag "$TAG_KEY=true" --query '[].tags' -o json)"
    while IFS= read -r row; do
        [[ -n "$row" ]] || continue
        name="$(tag "$row" env-name)"; expires="$(tag "$row" expires)"; pr="$(tag "$row" pr)"
        if [[ -n "$expires" && "$expires" < "$today" ]]; then
            printf '%s\t%s\n' "$name" "expired $expires"
        elif [[ -n "$pr" ]]; then
            state="$(gh pr view "$pr" --json state --jq .state < /dev/null 2>/dev/null || echo UNKNOWN)"
            if [[ "$state" == "MERGED" || "$state" == "CLOSED" ]]; then
                printf '%s\t%s\n' "$name" "PR #$pr is ${state,,}"
            fi
        fi
    done < <(jq -c '.[]' <<< "$rows")
}

# expire [--names]: take down every candidate, or with --names only print them as a JSON array (the
# nightly workflow takes each down in a job of its own: a GitHub login lasts about an hour, and one
# down can take half of that).
env_expire() {
    preflight
    local candidates name reason
    # Captured first, so a failed az call stops the script instead of looking like nothing to do.
    candidates="$(expire_candidates)"
    if [[ "${1:-}" == "--names" ]]; then
        cut -f1 <<< "$candidates" | jq -Rnc '[inputs | select(length > 0)]'
        return 0
    fi
    [[ -n "$candidates" ]] || { say "Nothing to take down."; return 0; }
    while IFS=$'\t' read -r name reason; do
        [[ -n "$name" ]] || continue
        say "$name: $reason."
        ( env_down "$name" < /dev/null ) || warn "taking $name down failed; the next run tries again."
    done <<< "$candidates"
}

env_list() {
    preflight
    local today rows
    today="$(date -u +%F)"
    rows="$(az_ group list --tag "$TAG_KEY=true" --query '[].tags' -o json)"
    if [[ "$(jq length <<< "$rows")" == "0" ]]; then say "No environments."; return 0; fi
    jq -r --arg today "$today" '
        (["NAME", "DATA", "BUILD", "CREATED", "EXPIRES", "PR", ""] | @tsv),
        (.[] | [.["env-name"], .["data-mode"], ((.["build-sha"] // "")[0:8]), .created, .expires, (.pr // ""),
                (if .expires < $today then "PAST ITS DATE: tools/env.sh expire" else "" end)] | @tsv)' <<< "$rows" \
        | column -t -s $'\t'
}

env_status() {
    local name="${1:-}"
    validate_name "$name"
    preflight
    local tags app fqdn; tags="$(require_environment "$name")"
    jq -r 'to_entries | sort_by(.key)[] | "  \(.key): \(.value)"' <<< "$tags"
    for app in "$(web_app "$name")" "$(func_app "$name")"; do
        az_ containerapp revision list --name "$app" --resource-group "$(env_group "$name")" \
            --query "sort_by([],&properties.createdTime)[-1].{app:'$app', revision:name, state:properties.runningState, replicas:properties.replicas}" \
            -o tsv 2>/dev/null | sed 's/^/  /' || true
    done
    fqdn="$(az_ containerapp show --name "$(web_app "$name")" --resource-group "$(env_group "$name")" \
        --query properties.configuration.ingress.fqdn -o tsv 2>/dev/null || true)"
    [[ -z "$fqdn" ]] || say "  https://$fqdn  /health/version: $(curl -s --max-time 30 "https://$fqdn/health/version" || echo unreachable)"
}

env_password() {
    local name="${1:-}"
    validate_name "$name"
    preflight
    require_environment "$name" > /dev/null
    az_ keyvault secret show --vault-name "$(vault_of "$name")" --name Seed--AdminPassword --query value -o tsv
}

env_logs() {
    local name="${1:-}" which="web" follow=()
    shift || true
    while [[ $# -gt 0 ]]; do
        case "$1" in
            web|func) which="$1"; shift ;;
            --follow) follow=(--follow); shift ;;
            *) die "usage: tools/env.sh logs <name> [web|func] [--follow]" ;;
        esac
    done
    validate_name "$name"
    preflight
    require_environment "$name" > /dev/null
    local app; app="$(web_app "$name")"; [[ "$which" == func ]] && app="$(func_app "$name")"
    az_ containerapp logs show --name "$app" --resource-group "$(env_group "$name")" \
        --type console --tail 200 --format text "${follow[@]}"
}

summary() {
    local name="$1" tags fqdn
    tags="$(group_tags "$name")"
    fqdn="$(az_ containerapp show --name "$(web_app "$name")" --resource-group "$(env_group "$name")" \
        --query properties.configuration.ingress.fqdn -o tsv)"
    ok "$name is up."
    say "  Address:  https://$fqdn"
    say "  Build:    $(tag "$tags" build-sha)"
    say "  Expires:  $(tag "$tags" expires) (UTC); tools/env.sh extend $name --days N"
    if [[ "$(tag "$tags" data-mode)" == "prod-copy" ]]; then
        say "  Logins:   every administrator, with production's email and the environment's password."
        say "            Every other login's password was cleared by the scrub."
    else
        say "  Login:    $(tag "$tags" admin-email)"
    fi
    if in_workflow; then say "  Password: tools/env.sh password $name"; else say "  Password: $(env_password "$name")"; fi
}

# Once per non-production subscription: the SQL admin group, and the identity the workflow signs in
# as (OIDC, environment `nonprod`, main only).
env_bootstrap() {
    in_workflow && die "bootstrap runs from your own login."
    preflight
    local repo me group app sp
    repo="$(github_repo)" || die "no GitHub repo for this checkout."
    me="$(signed_in_object_id)"
    group="$(az_ ad group list --display-name "$NONPROD_SQL_ADMIN_GROUP" --query '[0].id' -o tsv)"
    if [[ -z "$group" ]]; then
        step "Creating Entra group $NONPROD_SQL_ADMIN_GROUP"
        group="$(az_ ad group create --display-name "$NONPROD_SQL_ADMIN_GROUP" --mail-nickname "$NONPROD_SQL_ADMIN_GROUP" --query id -o tsv)"
    fi
    add_to_sql_group "$group" "$me" "you"

    app="$(az_ ad app list --display-name "$WORKFLOW_APP_NAME" --query '[0].appId' -o tsv)"
    if [[ -z "$app" ]]; then
        step "Creating app registration $WORKFLOW_APP_NAME"
        app="$(az_ ad app create --display-name "$WORKFLOW_APP_NAME" --query appId -o tsv)"
    fi
    sp="$(az_ ad sp show --id "$app" --query id -o tsv 2>/dev/null || true)"
    [[ -n "$sp" ]] || sp="$(az_ ad sp create --id "$app" --query id -o tsv)"
    local subject="repo:$repo:environment:$GITHUB_ENVIRONMENT"
    if [[ -z "$(az_ ad app federated-credential list --id "$app" --query "[?subject=='$subject'].name" -o tsv)" ]]; then
        jq -n --arg s "$subject" '{name:"github-nonprod", issuer:"https://token.actions.githubusercontent.com", subject:$s, audiences:["api://AzureADTokenExchange"]}' > "$PRIVATE_DIR/cred.json"
        az_ ad app federated-credential create --id "$app" --parameters "$(az_file "$PRIVATE_DIR/cred.json")" > /dev/null
    fi
    # Contributor to deploy and delete environments; Role Based Access Control Administrator because
    # every deployment of main.bicep re-declares its role assignments. Both on the NON-production
    # subscription only. No Microsoft Graph permission (see env_up).
    local scope="/subscriptions/$NONPROD_SUBSCRIPTION_ID" role
    for role in "Contributor" "Role Based Access Control Administrator"; do
        if [[ -z "$(az_ role assignment list --assignee "$sp" --scope "$scope" --role "$role" --query '[0].id' -o tsv)" ]]; then
            az_ role assignment create --assignee-object-id "$sp" --assignee-principal-type ServicePrincipal \
                --role "$role" --scope "$scope" > /dev/null
        fi
    done
    step "Configuring the GitHub '$GITHUB_ENVIRONMENT' environment (main only)"
    gh api -X PUT "repos/$repo/environments/$GITHUB_ENVIRONMENT" --input - > /dev/null <<'EOF'
{ "deployment_branch_policy": { "protected_branches": false, "custom_branch_policies": true } }
EOF
    gh api "repos/$repo/environments/$GITHUB_ENVIRONMENT/deployment-branch-policies" -q '.branch_policies[].name' 2>/dev/null | grep -qx main \
        || gh api -X POST "repos/$repo/environments/$GITHUB_ENVIRONMENT/deployment-branch-policies" -f name=main -f type=branch > /dev/null
    gh variable set AZURE_CLIENT_ID --env "$GITHUB_ENVIRONMENT" --body "$app" > /dev/null
    gh variable set AZURE_TENANT_ID --env "$GITHUB_ENVIRONMENT" --body "$(az_ account show --query tenantId -o tsv)" > /dev/null
    gh variable set AZURE_SUBSCRIPTION_ID --env "$GITHUB_ENVIRONMENT" --body "$NONPROD_SUBSCRIPTION_ID" > /dev/null
    ok "Bootstrapped. Next: tools/env.sh up <name> --data seed"
}

# Sourced by tools/env/tests for its functions only; run nothing.
(return 0 2>/dev/null) && return 0

case "${1:-}" in
    up|deploy|extend|down|expire|list|status|password|logs|bootstrap)
        command="$1"; shift
        "env_$command" "$@"
        ;;
    ""|-h|--help|help) usage ;;
    *) usage >&2; die "unknown command '$1'" ;;
esac
