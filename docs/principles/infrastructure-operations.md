# Infrastructure and Operations (OPS)

Owner: the product owner

Environments, local stacks, secrets, logging, telemetry, and performance. Running the stack is in
[`../dev/local-dev.md`](../dev/local-dev.md); reading production is in
[`../dev/production-logs.md`](../dev/production-logs.md); deploys are in
[delivery-change.md](delivery-change.md).

---

### PR-OPS-01: Run locally only through Aspire

**Principle.** The stack runs locally only through the AppHost, started by
`./tools/worktree.sh up` (which drives `tools/run-dev.sh`). Logs, traces and health come from the
Aspire dashboard or the Aspire MCP, not raw terminal output. Docker must be running.

**Why.** The AppHost is the one place that knows every resource, its ports, its container names and
its configuration. A hand-started `dotnet run` lands on the wrong ports and the wrong database.

**Applied here.** With more than one AppHost up, the Aspire MCP sees them all, so call
`select_apphost` before `list_resources`, or you'll read another worktree's logs. Restart a resource
from the dashboard rather than killing processes. Keep the repo on the Linux filesystem under WSL2;
building from `/mnt/c` is about ten times slower.

**Discharges.** None.

---

### PR-OPS-02: Every stack is isolated: its own ports, containers, database, and processes

**Principle.** Each worktree's stack claims a port slot, names its containers
`templateapp-<instance>-sql`, `-storage` (and `-functions`), records its URLs in
`.aspire-instance.json`, and stops only its own processes. No code hardcodes a port, and nothing runs
`pkill dotnet`.

**Why.** Several agents run stacks at once, and every E2E test wipes its database. In the app this
template came from, each of these broke once: a blanket `pkill dotnet` took down six stacks;
matching processes by path killed an E2E shard, because the primary checkout's path is a prefix of
every sibling worktree's; the cleanup killed its own calling shell (exit 144); the port-slot lock
leaked into MSBuild worker processes and outlived the stack; and a production restore dropped the
database in whichever SQL container Docker listed first.

**Applied here.** The slot lock is a `flock` the kernel frees if the holder dies, and its file
descriptor is closed for every child (`{fd}>&-`). Processes are matched by `/proc/PID/exe` and the
worktree path followed by `/`. Cleanup never kills itself or an ancestor. The AppHost reads
`TEMPLATEAPP_INSTANCE` and `TEMPLATEAPP_UI_PORT`; anything else that needs an address reads
`.aspire-instance.json`. `--stop` keeps that file on purpose: without it, E2E falls back to slot 0
and wipes the developer's data. Each stack costs about 3 GB of memory, so `worktree.sh new` refuses a
seventh worktree.

**Discharges.** None.

---

### PR-OPS-03: A function that starts a daemon never returns its value on stdout

**Principle.** A shell function that starts a long-lived process sets a global for its result. It's
never called inside `$(...)`.

**Why.** A command substitution ends when its pipe closes, and every process that inherited the
write end holds it open. In the app this template came from, `verify --e2e` printed "Stack ready"
and then sat forever without running a test. The stack was healthy; no test process ever started.

**Applied here.** Redirect on the subshell before backgrounding:
`( cd "$wt" && exec >"$log" 2>&1 </dev/null; setsid nohup ./tools/run-dev.sh & )`.

**Discharges.** None.

---

### PR-OPS-04: A running stack serves the build it started with

**Principle.** Before trusting a browser check or an E2E run, confirm the stack is newer than the
code. `verify --e2e` restarts a stack that's older than any source file; `up` warns.

**Why.** Nothing rebuilds a running stack. In the app this template came from, a one-character markup
fix "failed" two E2E runs in a row because the stack was still serving the old build.

**Applied here.** By hand: `./tools/worktree.sh down && ./tools/worktree.sh up`.

**Discharges.** None.

---

### PR-OPS-05: Keep one copy of each secret, in the vault, read by every host

