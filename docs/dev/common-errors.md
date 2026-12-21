# Common Errors

> **When you hit an error, search this file for its literal text first.** Each row maps what you see
> to the cause and the guide that explains it. Add a row whenever a new error costs real time to
> place (PR-AI-19).

Guides: [data-access](data-access.md), [authorization](authorization.md),
[unit-tests](unit-tests.md), [e2e-tests](e2e-tests.md), [ui-gotchas](ui-gotchas.md),
[local-dev](local-dev.md), [deploy-and-migrations](deploy-and-migrations.md),
[production-logs](production-logs.md).

## Build and Startup

| What you see | Cause | Read |
|--------------|-------|------|
| `MSB3021` "Unable to copy file … path is too long", naming `bin/Debug/net10.0/bin/Debug/net10.0/…` | The web SDK's `**\*.json` glob copies earlier build output into itself, one level per build | local-dev: Build Output That Globs Itself (don't remove `Directory.Build.targets`) |
| `CS2012` cannot open … for writing, a DLL locked | A lingering process holds the file | local-dev; restart the stack with `worktree.sh down` / `up` |
| The app builds and tests pass, but the stack never listens; Aspire says it started | A singleton consumes a scoped service and fails container validation | authorization: Traps Already Paid For |
| `UriFormatException` at startup | A configuration value that should be a URL isn't | deploy-and-migrations: Health Endpoints |
| UI exits **134** on startup after a seed log line, `Msg 2601` duplicate key | A seeder guards on a different column than the unique index, over existing data | data-access: Migrations and Seeding |
| Cloudflare error 525 (SSL handshake failed) on every page right after `azure-bootstrap.sh --infra`, and `az containerapp hostname list` is empty | The redeploy removed custom domains that `infra/main.bicep` did not declare | infra/SETUP.md: Changing the Infrastructure. Re-add with `az containerapp hostname add` and `bind --certificate`, then declare them in `webCustomDomains` |
| UI shows `Finished`, exit 134, after `Execution Timeout Expired` on a seed write, and the port hangs | A fresh stack's first start died mid-seed | local-dev: WSL2 Traps; start `ui` again from the dashboard |
| The worker logs `Name or service not known (storage.dev.internal:10001)`, and `docker ps` shows the SQL and storage containers up with no ports | Another stack's containers hold the same ports | local-dev: Bugs Only Many Agents Find |
| CI fails with `NETSDK1147` "workloads must be installed: maui-android" | CI built something that includes the mobile project | delivery principle PR-DEL-10 |
| A deploy never happened, or a commit that passed yesterday fails today at the security scan | A High or Critical advisory in the CI filter | deploy-and-migrations: When a Push Never Deployed |

## Blazor and MudBlazor

| What you see | Cause | Read |
|--------------|-------|------|
| `Cannot pass the parameter 'Body' to component 'MainLayout'` | A render mode on a layout | ui-gotchas: Render Modes |
| `The type of component 'MudChip' cannot be inferred` | A generic component without `T` | ui-gotchas: Binding MudBlazor Values |
| `The component parameter 'ValueChanged' is used two or more times` | `@bind-Value` and `ValueChanged` together | ui-gotchas: Binding MudBlazor Values |
| `HttpContext is null` in an interactive component | No HTTP context during circuit callbacks | ui-gotchas: Render Modes; security PR-SEC-09 |
| A component shows a field's name as its value, like the text `_message` | `Param="_field"` on a `string` parameter needs `@` | ui-gotchas: A `string` Parameter Needs `@` |
| A numeric field accepts 99999 and saves 50000 | `MudNumericField` `Max` clamps before validation | ui-gotchas: Forms and Validation |
| Dropdowns and popovers invisible on a scrolled phone | The popover provider scrolls with `MudLayout` | ui-gotchas: Positioning Traps |
| A temporary drawer (the phone menu) is invisible unless scrolled to the top | The drawer is `absolute` inside the scroll container | ui-gotchas: Positioning Traps |
| App bar buttons off-screen on phones | `MudAppBar Fixed="true"` | ui-gotchas: Positioning Traps |
| CSS flashes, then disappears on page load | CSS in `<HeadContent>` | ui-gotchas: Positioning Traps |
| `NotReadableError: The requested file could not be read` from `OpenReadStream` (often Android) | The phone revoked the picked file before the server finished pulling it | ui-gotchas: File Uploads |
| A file-picker button ripples but no chooser opens (iPhone only), and nothing is logged | The picker was opened through a server round trip, outside the gesture | ui-gotchas: Open the picker from a `<label>` |
| Someone reports "I tapped it and nothing happened", and there's **no server log of the request** | A client-side refusal rendered off-screen | ui principle PR-UI-03 |

