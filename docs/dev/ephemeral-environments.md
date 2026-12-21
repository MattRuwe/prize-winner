# Ephemeral Environments

> Read this before bringing up, deploying to or taking down a cloud test environment, or when
> changing `tools/env.sh`, `tools/env/` or `.github/workflows/ephemeral-env.yml`.

A complete copy of the app in the cloud, made from code and thrown away in days: for testing a risky
change against a real deployment, a demo, a production-data migration rehearsal, or anything a
laptop can't show. Each environment is its own resource group, `<prefix>-env-<name>`, in the
**non-production subscription**, deployed from the same `infra/main.bicep` as production with
`environmentKind=ephemeral`. Teardown deletes the group.

## Setup, Once

1. Pick a non-production subscription (never production's: a test environment that can reach
   production's resources is one typo from changing them). Put its id in
   `NONPROD_SUBSCRIPTION_ID` in `tools/env/config.sh`, and production's in `PROD_SUBSCRIPTION_ID`
   (used only for a production copy's read-only export and `--build prod`'s image import).
2. `tools/env.sh bootstrap`: creates the non-production SQL admin Entra group (separate from
   production's, so an environment's identities can never sign in to production's database) and
   adds you; creates the workflow's identity with a federated credential for the `nonprod` GitHub
   environment (main only), Contributor and Role Based Access Control Administrator on the
   non-production subscription only, and no Microsoft Graph permission; and sets the environment's
   three variables.

## Commands

```bash
tools/env.sh up try1 --data seed                 # production's build, an empty app with one admin, 3 days
tools/env.sh up try2 --data seed --build pr:123  # a pull request's head, 7 days or until the PR closes
tools/env.sh up try3 --data seed --build <sha> --days 5
tools/env.sh up copy1 --data prod-copy --build pr:123   # production's data, scrubbed (reads production)
tools/env.sh list                                # everything running, and what's past its date
tools/env.sh status try1                         # tags, revisions, what it serves
tools/env.sh password try1                       # its admin password, again
tools/env.sh logs try1 [web|func] [--follow]     # console logs
tools/env.sh deploy try1 --build pr:123          # another build; the data stays
tools/env.sh extend try1 --days 3                # a new expiry
tools/env.sh down try1                           # gone: group, logs, vault
tools/env.sh expire                              # down everything past its date or whose PR closed
```

- **A name** is 3-10 lowercase letters and digits starting with a letter; `prod`, `production`,
  `main`, `shared` and `nonprod` are refused. **At most five** run at once.
- **`--build`** defaults to `prod`: the commit production's `/health/version` reports
  (`PRODUCTION_URL` in `tools/project.conf`), with production's exact images imported. A PR or a
  SHA is built from a clean `git archive` of that commit in the environment's own registry
  (`az acr build`), never from your working tree.
- **`up` never reuses a name.** If the group exists, it refuses, whatever state it's in.
  **After a failed `up`: `down`, then `up`.**
- **Expiry:** 3 days by default, a PR's 7, a production copy's 3 and never past 7. Every night at
  07:00 UTC the workflow takes down everything past its date and every PR environment whose PR is no
  longer open. A PR whose state can't be read counts as open: nothing is deleted on a failed lookup.

`up` prints the address, the admin login (`admin@<name>.invalid`), its password and the expiry. The
password lives only in the environment's vault (`Seed--AdminPassword`, which the app reads as
`Seed:AdminPassword`, so the seeder creates that first administrator).

## From the Actions Tab

**Ephemeral environments** (`.github/workflows/ephemeral-env.yml`) runs `deploy`, `extend`, `down`,
`list` and `expire` under the `nonprod` environment. Every input is validated before anything signs
in. The nightly run lists what's due in one job, then takes each down in a job of its own (a GitHub
login to Azure lasts about an hour, and a `down` can take half of that), asking again first so one
extended in the meantime stays.

**`up` isn't there, on purpose.** It adds the environment's identities to the non-production SQL
admin group, which is a Microsoft Graph write; an identity that can change group membership could
add itself to production's SQL admin group. Bring environments up from your own login. And **a
production copy only goes down from the workflow**: anyone who can push a branch can dispatch it,
and a deploy there would put that branch's code next to real names and addresses.

## Nothing Leaves an Environment

Environments are public URLs. Strangers find them within minutes: every managed certificate and
many hostnames appear in public logs that scanners watch. What keeps one safe is what it can't do:

1. **Staging configuration.** Both apps run with `ASPNETCORE_ENVIRONMENT=Staging`;
   `appsettings.Staging.json` must keep every outside provider (email, texts, payments, push) on its
   fake. The app should refuse to start in Staging with a real provider configured.
