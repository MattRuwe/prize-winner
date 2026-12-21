# shellcheck shell=bash disable=SC2034
# Settings for tools/env.sh, the ephemeral environments. Sourced, never run.
#
# Everything here is an identifier, not a secret. Change a value here, never inline in a script.
# tools/project.conf is read first, so the production names are available too.

# The non-production subscription: every environment lives here, and nothing here ever touches
# another subscription. Use a subscription of its own, not production's: a test environment that can
# reach production's resources is one typo from changing them. Required; `tools/env.sh bootstrap`
# refuses until it's set.
NONPROD_SUBSCRIPTION_ID=""

# Production's subscription, for a production copy's read-only export and `--build prod`'s image
# import. Nothing else reads production. Required only for those.
PROD_SUBSCRIPTION_ID=""

LOCATION="${AZURE_LOCATION:-centralus}"

# Each environment is its own resource group, <prefix>-env-<name>, deployed from the same
# infra/main.bicep as production (environmentKind=ephemeral). Teardown deletes that group.
ENV_GROUP_PREFIX="${AZURE_NAME_PREFIX}-env"

# The Entra group that administers every environment's Azure SQL. Separate from production's on
# purpose: an environment's identities must never be able to sign in to production's database.
NONPROD_SQL_ADMIN_GROUP="${AZURE_NAME_PREFIX}-nonprod-sql-admins"

# At most this many at once (each costs ~$1-2 a day while it exists).
MAX_ENVIRONMENTS=5

# Expiry. Every night the workflow takes down everything past its date, and every PR environment
# whose PR is no longer open.
DEFAULT_DAYS_SEED=3
DEFAULT_DAYS_PR=7
DEFAULT_DAYS_PROD_COPY=3
MAX_DAYS_PROD_COPY=7

# The GitHub side: the `nonprod` environment (main only) and the identity its jobs sign in as.
GITHUB_ENVIRONMENT="nonprod"
WORKFLOW_APP_NAME="${AZURE_NAME_PREFIX}-github-nonprod"

# The SQL Server image whose sqlcmd and engine the production copy's local scrub uses. Local dev
# already pulls it.
SQL_IMAGE="mcr.microsoft.com/mssql/server:2022-latest"

# Names nobody may give an environment.
RESERVED_NAMES=(prod production main shared nonprod)