## Data and EF Core

| What you see | Cause | Read |
|--------------|-------|------|
| `A second operation was started on this context instance`, or every button stops responding (often on phones) | Two operations shared one circuit's context and the exception killed the circuit | data-access: One Context per Operation |
| A service writes a field and it isn't there afterward; no error, and the unit test passes | The method changed an entity its caller loaded, then saved its own context | data-access: A save that persists nothing |
| A query passes every unit test and throws `could not be translated` in production | It ordered after projecting | data-access: Queries That Ship |
| A value like 0.0123 reads back as 0.01 | A decimal without enough scale | data-access: Decimals |
| `The configured execution strategy … does not support user-initiated transactions` | `BeginTransaction` with retry on | data-access: Transactions |
| Something flips to Overdue 5 to 6 hours early, or a date default is a day off in the evening | `DateTime.Today` or `ToLocalTime()` on a UTC server | data-access: Time |
| An activity event's properties read `System.Collections.Generic.Dictionary`2[…]` | A structured value in a log scope | data-access: Telemetry Values Must Be Scalars |
| A new column is right on a restored copy and wrong on a fresh database | The backfill ran before the seed | data-access: Migrations and Seeding |

## Tests

| What you see | Cause | Read |
|--------------|-------|------|
| A unit test seeds rows and the service returns none, no error | A required foreign key points at a missing row, and in-memory `.Include()` drops it | unit-tests: Fixtures That Make a Test Lie |
| A test passes but the code it covers is wrong | The assertion can't fail | unit-tests: Assert the Value, Not That It Ran |
| A restored file still fails its tests "for no reason" | MSBuild kept the old DLL because the restored file looked older | unit-tests: Prove the Test Can Fail (`touch` it) |
| An integration class runs zero tests | The run's filter excludes `TestCategory=Integration` (the gate's filter does); use `verify --integration "ClassName~X"` | unit-tests: Running Them |
| `MSB3552` resource file not found, or MSBuild sees folders named `bin\Debug` | A Windows-side tool created literal `bin\Debug` directories inside WSL; delete them (`find . -name 'bin\\Debug' -type d -exec rm -rf {} +`) | local-dev |
| Every E2E test fails in `TestInitialize` with `The DELETE statement conflicted with the REFERENCE constraint "FK_…"` | A table is missing from the reset's delete list | e2e-tests: The Reset Must Know About Every Table |
| A whole area of E2E waits for something that never renders, and the reset logged a seed warning | The reset removed rows a seeded account needs | e2e-tests: The Reset Must Know About Every Table |
| An E2E test fails in the suite and passes alone | A missing wait | e2e-tests: Flakiness Is a Missing Wait |
| A new E2E test reads a value one step stale under load | It read after an action instead of expecting | e2e-tests: Writing a Test That Won't Race |
| A locator matches, then stops matching at any timeout, often `input[value='…']` | It matched an HTML attribute only the prerender carries | e2e-tests: Writing a Test That Won't Race |
| An E2E test reports green after `Assert.Inconclusive` | It scanned for data instead of seeding it | e2e-tests: Writing a Test That Won't Race |
| `strict mode violation: GetByLabel("…") resolved to 2 elements` | A shared component reuses a label on the page | e2e-tests: Shared Components Break Label-Based Locators |
| A click produces no server activity, but the circuit is alive | A click before the circuit attached, or a synthesized click a MudButton didn't receive | e2e-tests: A Click That Reaches Nothing |
| A bot check or captcha fails only under Playwright: 401s from a challenge platform, no token | Anti-abuse throttling of an automated browser | e2e-tests: A Failure Only Playwright Sees; PR-AI-17 |
| A UI fix doesn't show in the browser or E2E; the HTML is the old markup | The stack serves the build it started with | local-dev; `verify --e2e` restarts it |
| `dotnet test` prints nothing for minutes | No per-test logger | e2e-tests: Running |
| A stray `Detailed/` folder appears at the repo root | `--output Detailed` is the build output folder on VSTest | e2e-tests: Running |