**Principle.** Development secrets come from `dotnet user-secrets`. Production secrets live in Azure
Key Vault, read with a managed identity through `DefaultAzureCredential` by every host that needs
them, added last so the vault wins. A vault secret is never copied into an app setting. Config reads
of credentials are trimmed as a backstop.

**Why.** A second copy drifts. In the app this template came from, one host kept its own copy of a
messaging credential, and a CRLF paste left a carriage return in it. Every background message failed
as "invalid username" for over 30 days, 228 attempts and no successes, while the timer that sent them
reported success 8,645 times and the web app's messages went out fine. The value looked correct in
the portal.

**Applied here.** When a credential fails on one host, first ask which host logged it:
`ContainerAppConsoleLogs_CL | where Log_s has '<error>' | summarize by ContainerAppName_s`.
<!-- [opt:functions] -->
The exception is configuration the Functions host itself reads before the worker starts (see
PR-OPS-13).
<!-- [/opt:functions] -->

**Discharges.** NF-SEC-05.

---

### PR-OPS-06: Every request carries one correlation id, from the error page to the logs

**Principle.** The OpenTelemetry trace id is the correlation id. Every error surface shows it, every
log record carries it, and every activity event carries it with the actor, their role, the page and
(with tenancy) the tenant.

**Why.** "It didn't work" is unanswerable. "Reference 4bf92f35…" is a query.

**Applied here.** `Components/Pages/Error.razor` shows `Activity.Current?.TraceId` as the reference;
an `<ErrorBoundary>` fallback shows the same. OpenTelemetry puts the trace id on every log record
(`operation_Id` / `OperationId` in Application Insights). `UserActivity.Record` (Core, `Telemetry/`)
writes events whose message starts with `UserActivity` and whose properties are `actorUserId` and
`actorRole`, plus `tenantId` with tenancy. To follow one request:
`AppTraces | where OperationId == '<reference id>' | order by TimeGenerated asc`. Locally, filter the
Aspire dashboard's structured logs by trace.

**Discharges.** NF-ERR-02, NF-INT-03, NF-ACT-01, NF-ACT-02.

---

### PR-OPS-07: Serialize structured values before putting them in a log scope

**Principle.** A log scope holds scalars. Anything structured (a dictionary, a list, an object) is
serialized to JSON first.

**Why.** The logging provider renders a non-primitive scope value with `ToString()`, so a dictionary
arrives as its type name and every property in it is lost, with no error anywhere (PR-TEST-16).

**Applied here.** `UserActivity.Record` passes a list of key-value pairs, which the provider turns
into one property each. A structured value inside one of those pairs is serialized to JSON first.

**Discharges.** NF-INT-03.

---

### PR-OPS-08: Know which store answers which question

**Principle.** Production questions go to the store that actually holds the answer, and the
traps in [`../dev/production-logs.md`](../dev/production-logs.md) are checked before an answer is
given.

**Why.** Several obvious queries lie. In the app this template came from, asked how many people used
the system that day, an agent counted distinct `AppRequests.UserId` and said one; the real number was
three, because that column is always an empty string. Startup output (migrations, seeding) never
reaches Application Insights; it's only in the container console logs. `az monitor app-insights query`
searches only the last hour unless given `--offset`.

**Applied here.** Container died and why: `ContainerAppSystemLogs_CL`. What it printed:
`ContainerAppConsoleLogs_CL`. Who did what: `AppTraces` where `Message startswith 'UserActivity'`,
counting distinct `actorUserId`. CPU, memory, restarts: `az monitor metrics list`.

**Discharges.** NF-INT-03.

---

### PR-OPS-09: Health is two endpoints, and startup checks log after the host starts

**Principle.** `/health/live` answers when the process is up; `/health/ready` also checks the
database. A startup check someone has to see logs after "Now listening", not before.

**Why.** Nothing logged before the host starts reaches Application Insights, so a startup warning
logged early is only in the console log, where nobody looks.

**Applied here.** `MapDefaultEndpoints` in ServiceDefaults; `/health/version` returns the build's
commit (PR-DEL-06).

**Discharges.** NF-DR-02.

