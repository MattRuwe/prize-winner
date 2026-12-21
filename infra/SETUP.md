# Production Setup

> Read this once, before the first deploy, and again when changing `infra/main.bicep`.

Production is one Azure resource group holding everything `infra/main.bicep` declares: Log
Analytics and Application Insights, a container registry, Azure SQL (Entra-only), a storage
account (no shared keys), a Key Vault, a Container Apps environment, the web app, and the Functions
app if the project has one. GitHub Actions deploys to it with OIDC. No Azure secret is stored in
GitHub, and no password exists for the database.

## First Time

1. **Pick the names.** Edit the Production section of `tools/project.conf` (resource group,
   location, app names, database, SQL admin group). They can't change after the first bootstrap
   without recreating resources.
2. **Push the repo to GitHub** (`gh repo create --private --source . --push`). The bootstrap reads
   the repo from the `origin` remote, and the federated credential names it.
3. **Sign in:** `az login` (to the subscription you want; `az account set -s <id>` to switch) and
   `gh auth login`. You need Owner on the subscription (or on a pre-created resource group), and
   the right to create Entra groups and app registrations in the tenant.
4. **Preview:** `./tools/azure-bootstrap.sh --plan`.
5. **Run it:** `./tools/azure-bootstrap.sh`. It creates the resource group, the SQL admin group, the
   deploy identity and its federated credential, the GitHub `production` environment (main only)
   with its three variables, a ruleset protecting main, and then the infrastructure in two passes:
   without the apps, then (after building the first images with `az acr build`) with them.
6. **Set `PRODUCTION_URL`** in `tools/project.conf` to the URL it prints, and commit it. The deploy
   guard (`tools/require-current-commit.sh`) reads it to refuse a deploy that would go backward.
7. **Check it:** `curl -s https://<fqdn>/health/version` names the commit that is running.

From then on a push to main deploys (`./tools/worktree.sh ship`). The bootstrap is not part of a
deploy; re-run it only when `infra/main.bicep` changes (`./tools/azure-bootstrap.sh --infra`).

## How the Pieces Authenticate

| Who | To what | How |
| --- | --- | --- |
| GitHub Actions (`production` environment only) | the resource group, the registry | OIDC federated credential on the `<prefix>-github-deploy` app: Contributor on the group, AcrPush |
| Web app, Functions app | Azure SQL | its user-assigned managed identity is in the SQL admin Entra group; the connection string says `Authentication=Active Directory Managed Identity` |
| Web app, Functions app | storage, Key Vault, registry | the same identity: blob/queue data roles, Key Vault Secrets User, AcrPull |
| You | Azure SQL | your Entra account, in the SQL admin group (`tools/backup-prod.sh` signs in this way) |
| You | Key Vault secrets | Key Vault Secrets Officer (Owner doesn't include data actions on an RBAC vault) |

**User-assigned, not system-assigned, identities.** A system-assigned identity is born with its
app, so its AcrPull assignment can't exist before the app's first image pull. User-assigned
identities are created first and given their roles first.

**A new identity's SQL rights take a few minutes.** The very first start of the web app can fail to
sign in to SQL while group membership propagates; Container Apps restarts it, and it comes up.

## App Settings Azure Provides

The connection names match the AppHost's resource names, so the same code reads them locally
(Aspire injects them) and in Azure (`infra/main.bicep` sets them):

| Setting | Value |
| --- | --- |
| `ConnectionStrings__DefaultConnection` | Azure SQL, managed identity auth |
| `ConnectionStrings__blobs` | the blob service URI (identity auth) |
| `ConnectionStrings__queues` | the queue service URI (identity auth) |
| `AZURE_CLIENT_ID` | the app's managed identity, for `DefaultAzureCredential` |
| `KeyVault__VaultUri` | the vault; its secrets load as configuration (`Section--Key`) |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | telemetry |
| `DataProtection__BlobContainerUri` | the web app's key ring, so sign-ins survive a new revision |
| `App__BaseUrl` | `https://<app>.<environment domain>`; links in emails and texts are built on it |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true`: ingress terminates TLS |

A third-party API key goes in Key Vault: `az keyvault secret set --vault-name <vault> -n Section--Key --value ...`.

## Costs to Know

- Azure SQL Basic (5 DTU) is the default `sqlSkuName`; S0 (10 DTU) is a common first step up.
- The web app keeps one replica warm (`webMinReplicas = 1`). Zero saves money, but a cold start
  takes ~30 s, and a webhook sender that gives up after ~15 s loses whatever arrives meanwhile:
  TurfHand lost inbound texts that way, with no trace in any log.
- Log ingestion is billed per GB. EF Core's per-statement logs are turned down to Warning for that
  reason. Set a daily cap in `modules/monitoring.bicep` only well above a normal day: when the cap is
  hit, logging stops until the next day.

## Changing the Infrastructure

Edit `infra/main.bicep` or a module, check it with `az bicep build --file infra/main.bicep`, preview
with `./tools/azure-bootstrap.sh --plan`, and apply with `./tools/azure-bootstrap.sh --infra`.

**`--plan` previews everything but the apps.** Before `--infra` on a project whose apps exist, run a
what-if with the apps too: the same parameters as the bootstrap's second pass (`deployApps=true`
and the running images), and read every change to `containerApps/*` before applying. A project
built on this template once ran `--infra` with custom domains that `main.bicep` did not declare;
the redeploy removed both, and the site answered Cloudflare error 525 for three minutes.

**Everything the portal or the CLI adds to an app must be in `main.bicep` too**, or the next
`--infra` takes it away: custom domains and their certificates (`webCustomDomains`), IP
restrictions (`webAllowedIpRanges`), extra settings. A managed certificate is issued once by
`az containerapp hostname bind --validation-method TXT`; record its name in `webCustomDomains`. The
bootstrap passes the images that are running, so applying infrastructure never changes the code
that runs. Never hand-edit production in the portal: the next bootstrap reverts it, and a file
that no longer describes production is worse than none (TurfHand's `main.bicep` drifted that way
and had to be retired as a deployment source).