## Local Stacks and Shell

| What you see | Cause | Read |
|--------------|-------|------|
| A sub-agent's edit landed in the primary checkout, or its E2E reset the developer's database | Its shell didn't keep `cd`, or `isolation: "worktree"` put it inside the primary | agent-orchestration; PR-AI-22 |
| `main could not be fast-forwarded` on land, or `untracked working tree files would be overwritten` | The primary checkout has uncommitted work on a file the branch changes | delivery principle PR-DEL-02 |
| Commits vanish from `main` after a land | Something rebased off `origin/main` while local `main` was ahead | delivery principle PR-DEL-02 |
| Work reached production nobody meant to release | Land and ship were chained, or something else had landed | delivery principles PR-DEL-02, PR-DEL-04 |
| `worktree.sh verify --e2e` prints "Stack ready" and hangs, and no test process exists | A daemon started inside `$(...)` holds the pipe open | local-dev; ops principle PR-OPS-03 |
| A shell command dies with **exit 144** around a stack stop | The cleanup matched and killed its calling shell | local-dev: Bugs Only Many Agents Find |
| A `while pgrep -f <name>` loop never ends | The loop matched itself | local-dev: Watching a Process |
| `pgrep testhost` returns nothing while tests run | Every .NET process is named `dotnet` | local-dev: Watching a Process |
| A stopped worktree has a stack again, or restarts on different ports | The supervisor outlived the stop, or the slot lock leaked into a child | local-dev: Bugs Only Many Agents Find |
| A `templateapp-*-sql` or `-storage` container survives its worktree | The worktree was deleted before its stack was stopped | delivery principle PR-DEL-15 |
| Hand-entered local data is gone after a restart | `down` and `--stop` remove the SQL container, which has no volume | local-dev |
| `verify --e2e` sits on "An instance for this worktree is already running or starting; waiting on it" after restarting a stale stack, with nothing running | The stale stack's stop returned while its processes still held the slot lock (fixed: `ensure_stack` waits up to `STOP_TIMEOUT` for the old stack to let go, then says so). If it still says the old stack holds the slot: `./tools/worktree.sh down`, then run again | `tools/test-worktree.sh` |
| A long command or the E2E suite dies at ten minutes with no summary | The agent's shell timeout | AI principle PR-AI-15: run it detached |
| "Connection reset" on the UI port from the Windows browser, while the app is fine inside WSL | A stale `netsh portproxy` rule squats the port | local-dev: WSL2 Traps |
| A value from the Windows `az` CLI fails the next command with "not found" | Windows `az` adds `\r` to `-o tsv` output | local-dev: WSL2 Traps (`tr -d '\r'`) |

## Production