---

### PR-OPS-10: Read a run's output, not its process table

**Principle.** To know whether a run finished, read the line it prints when it's done. Don't poll
with `pgrep`.

**Why.** `pgrep -f pattern` matches the shell running the loop, so `while pgrep -f x` never ends. And
every .NET process is named `dotnet`, so `pgrep testhost` returns nothing while tests run. Both are
quiet wrong answers.

**Applied here.** `dotnet test` prints `Test Run Successful.` or `Test Run Failed.`;
`e2e-shard.py` prints its summary; a stack answers `/health/ready`.

**Discharges.** None.

---

### PR-OPS-11: Infrastructure is declared in `infra/`, and hand changes are written back

**Principle.** Azure resources are declared in Bicep under `infra/`. A change made by hand in
production is written back into the Bicep the same day, with a comment if it's deliberate drift.

**Why.** Production changed by hand drifts from the record until the record misleads. In the app this
template came from, the Bicep said one minimum replica while production scaled to zero at night on
purpose, and the storage account name in the file didn't match the live one.

**Applied here.** Check the live resource before changing production (`az containerapp show`,
`az role assignment list`).

**Discharges.** None.

---

### PR-OPS-12: Performance: keep the circuit responsive, reuse expensive results, measure first

**Principle.** Work that takes more than a few seconds leaves the person's circuit. Results of billed
or slow calls are reused for the same inputs. Unbounded lists page. Tuning starts from a measurement,
and the performance targets in the cross-cutting concerns are tested, not assumed.

**Why.** A slow handler on a Blazor circuit also blocks that person's next click, and it holds the
database context the whole time (PR-DATA-01).

**Applied here.** Reuse distances, durations, geocodes and similar results already computed rather
than calling again for derived data. A job that runs per record runs in batches with a cap.
<!-- [opt:functions] -->
Long work goes to a queue and the Functions host (PR-ARCH-12).
<!-- [/opt:functions] -->

**Discharges.** NF-PERF-01, NF-PERF-02, NF-PERF-03, NF-PERF-04.

<!-- [opt:functions] -->
---

### PR-OPS-13: Know what the Functions host reads before the worker starts

**Principle.** `AzureWebJobsStorage`, every trigger `Connection` name, and every `%…%` binding
placeholder are app settings on the Functions container, permanently. Everything the worker reads
through `builder.Configuration` can come from the vault.

**Why.** The Functions host builds its own configuration from environment variables before the
isolated worker starts, so nothing the worker registers is visible to it. Move a schedule into the
vault and the placeholder resolves to nothing: the timer never fires, and no log says why.

**Applied here.** Defaults for schedules and queue names are `ENV` lines in the Functions Dockerfile.
Timer schedules read NCRONTAB from configuration, never hardcoded, and timer work is idempotent so
catch-up runs are safe. A new queue or Functions setting is declared in Bicep and listed in the
plan's rollout. The Functions host pins its culture to en-US like the web app, or `{x:C}` prints `¤`.
See `src/TemplateApp.Functions/CLAUDE.md`.

**Discharges.** None.
<!-- [/opt:functions] -->

<!-- [opt:ephemeral] -->
---

### PR-OPS-14: Nothing leaves an ephemeral environment

**Principle.** An ephemeral environment runs every provider in its Development mode, holds no
provider credential in its vault, refuses to start if it finds a real provider mode, a provider
credential or a production address, and expires on a date.

**Why.** A provider mode flipped by mistake must fail on a missing credential, not send. And
strangers find a new environment within minutes, because every managed certificate is published in
the certificate-transparency logs: in the app this template came from, the first outside visitor
arrived about five minutes after a certificate was issued.

**Applied here.** `tools/env.sh` and `docs/dev/ephemeral-environments.md`. Each environment is its own
resource group in the non-production subscription; `down` checks the subscription and tag before
deleting. A production copy is scrubbed of credentials and contact details before any app starts
(PR-SEC-13).

**Discharges.** NF-INT-05.
<!-- [/opt:ephemeral] -->