2. **No credentials.** An environment's vault holds its admin password and nothing else. A mode
   flipped by mistake fails on a missing credential instead of sending.
3. **Scrubbed data.** A production copy is scrubbed on your machine before it is uploaded (below).
4. **A banner** naming the environment and its expiry (`EnvironmentBanner__Text`), so nobody
   mistakes it for production.

## Production Copies

`up <name> --data prod-copy` brings up production's own data, scrubbed, on any build. It's the way
to try a risky migration against the rows it will really meet, in the cloud: the web app's first
start migrates production's schema to the build's. **It counts for `ship --migration-verified`.**
Only your login can make one (it reads production; `up` refuses inside a workflow), and it needs
Docker, `mcr.microsoft.com/mssql/server:2022-latest` pulled, and sqlpackage.

What happens between the infrastructure and the apps (`tools/env/prod-copy.sh`):

1. `tools/backup-prod.sh --export` exports production to a local bacpac (read-only, your Entra
   sign-in). If your IP isn't allowed, run `tools/backup-prod.sh --export --open-firewall` once.
2. A throwaway local SQL Server container imports it and runs `tools/sql/scrub-credentials.sql`
   (every stored credential) and `tools/env/scrub-contacts.sql` (every non-administrator's email
   becomes `user<n>@example.invalid`, phones are cleared, every password but the administrators'
   is cleared, administrators get the environment's password, every security stamp changes, external
   logins go). Each fails unless its count of what's left is 0.
3. The scrubbed database is exported, and the local container and every bacpac are deleted.
4. The environment's SQL firewall opens to this machine, the scrubbed copy is imported, and the rule
   is removed. Only then does `up` tag the group `scrubbed`, and `deploy` refuses a production copy
   without it.

**The unscrubbed rows never leave production and your machine.** If anything fails, the EXIT trap
removes the container, the bacpacs and the firewall rule; then `down`, and `up` again.

**Signing in:** any administrator, with their production email and the environment's password
(`tools/env.sh password <name>`). No production password works, and no production cookie does: each
environment has its own key ring.

A new contact or credential column goes in the scrub files' tables, and a guard test should fail
until it does.

## What Claude Can Run

Claude runs the read-only commands (`list`, `status`, `password`, `logs`) freely, and `up`, `deploy`
and `extend` when asked. A production copy reads production, so Claude makes one only when the
product owner asks for that copy. `down` and `expire` delete resource groups: Claude runs them only
for an environment the product owner named or one `expire` finds past its date. Auto mode may refuse
a resource group delete; allowing `Bash(./tools/env.sh down:*)` and `Bash(./tools/env.sh expire)` in
your own settings is the deliberate way through, and a bare `az group delete` should stay refused,
because `down` is the command that checks the subscription and the tag first. Dispatching the
workflow counts as running the command.

## Inside

| Piece | What it is |
| --- | --- |
| `infra/main.bicep` | The same file as production; `environmentKind=ephemeral` turns off purge protection (so `down` can purge the vault), caps logs at 0.2 GB a day, and lets the web app sleep |
| `tools/env.sh` | The commands |
| `tools/env/config.sh` | Every id and limit |
| `tools/env/lib.sh` | `az_` (the non-production subscription, always) and `az_prod_read` (production, a short list of reads). Nothing calls `az` directly or runs `az account set`, because that changes the default for every shell on the machine |
| `tools/env/prod-copy.sh`, `scrub-contacts.sql`, `identity-hash.py` | The production copy |
| `tools/env/tests/run.sh` | No bare `az`; the wrappers' refusals; names, expiry and deployment parameters against fakes; the password hash format |

Each environment costs about $1-2 a day while it exists (the SQL database, the always-on Functions
replica if any, its own registry, and its logs). The web app sleeps when nobody's using it, so its
first request takes ~30 s.

## Traps

- **Role propagation.** A fresh identity's roles can take a minute or two to apply, and a revision
  that can't read the vault or pull its image fails to provision. `up` retries the apps deployment
  twice, two minutes apart, when the error names the vault or the registry; SQL sign-in for a new
  group member can take a few minutes, and the app restarts until it works.
- **The Windows `az` from WSL** gets file arguments as Windows paths (`az_path`, `az_file`), adds
  `\r` to its output (the wrappers strip it), and mangles double quotes in inline JSON arguments
  (deployment parameters go in a file for that reason).
- **The log stream API rate-limits.** `az containerapp logs show` answers 429 to anything polling
  it. Read Log Analytics for anything you'd poll.
- **The Linux `az` on GitHub's runner** starts without extensions; the workflow lets them install
  themselves (`AZURE_EXTENSION_USE_DYNAMIC_INSTALL`) rather than stopping at a prompt.