| What you see | Cause | Read |
|--------------|-------|------|
| The deploy fails on "Revision did not reach Running state", but the site is fine | The new revision crash-looped, usually on a migration, and the old one kept serving | deploy-and-migrations |
| Container exit code **139** right after `Applying migration` | A segfault out of a failed startup; the real error is in the console log | deploy-and-migrations; production-logs |
| A data migration passes locally and throws `Msg 2601 ... duplicate key` in production | It was tested on a fresh database | deploy-and-migrations; PR-DATA-10 |
| A rename in a migration collides even though the migration deletes the duplicate afterward | The unique index is enforced per statement | PR-DATA-10 |
| `Msg 156` near `OR` on `CREATE INDEX` | SQL Server filtered indexes don't allow `OR` | deploy-and-migrations |
| `Msg 1934 … SET options have incorrect settings: 'QUOTED_IDENTIFIER'` from `sqlcmd` | A filtered index, and `sqlcmd -Q` defaults the option off | deploy-and-migrations (pass `-I`) |
| A green deploy, and the old code is still running | The workflow trusted the update, not the revision | deploy-and-migrations; PR-DEL-06 |
| Deploy jobs show **cancelled** with no steps, about 15 minutes after they started | GitHub never assigned a runner | deploy-and-migrations; `gh run rerun <id> --failed` |
| A telemetry query for users returns **1** at any traffic level | `AppRequests.UserId` is always empty; identity is on `UserActivity` events | production-logs |
| A two-day App Insights query returns an hour's rows | `az monitor app-insights query` defaults to the last hour | production-logs (`--offset`) |
| Startup output (migrations, seeding) isn't in Application Insights | It's logged before the exporter attaches | production-logs: Which Table Answers Which Question |
| A credential works on one host and fails as "invalid username" on another | A second copy of the secret with an invisible character | ops principle PR-OPS-05 |
| Nobody can sign up, nothing in the logs, and the bot-check widget says it can't connect | The hostname isn't on the bot-check service's allowed hosts | security principle PR-SEC-11 |
| A webhook from a provider at night never arrived, and nothing was logged | The app was scaled to zero and its cold start outlasted the webhook timeout | integration principle PR-INT-07 |
| A script calling a vendor API gets Cloudflare error 1010 | It sent no `User-Agent` | integration principle PR-INT-09 |

<!-- [opt:functions] -->
## Functions

| What you see | Cause | Read |
|--------------|-------|------|
| A Key Vault setting has no effect in the Functions app; a timer never fires, a trigger binds wrong | The Functions host reads settings before the worker starts | `src/TemplateApp.Functions/CLAUDE.md`; PR-OPS-13 |
| One function fails indexing with `Storage account connection string 'AzureWebJobs…' does not exist` while the rest load | A new trigger connection setting is missing | `src/TemplateApp.Functions/CLAUDE.md` |
| A queue trigger never runs, there's no application log, and a `-poison` queue grows | The sender wrote raw JSON, not Base64 | PR-INT-10 |
| A queue trigger never fires locally | It's bound to `AzureWebJobsStorage`, the blob connection | PR-INT-10 |
| Money prints as `¤12.00` from a background job | The Functions host runs on the invariant culture | PR-OPS-13 |
<!-- [/opt:functions] -->

<!-- [opt:mobile] -->
## Mobile

| What you see | Cause | Read |
|--------------|-------|------|
| `ProbeKVM: This user doesn't have permissions to use KVM` | You're not in the `kvm` group (then `wsl --shutdown`) | `src/TemplateApp.Mobile/CLAUDE.md` |
| The emulator vanishes from `adb devices` after connecting a phone | `ADB_SERVER_SOCKET` exported globally | `src/TemplateApp.Mobile/CLAUDE.md` |
| `adb connect` or wireless debugging can't find a device from WSL | mDNS doesn't cross WSL2's NAT | `src/TemplateApp.Mobile/CLAUDE.md` |
| `INSTALL_FAILED_NO_MATCHING_ABIS` on a phone | Debug builds default to `x86_64` | `src/TemplateApp.Mobile/CLAUDE.md` |
| The app dies at startup: `No assemblies found in '…/.__override__/arm64-v8a'` | Fast Deployment shipped assemblies outside the APK | `src/TemplateApp.Mobile/CLAUDE.md` |
| A Release APK comes out debug-signed | The local signing properties file is missing | `src/TemplateApp.Mobile/CLAUDE.md` |
| The app can't reach the local API from the emulator | The host is `10.0.2.2`, and cleartext needs a network security config | `src/TemplateApp.Mobile/CLAUDE.md` |
| The build can't find an iOS target on Linux | iOS needs macOS | `src/TemplateApp.Mobile/CLAUDE.md` |
<!-- [/opt:mobile] -->
