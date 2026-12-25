# Implementation Plan — CAP-03 Host a Raffle Session

> **Status: Done** (2026-12-22): all three phases built; cutover to www.picka.name waits for CAP-04 and CAP-05.
>
> - **Phase 1**, remove the database, accounts and permissions: Done (2026-12-22; 17 unit, 1 E2E pass; YamlDotNet pinned to 18.1.2 for GHSA-r5w3-c3gf-w53h)
> - **Phase 2**, the in-memory session engine: Done (2026-12-22; 113 unit, 1 E2E pass)
> - **Phase 3**, the host's screens: Done (2026-12-22; 130 unit, 29 E2E pass)
>
> **History:** Plan written 2026-12-21. Stakeholder answers the same day: no abuse protection on
> Create Session (A17), home shows CAP-03-WARN-03 (A21), one always-on replica (A3), cutover after
> CAP-04 and CAP-05.
>
> - Round 1, 2026-12-21: 0 critical, 4 major, 2 stakeholder, 12 minor, 0 dropped; overview 1.3.0.
> - Round 2, 2026-12-21: 0 critical, 1 major, 0 stakeholder, 11 minor, 0 dropped; overview 1.4.0.
>
> **Verdict:** The review loop continues; round 3 is next.
>
> Read [CAP-03](../specs/03-cap-host-raffle-session.md) first, then the overview's Known Constraints
> and Scope Exclusions ([00-specification-overview.md](../specs/00-specification-overview.md)): no
> accounts, no persistent data, no paid data store.

## The short version

Pick-a-Name keeps nothing. A live session (its name, setting, entrants and wins) is held in the web
app's memory and disappears when it ends or when the app restarts (CAP-03-DEC-09). The browser that
created a session is its host, recognized by a random credential in an HttpOnly cookie that every
tab of that browser shares. The host screen looks like the old site: the QR panel over an animated
starfield of entrant names, updated live over the Blazor Server circuit.

The template this project started from ships SQL Server, EF Core, ASP.NET Core Identity, sign-in
(CAP-01), permissions (CAP-02), an admin users page, Azurite and an Azure SQL and Storage
deployment. All of it goes in Phase 1, before any feature work, and the app is left building,
passing and deployable with a plain home page. Phase 2 builds the session engine in Core with no
screen reaching it. Phase 3 adds the home page, the create form, the host screen, ending and
expiry.

Two production facts shape the ordering. First, **there is no Azure deployment of this app yet**:
the repository has no Actions variables, so every push to `main` has ended at the workflow's
"Deploy (not configured)" job (`.github/workflows/deploy-prod.yml`, the job with
`if: ... vars.AZURE_CLIENT_ID == ''`), and the last run (2026-12-21, "chore: set up PickAName from
the project template") succeeded that way. The live picka.name is still the old site on Azure App
Service (`www.picka.name` is a CNAME to `pickaname.azurewebsites.net`, checked with `dig`
2026-12-21). So no phase here can break the public site, and removing SQL and Storage from `infra/`
deletes nothing that exists. Second, because sessions live in one process's memory, **the web app
must run as exactly one replica**; two replicas would each hold half the sessions.

### Phases

| Phase | What it covers | Ships alone | Users see a change | Status |
|---|---|---|---|---|
| 1 | Remove EF Core, SQL Server, Identity, sign-in, permissions, the users page, Azurite and Azure SQL/Storage; one-replica guard; plain home page | Yes | No (not deployed; locally the home page no longer asks for a sign-in) | Done (2026-12-22) |
| 2 | Session engine in Core: create, find, end, replace, host presence and expiry, entrant slots for CAP-04, QR code, activity events (rules of UC-01 to UC-04, no screen) | Yes, dark | No | Done (2026-12-22) |
| 3 | Host browser cookie, home page, create form, host screen with QR and starfield, return across refreshes and tabs, join link for other browsers, End session, connection-lost message (UC-01 to UC-04) | Yes | Yes, on a deployed environment | In progress (2026-12-22) |

### Waiting on

| Item | From | Blocks |
|---|---|---|
| None: the stakeholder answered every planning question on 2026-12-21 (A3, A17, A21, Cutover step 3, and the cross-cutting rows) | — | Nothing |

## Before any code

1. **Cross-cutting requirements that no longer apply** (done 2026-12-21, confirmed by the
   stakeholder): `docs/specs/cross-cutting-concerns.md` marks NF-SEC-01, NF-SEC-02, NF-SEC-03,
   NF-SEC-07, NF-SEC-08, NF-SEC-09 (no accounts) and NF-AUD-01 to NF-AUD-03, NF-DATA-01, NF-DATA-02,
   NF-DATA-07, NF-DATA-08 (no persistent data) Removed; NF-ACT-04, NF-ACT-05, NF-ACT-08 are recorded
   as project overrides (no sign-in); NF-DR-01 carries the CAP-03-DEC-09 exception and NF-SEC-11 the
   CAP-03-DEC-10 exception. — blocks nothing now.
2. **Planning questions answered** (2026-12-21): no abuse protection on Create Session (A17), home
   shows CAP-03-WARN-03 to a hosting browser (A21), always-on single replica (A3), cutover after
   CAP-04 and CAP-05 (Cutover step 3). — blocks nothing now.
3. **Nothing in Azure.** No resource exists for this app yet, so Phase 1 deletes no Azure resource,
   and the old App Service site is untouched by every phase. — blocks nothing.

## Architecture calls

- **A1 No database; sessions in memory, in Core, behind one lock** (PR-ARCH-01, PR-BIZ-04;
  CAP-03-DEC-09). `RaffleSessionStore` is a singleton in `PickAName.Core/Sessions/` holding live
  sessions in a dictionary keyed by session id, plus an index from host credential hash to session
  id. **One lock (`System.Threading.Lock`) guards the whole store**: both maps and every session's
  state, for create, replace, end, expire, presence attach/detach/connect/disconnect, entrant changes
  and subscribe. There is no per-session or per-credential lock, so nothing grows with the number of
  browsers seen, and check-then-act sequences (a create racing an end, an expiry racing a reattach)
  can't interleave. Work under the lock is a few dictionary operations and a snapshot copy, with no
  I/O, logging or callbacks, so at this product's scale (one replica, at most a few hundred sessions,
  500 entrants each) one lock costs nothing measurable. Readers get immutable snapshot records. An
  ended session is removed from both maps in the same locked step (CAP-03-BR-06), so no per-browser
  bookkeeping survives it; nothing is written anywhere. EF Core, SQL Server, Identity, migrations,
  the seeder and the test data reset are deleted (Phase 1).
- **A2 Exactly one web replica** (PR-OPS-11, PR-TEST-13). In-memory sessions only work in one
  process. `infra/main.bicep:58` already defaults `webMaxReplicas` to 1; Phase 1 adds `@maxValue(1)`
  and a guard test that fails if `infra/` allows more, because raising it looks like a harmless
  scaling fix and silently splits sessions across replicas. `deploy-prod.yml`'s push paths include
  `infra/**` (pre-build review), so the guard runs in CI even for a change that touches only
  `infra/`; the workflow still deploys only the image. A deploy swaps the single revision,
  which ends every live session (CAP-03-BR-10, accepted in CAP-03-DEC-09).
- **A3 Always on, not scale to zero** (PR-BIZ-04; CAP-03-BR-05). A session must survive 30 minutes
  with no browser connected (CAP-03-CFG-01). Scale-to-zero removes the replica after a few idle
  minutes with no requests, and every session with it, including one whose host has only stepped
  away. Production keeps `webMinReplicas = 1` (`infra/main.bicep:57`); ephemeral environments keep 0.
  Cost at `centralus` Consumption prices (Azure retail prices API, 2026-12-21): idle vCPU and memory
  are each $0.000003 a second (per vCPU, per GiB), active vCPU $0.000024. One 0.5 vCPU / 1 GiB
  replica idling all month (2,592,000 s) uses 1,296,000 vCPU-s and 2,592,000 GiB-s; less the monthly
  free grant (180,000 vCPU-s, 360,000 GiB-s) that is 1,116,000 × 0.000003 = $3.35 plus
  2,232,000 × 0.000003 = $6.70, about $10 a month. The container registry (Basic, $0.1666 a day,
  same API) is 30 × 0.1666 ≈ $5.00 a month, so the total is about **$15 a month**. A 0.25 vCPU /
  0.5 GiB replica would save about $6 but leaves little memory for a 500-entrant session's circuits.
  Ten hours of active use a month at 0.5 vCPU adds 18,000 × (0.000024 − 0.000003) ≈ $0.38. Log
  Analytics and Application Insights cost nothing within their free ingestion; Key Vault is pennies.
  What grows the bill: more CPU or memory, and log volume. Removing Azure SQL (Basic,
  `infra/main.bicep:42-43`) and the storage account takes those costs off before they start.
  **(decided 2026-12-21)** Production runs always on, one replica (min 1, max 1), about $10 a month
  for the app (about $15 with the registry).
- **A4 Host identity is a browser credential in an HttpOnly cookie** (PR-SEC-09, PR-SEC-10,
  PR-SEC-12; CAP-03-BR-03, CAP-03-DEC-01). Middleware in
  `PickAName.UI/Security/HostBrowserMiddleware.cs` runs on page requests: if there's no valid
  `pan-host` cookie (43 characters of base64url), it issues one: 32 bytes from
  `RandomNumberGenerator` (256 bits), `HttpOnly`, `SameSite=Lax`, `Secure` when the request is HTTPS
  (production is, behind ingress with forwarded headers on, `infra/main.bicep:166`), `Path=/`, a
  30-day expiry refreshed on each page load. Every tab of the browser sends it, which is what lets
  tabs share the host screen (CAP-03-BR-09). It is set on the HTTP response, never over the circuit
  (PR-SEC-09). The store keeps only its SHA-256 (PR-SEC-10, "a custom token is stored hashed"); the
  credential never appears in a log, an activity event or the page's text.
- **A5 Getting the credential into the circuit** (PR-UI-02, PR-SEC-09). An interactive component has
  no reliable `HttpContext`. The middleware (A4) puts the credential it validated or just issued into
  `HttpContext.Items`, because on a browser's first visit the new cookie is only on the response, not
  the request. A scoped `HostBrowser` service in UI has a `[PersistentState]` property that it fills
  during prerender from `HttpContext.Items` (never from the request cookie), registered with
  `RegisterPersistentService<HostBrowser>(RenderMode.InteractiveServer)`; the framework carries it into
  the circuit inside the prerendered page, protected by Data Protection (External references). So a
  first-time browser can create a session without a reload. With per-page render modes every page
  load, enhanced navigation included, is prerendered on the server with the request's cookie, so each
  interactive page receives the same value. Components ask `HostBrowser` and never read cookies.
- **A6 One address per session; the server decides what it shows** (CAP-03-BR-03, BR-07, BR-12;
  PR-ARCH-04). The join link is `{App:BaseUrl}/join/{sessionId}`, the old site's route
  (`archive/original-site:PrizeWinner/Components/Pages/Home.razor`, `@page "/join/{SessionId}"`).
  `App__BaseUrl` is already set locally (`src/PickAName.AppHost/Program.cs:36`) and in Azure
  (`infra/modules/web-app.bicep:86`). Phase 2 binds it to `AppOptions.BaseUrl` (Core) and validates it
  at startup: an absolute `https` URL outside Development, any absolute `http` or `https` URL in
  Development. A `PostConfigure` step trims the trailing slash first; the validator only validates
  (pre-build review Phase 2, m7). It is read in two places only: `RaffleSessionService` builds join links from it, and
  `CanonicalHostMiddleware` (A24) compares the request host with it. `appsettings.Development.json`
  carries `http://localhost:5100` as the default for runs outside the AppHost, and the
  `WebApplicationFactory` tests set it in their test configuration. The same page is the host screen for the host browser and the
  entrant experience for everyone else; `RaffleSessionService.ResolveViewer` decides. An unknown or
  ended id shows CAP-03-WARN-04. The session id is 12 characters from a 62-character alphabet drawn
  with `RandomNumberGenerator.GetString` (about 71 bits), redrawn on the rare collision with a live
  id. It is shown to the room on purpose, so it is an address, not a secret; at about 71 bits,
  guessing a live id is impractical even with no rate limit (A17). Until CAP-04 ships, "the entrant experience" is a
  placeholder (the session name and a line that entry isn't open yet), replaced by CAP-04's entry form; it never
  reaches the public because cutover waits for CAP-04 and CAP-05 (Cutover step 3).
- **A7 Live updates over the circuit, no hub; versioned snapshots** (PR-ARCH-03, PR-ARCH-06;
  CAP-03-BR-09). Every change to a session, made under the store's lock (A1), increments the
  session's `Version` and captures a snapshot carrying it, plus a copy of the subscriber list; the
  callbacks run after the lock is released, so a slow or failing subscriber never holds up the store
  (each call is caught and logged). Two changes can then reach a tab in either order, so ordering is
  by version: each host screen keeps the highest version it has rendered and ignores any snapshot
  with a lower or equal one, and `Ended` (stamped with the final version) is terminal, after which
  nothing re-renders the session. This was chosen over an in-order delivery queue per subscriber
  because every snapshot is the whole state, so skipping a stale one loses nothing, and it needs no
  extra thread or queue per tab. `Subscribe(sessionId, onChanged, onEnded)` runs under the lock and
  returns either the current snapshot (with its version) or `Ended`, so a host screen whose session
  ended a moment earlier shows CAP-03-WARN-04 at once instead of waiting for an event that already
  fired. Host screens re-render with `InvokeAsync(StateHasChanged)` and unsubscribe in `Dispose`.
  The version rule lives in one small Core type, `SnapshotSequencer`: `Accept(snapshot)` says whether
  to render (false for a version at or below the last one accepted, and for everything once ended),
  `AcceptEnded()` is true once. Phase 3's host screen and `EntrantPlaceholder` each keep one
  (pre-build review Phase 2, M1). Entrant phones don't need every change, so they use
  `SubscribeEnded(sessionId, onEnded)`, which delivers only the end (and returns the current snapshot
  or `Ended` the same way); 500 phones are not sent every join (m10).
  Starfield updates are coalesced to at most one JS call per 250 ms per tab by a small
  `UpdateCoalescer` (UI, on `TimeProvider`, so it is unit-tested), so a burst of 500 joins doesn't send
  500 name lists (PR-OPS-12), well inside the 2-second rule. The old site's separate SignalR hub
  (`archive/original-site:PrizeWinner/Hubs/PrizeWinnerHub.cs`) is not ported.
- **A8 Host presence from the circuit's connection** (CAP-03-BR-05). The host screen attaches to
  presence and subscribes only once it is interactive, in `OnAfterRenderAsync(firstRender: true)`,
  never during prerender (a prerendered component has no circuit and is thrown away). A scoped
  `CircuitHandler` (`HostPresenceCircuitHandler`, UI) reports connection up and down for any circuit
  whose host screen has attached. Under the store's lock (A1) the session keeps the set of attached
  host circuits and whether each is connected. `hostAbsentSince` is set when the session is created
  (no host tab is attached yet), cleared when a host tab attaches or reconnects, and set again when
  the last attached, connected tab detaches or disconnects. A circuit leaves the set three ways: the
  host screen's `Dispose` calls `HostDetached(sessionId, circuitId)` when the tab navigates away
  (home, or anywhere else); `OnConnectionDownAsync` marks it disconnected; `OnCircuitClosedAsync`
  drops it for good. `OnConnectionUpAsync` marks it connected again only while the host screen is
  still attached. "A host tab" is a tab showing that session's host screen; a host-browser tab on the
  home page doesn't hold the session open. The presence API (pre-build review Phase 2, m3):
  `HostAttached(sessionId, circuitId)` returns `Attached`, or `SessionEnded` when the session is gone
  (nothing is attached, and the tab shows CAP-03-WARN-04); `HostDetached(sessionId, circuitId)`;
  `HostConnected(circuitId)`, `HostDisconnected(circuitId)` and `HostCircuitClosed(circuitId)`, which
  the circuit handler calls with the circuit's id only. The store keeps a circuit-to-session index
  under the same lock, so the handler needs no session id, and clears a session's circuits from it
  in the same locked step that ends the session. A circuit shows one host screen at a time:
  attaching it to another session detaches it from the first.
- **A9 Expiry measures elapsed time** (PR-DATA-07; CAP-03-BR-05, CFG-01). The service reads
  `TimeProvider.GetTimestamp()` and `GetElapsedTime`, never the wall clock, so clock changes don't
  move the deadline. `SessionExpiryService` (a `BackgroundService` in Core) checks every 15 seconds and
  ends sessions absent for CAP-03-CFG-01 or more, so a session ends at most 15 seconds late. Each
  tick catches and logs its own exception and the timer keeps running, so one failed sweep can't stop
  expiry for the life of the process (pre-build review Phase 2, m4). The sweep itself,
  `ExpireAbsentSessions()`, is a public method the timing tests call directly on a
  `FakeTimeProvider`; one test drives the hosted service and waits for its sweep signal (m5).
- **A10 Ending reaches every page through the same event** (CAP-03-IF-02). Host screens navigate to
  `/` on `Ended` (UC-03 step 6); other viewers of the join link show CAP-03-WARN-04. The host screen
  records its session id in the browser's `localStorage` (`pickaname.hostedSession`) and clears it
  before the host ends or replaces the session. The home page, and the join page on an unknown id,
  check that id with the server: if it names a session that is no longer live (expired, or lost in a
  restart), this browser was its host and gets the home page with CAP-03-WARN-04 (UC-02 2.alt.1),
  and the key is cleared. The decision is a pure function, `HostedSessionNotice.Decide(storedId,
  isLive, isHostOfLiveSession)` (UI), so it is unit-tested; the JS only reads and writes the key. This holds nothing on the server, survives a restart, and decides nothing
  about who is host (the cookie does that).
- **A11 Connection loss shows CAP-03-WARN-05; a lost circuit reloads** (CAP-03-UC-01 5.exc.1, UC-03
  4.exc.1, BR-10). A `ReconnectModal` component replaces Blazor's default reconnect UI. While
  disconnected or retrying it shows CAP-03-WARN-05 over the page, so a click can't reach the server
  and nothing is created or ended. When the server rejects the circuit (it restarted), the page
  reloads, which lands the host or entrant on CAP-03-WARN-04. When Blazor's reconnect gives up (the
  `failed` state), it shows CAP-03-WARN-05 with a **Reload** button; the reload brings the host back
  to the host screen through the cookie, or to CAP-03-WARN-04 if the session ended meanwhile (spec,
  CAP-03-WARN-05 and the Host screen row).
- **A12 QR code from QRCoder, as a PNG data URI** (PR-BIZ-03, PR-BIZ-02, PR-SEC-08). QRCoder 1.10.0,
  MIT (nuget.org, checked 2026-12-21), replaces the old site's QRCoderNetCore 1.0.0, a one-release
  fork that rendered through `System.Drawing`, which is Windows-only on .NET 6 and later. Core's
  `JoinLinkQrCode.CreatePngDataUri(string joinLink)` uses `PngByteQRCode`, which writes the PNG
  itself and never calls `System.Drawing`, ECC level Q as before. QRCoder's net8.0 dependency group
  still brings `System.Drawing.Common` 8.0.34 (MIT) in transitively (`dotnet nuget why`); it is
  loaded by nothing on Linux and adds no advisory (pre-build review Phase 2, m1); no QRCoder type appears in a public signature. An `<img src>` needs no
  `MarkupString`, so `HtmlEscapingGuardTests` stays exemption-free. Tests decode it with ZXing.Net
  (Apache-2.0, test project only).
- **A13 Starfield ported as is** (CAP-03 UI table; PR-SEC-08, PR-UI-12). `wwwroot/js/starfield.js` is
  the old file (`archive/original-site:PrizeWinner/wwwroot/js/starfield.js`, 147 lines, the
  stakeholder's own code) plus one read-only function, `currentNames()`, for E2E. Names are drawn
  with canvas `fillText`, which can't run markup. The CSS rules `.starfield-container`,
  `.starfield-content` and `.qr-panel` come from the old `app.css` (`.starfield-winner-overlay` is
  CAP-05's). The canvas is `aria-hidden`; the entrant count is text.
- **A14 Activity events** (PR-OPS-06, PR-OPS-07, PR-SEC-12, PR-ARCH-06; CAP-03-AE-01 to AE-03,
  NF-ACT-01 to 03, 06, 07). `UserActivity.Record` (`src/PickAName.Core/Telemetry/UserActivity.cs:35`)
  gains an overload taking an action category, an outcome and extra properties, and a master switch
  (`UserActivity:Enabled`, default true; NF-ACT-07). Events carry `sessionId` and the spec's
  properties, never the session name, entrant names or the host credential (AC-03-24). With no
  accounts, `actorUserId` is null. The service starts its own `Activity` from a Core `ActivitySource`
  when `Activity.Current` is null (circuit events and the expiry timer have no request), so each
  event carries a trace id; ServiceDefaults adds the source
  (`src/PickAName.ServiceDefaults/Extensions.cs:80`). Emission is wrapped so a logging failure is
  caught, logged and never fails the operation (NF-ACT-06). Services take an injectable
  `IActivityRecorder` (Core `Telemetry/`), whose real implementation, `UserActivityRecorder`, wraps the
  static `UserActivity` emitter, reads `UserActivity:Enabled` through `IOptionsMonitor`, starts the
  `Activity` and catches the failure; the service tests use a fake recorder, and the one real-emitter
  test registers an `ActivityListener` on the Core source (pre-build review Phase 2, m6, m12). Events are emitted on success only: a
  refused create (name too long) or a failed end emits nothing (CAP-03-DEC-14, a project override
  recorded in `cross-cutting-concerns.md`). A replaced session emits AE-02 with
  `endReason = Replaced` and the new one AE-01 with `replacedPreviousSession = true`; a restart emits
  nothing (Spec corrections).
- **A15 Configuration** (CAP-03-CFG-01 to 03). `RaffleSessionOptions` (Core) bound from
  `RaffleSessions`: `HostAbsenceLimitMinutes` 30 [5, 720], `MaxEntrants` 500 [10, 2000],
  `MaxNameLength` 60 [20, 200]; `[Range]` with `ValidateDataAnnotations` and `ValidateOnStart`, so a bad
  value stops startup instead of misbehaving. Options bind with
  `AddOptions<T>().BindConfiguration(section)`, which reads the host's `IConfiguration` when first
  resolved, so `AddCoreServices(this IServiceCollection)` keeps its signature (pre-build review
  Phase 2, m8). CAP-03-WARN-01 shows the configured length. A name's
  length is counted in user-perceived characters (text elements, `StringInfo.LengthInTextElements`)
  after trimming (CAP-03-BR-01); the input's `maxlength` is advisory only, and the service decides.
- **A16 Entrants and wins have a home for CAP-04 and CAP-05** (CAP-03-IF-01, IF-03, BR-11). A session
  holds an `Entrants` list (`EntrantId`, `Name`, `IsConnected`) and a `Wins` list (entrant id, when),
  with `TryAddEntrant` enforcing CAP-03-CFG-02 (BR-11) and `SetEntrantConnected`. CAP-04 and CAP-05
  add their rules (unique names, device reclaim, the draw pool) to the same service; the snapshot
  already carries the counts AE-02 and AE-03 need. Shaped now for CAP-04 and CAP-05, without their
  rules (pre-build review Phase 2, m11): an entrant carries an optional device credential hash
  (`TryAddEntrant(sessionId, name, deviceCredentialHash)`) and a `DisconnectedSince` timestamp set by
  `SetEntrantConnected`; each win records the pool round it was drawn in, and the session its current
  round, so CAP-05 can tell this round's winners from earlier ones; the snapshot has a nullable
  `Reveal` (winner and reveal start) that stays null until CAP-05. Nothing removes a disconnected
  entrant yet: that is CAP-04's rule.
- **A17 No abuse protection on Create Session, for now (decided 2026-12-21; a stakeholder exception
  to NF-SEC-11, CAP-03-DEC-10)** (PR-SEC-11). Create Session gets no human check, no rate limit and
  no cap on live sessions. Reason: a free, low-traffic site; revisit if it is abused. What still
  bounds it: one live session per browser (BR-04), 60-character names, 500 entrants per session, and
  sessions that expire 30 minutes after their host leaves. The risk is in Risks. If it changes, the
  likely shape is a per-address limit (`System.Threading.RateLimiting`, in the BCL) plus a
  live-session cap, each added to the spec first.
- **A21 The home page never shows the host screen (decided 2026-12-21, CAP-03-DEC-11)** (PR-UI-03).
  A browser hosting a live session that opens `/` sees CAP-03-WARN-03 with **Return to my session**
  and **End it and start a new one**. The host screen appears only at the join link: after a
  refresh or reconnect, when the host browser opens the join link, or after **Return to my session**.
  A projector tab is opened either way. This keeps the one path to starting a new drawing.
- **A22 Replace mode (decided 2026-12-21, CAP-03-DEC-12)** (PR-ARCH-04, PR-ARCH-05; CAP-03-BR-04,
  UC-01 2.alt.1.3 and 2.alt.1.4). **Let's Get Started** goes to `/new`; **End it and start a new one**
  goes to `/new?replace={sessionId}`, naming the session WARN-03 showed (its id is the public join id,
  not a secret). Opening the form ends nothing. On **Create Session** the form calls
  `Create(hostCredential, name, keepDisconnectedEntrants, replaceSessionId)`. The service, under the
  store's one lock (A1), ends the browser's live session as Replaced only when it equals
  `replaceSessionId`, then creates the new one. It returns `AlreadyHosting` (with the live session's
  id and name) when the browser hosts a live session and `replaceSessionId` is absent or names a
  different session, for example because another tab created one meanwhile. The form then shows
  CAP-03-WARN-03 again for that session, with **Return to my session** and **End it and start a new
  one** (which reopens the form in replace mode for it), and keeps the typed name. If the session
  being replaced ended meanwhile (`replaceSessionId` no longer live, browser hosts nothing), the
  create goes ahead as a plain create. Leaving the form changes nothing (AC-03-25).
- **A23 No third-party analytics (decided 2026-12-21, CAP-03-DEC-13)** (PR-SEC-12). The old site
  loaded Google Analytics in its `App.razor` (`archive/original-site:PrizeWinner/Components/App.razor`,
  the gtag.js block); the new `App.razor` loads none, and nothing is added for it. Usage questions
  go to the activity events (A14).
- **A24 One canonical hostname** (PR-SEC-09, PR-OPS-11). The host cookie is host-only and the join
  link is built from `App__BaseUrl`, so a host who creates on `picka.name` while the QR says
  `www.picka.name` would have two cookies and two "browsers". `CanonicalHostMiddleware` (UI, first in
  the pipeline, off in Development) answers a request whose host differs from `App:BaseUrl`'s with a
  301 to the same path and query on that host; `/health` paths are exempt, because probes and the
  deploy check call the app by other names. Join links stay built from `App__BaseUrl`. In production
  `App__BaseUrl` comes from `webPublicUrl` (`infra/modules/web-app.bicep:86`), set to
  `https://www.picka.name` at cutover (Cutover and rollout), so `picka.name` and the Azure hostname
  then redirect to `www.picka.name`. Until then `App__BaseUrl` is the Azure hostname and nothing
  redirects.
- **A18 What stays from the template** (PR-OPS-01, PR-OPS-06, PR-OPS-09, PR-DEL-06). Aspire (the
  AppHost now starts only the web app), ServiceDefaults (OpenTelemetry, health, `/health/version`),
  the build identity file, Key Vault (unused for now, free at this volume, ready for a secret such as
  a human-check key), MudBlazor, the environment banner, the error page. `/health/ready` loses its
  database check (`src/PickAName.UI/Program.cs:46`) and answers like `/health/live`.
- **A19 Data Protection keys stay in the container** (PR-OPS-05). The blob-backed key ring
  (`src/PickAName.UI/Program.cs:51-77`) existed so sign-in cookies survived restarts across replicas.
  With no sign-in, one replica, and sessions that end on restart anyway, it goes, and so does
  Azurite: nothing else used storage. The default ring under the app user's home
  (`src/PickAName.UI/Dockerfile:37`, `--create-home`) is enough: a new revision makes new keys, and a
  page from the old one reloads (A11). The host cookie is a plain random value, not Data Protection
  output, so it survives a deploy.
- **A20 Principles that assume a database or accounts** (README, "Adding or Changing a Principle";
  the domain owner confirms with the plan). Retired, with the reason "no database or accounts
  (overview, Known Constraints)": PR-DATA-01 to 06 and 08 to 14, PR-SEC-01 to 04, 07 and 13,
  PR-ARCH-08, PR-TEST-08, PR-DEL-05. Rewritten: PR-SEC-09 (cookies are set on HTTP responses: now the
  host cookie, not sign-in), PR-TEST-14 (the E2E reset clears the session store), PR-OPS-02 (stacks
  without containers), PR-OPS-09 (readiness has no database), PR-DEL-15 (no containers to remove),
  PR-TEST-13's guard list, PR-ARCH-10's example. Still applying unchanged: PR-DATA-07 (TimeProvider,
  A9), PR-ARCH-01 to 07, 09 and 11, PR-SEC-05, 06, 08, 10, 11, 12 and 14, and every UI, OPS, DEL, BIZ
  and TEST rule not named. PR-ARCH-02's planned `InterfaceLayeringTests` has no database access to
  look for; components call `RaffleSessionService`, never the store. No principle forbids what the
  spec requires. NF-SEC-11 is not met on purpose (A17, decided).

## Phases

### Phase 1 — Remove the database, accounts and permissions

Before building, run one clean-context review of this phase against the code as it stands then.

Needs: nothing. Leaves: a building app whose home page opens without signing in, every test green,
and `infra/` deployable without SQL or Storage.

**Code**
- [x] Delete `src/PickAName.Core/Data/` (`AppDbContext.cs`, `DesignTimeDbContextFactory.cs`, `Seeder.cs`,
      `TestDataReset.cs`), `src/PickAName.Core/Migrations/`, `src/PickAName.Core/Entities/AppUser.cs` and
      `src/PickAName.Core/Services/UserDirectoryService.cs` (CAP-01, CAP-02 shelved).
- [x] Delete `src/PickAName.Core/Services/Email/EmailSender.cs`: registered at
      `src/PickAName.Core/CoreServiceCollectionExtensions.cs:19-20` and used nowhere else (no other
      `IEmailSender` reference in `src/` or `tests/`). Remove those lines and the `UserDirectoryService` and
      `Seeder` registrations (`:16-17`); keep `TimeProvider.System` (`:15`).
- [x] `src/PickAName.Core/PickAName.Core.csproj:22-29`: remove the Identity EF, EF SqlServer and EF
      Design packages. Add `Microsoft.Extensions.Logging.Abstractions` and
      `Microsoft.Extensions.DependencyInjection.Abstractions` (MIT), each with a `PackageVersion` of
      10.0.16 in `Directory.Packages.props` to match the other Microsoft.Extensions pins: the global
      usings at `:10-11` compile today only because EF Core brings those assemblies in.
- [x] Delete `src/PickAName.Shared/Constants/AppClaims.cs`, `Permissions.cs`, `Roles.cs` and
      `Contracts/AuthContracts.cs`; the project stays, empty, for future DTOs. Remove
      `@using PickAName.Shared.Constants` (`src/PickAName.UI/Components/_Imports.razor:12`).
- [x] `src/PickAName.UI/Program.cs`: remove the context factory, scoped context, SQL enrichment and
      database health check (`:26-46`), the blob-backed Data Protection block (`:51-77`, A19), Identity,
      bearer tokens, the application cookie, the security stamp option, the permission policies and
      handler and cascading auth state (`:79-116`), the migrate-and-seed block (`:129-141`),
      `UseAuthentication` and `UseAuthorization` (`:165-166`), `MapAccountEndpoints` and `MapTokenEndpoints`
      (`:172-173`) and `RedirectOrStatus` (`:186-195`). Keep Key Vault (`:18-24`), the machine-path
      status-code switch (`:150-163`, still right for `/api/test` and `/health`), antiforgery, static
      assets, the components and the Development-only test endpoints.
- [x] `src/PickAName.UI/PickAName.UI.csproj:26-38`: remove the Aspire EF SqlServer, Aspire Blobs, Data
      Protection Blobs, EF health checks and EF Design packages; keep Key Vault configuration,
      Azure.Identity and MudBlazor. Fix the comment at `:3-7`.
- [x] Delete `src/PickAName.UI/Endpoints/AccountEndpoints.cs`, `TokenEndpoints.cs`,
      `src/PickAName.UI/Security/` (`Actor.cs`, `AppClaimsPrincipalFactory.cs`, `PermissionAuthorization.cs`),
      `Components/Pages/Authentication/Login.razor`, `Components/Pages/Admin/Users.razor`,
      `Components/Pages/AccessDenied.razor`, `AccessDeniedContent.razor`, `Components/RedirectToLogin.razor`
      and `Components/Layout/GuestLayout.razor` (used only by `Login.razor:4`). Remove the sign-in action
      constants (`src/PickAName.Core/Telemetry/UserActivity.cs:28-33`); `ActivityActor` stays.
- [x] `src/PickAName.UI/Endpoints/TestEndpoints.cs:14-36`: replace `reset-database` with
      `POST /api/test/reset-sessions`, which answers 200 and (from Phase 2) clears the store; keep the
      Development check inside the handler (PR-TEST-11).
- [x] `src/PickAName.UI/Components/Routes.razor:1-19`: `RouteView` instead of `AuthorizeRouteView`, with no
      `NotAuthorized` branch. `Error.razor:2` and `NotFound.razor:2` lose `[AllowAnonymous]`.
- [x] `src/PickAName.UI/Components/Layout/TopBar.razor:3,14-38`: drop `AuthorizeView`, the Users link, the
      user name and Sign out; keep the providers (PR-UI-13) and the title, linked to `/`.
- [x] `src/PickAName.UI/Components/Pages/Home.razor`: no `[Authorize]` (`:2`); the title "Pick-a-Name"
      and the line "Easily enroll and select winners during your events!" (static, PR-PROD-13) under a
      `data-testid="home"` root. Phase 3 adds the button.
- [x] `src/PickAName.UI/appsettings.json:6` and `appsettings.Staging.json:5-7`: remove the EF log level and
      the `Email` block.
- [x] `src/PickAName.AppHost/Program.cs:32-61,70-72`: remove SQL Server, Azurite, their references and
      waits, the data-port lookup and `Seed__SkipDevSeed`; keep the instance name, the UI port and
      `App__BaseUrl`. `PickAName.AppHost.csproj:3-7,17-20`: remove both hosting packages; fix the comment.
- [x] `Directory.Packages.props`: remove the versions no project uses any more (the SQL and Storage
      Aspire packages, EF Core, Identity EF, EF health checks, Data Protection Blobs, Azure.Storage.*,
      `Testcontainers.MsSql`); drop a security pin only when `dotnet nuget why` no longer finds its
      package, and rerun the vulnerable-package scan (PR-DEL-11). Done: pins kept for `MessagePack`
      (Aspire) and `Microsoft.Extensions.Validation` (MudBlazor); `System.Security.Cryptography.Pkcs`,
      `.Xml`, `SSH.NET`, `Microsoft.Bcl.Cryptography` and `Microsoft.Extensions.Identity.Core` dropped
      (`dotnet nuget why` finds none). The scan still reports one High in the AppHost, `YamlDotNet`
      18.1.0 (GHSA-r5w3-c3gf-w53h) through `Aspire.Hosting`; it isn't from this phase, and it fails CI's
      scan until pinned.

**Infrastructure and tooling**
- [x] `infra/main.bicep`: remove the `sql` and `storage` modules (`:118-143`), their parameters (`:35-43`,
      `:72-76`), the blob and queue settings and EF log level (`:184-187`), `sqlConnection` (`:190-192`), the
      connection string and Data Protection settings (`:216, :218`) and their outputs (`:228-230`); update
      the header (`:8-9`). Add `@maxValue(1)` with a one-line reason to `webMaxReplicas` (`:58`, A2).
      Delete `infra/modules/sql.bicep` and `infra/modules/storage.bicep`.
- [x] `infra/modules/web-app.bicep:20-24,89-108`: descriptions and probe comments stop mentioning
      migrations, SQL and a key ring in blobs; `maxReplicas` (`:24`) gets `@maxValue(1)` and says one
      replica holds every session (A2).
- [x] Delete `infra/modules/functions-app.bicep`: nothing in `infra/` or `tools/` references it (the
      Functions option wasn't chosen at setup).
- [x] `tools/azure-bootstrap.sh`: remove the Entra SQL admin group (`:15, :23, :91, :98`, the whole
      section `:123-137` including `add_to_group`, and its two calls at `:230-231`), the
      `databaseName` and `sqlAdmin*` parameters (`:103-104, :212-214`) and the migration notes (`:261-264`).
      `tools/project.conf:46-48`: remove `AZURE_SQL_DATABASE` and `AZURE_SQL_ADMIN_GROUP`; fix the
      `MAX_WORKTREES` comment (`:34`). Delete `tools/backup-prod.sh` and `tools/sql/scrub-credentials.sql`.
- [x] `tools/run-dev.sh:5, :26-27, :38, :466-467`: messages and comments stop promising SQL and Azurite
      containers. The container cleanup (`:323`) and data-port checks (`:135, :145-149`) are harmless
      with no containers and stay, so the slot logic doesn't change. `tools/e2e-shard.py:8, :39`: comments.
- [x] `.github/workflows/deploy-prod.yml`: the comment above "Unit tests" about SQL integration tests
      (`:85`), and the smoke test's comments that say `/health/ready` checks the database (`:292`,
      `:307`).
- [x] `tools/worktree.sh:765-766`: the migration refusal's advice names `tools/backup-prod.sh` and
      `--skip-seed`; reword it (the check itself never fires without migrations) or drop it with
      `--migration-verified`, and update `tools/test-worktree.sh:275-280` to match. **(decided,
      pre-build review)** Dropped: `assert_migrations_verified` and `ship --migration-verified` are
      gone; `test-worktree.sh` checks that `ship` now refuses the option; `CLAUDE.md` point 5 updated.
- [x] `tools/worktree.sh`: the header (`:6`, `:12-13`, `:31`, `:38-39`) and the `--skip-seed` (`:517`) and
      `--integration` (`:584`, `:633`, `:639`) options, which name SQL Server, seed data and
      Testcontainers; remove them or reword them, with `tools/test-worktree.sh` to match.
      **(decided, pre-build review)** Both removed everywhere: `worktree.sh` (header, `up`, `verify`,
      `run_verify` now takes `e2e_filter e2e_all unit`; the gate no longer filters on
      `TestCategory`), `builder-test-guard.py` and its message, `test-builder-test-guard.sh`,
      `run-dev.sh` (`--skip-seed`, `SkipDevSeed`), `test-worktree.sh` (new cases: `verify
      --integration` and `up --skip-seed` are refused), `coverage.sh`, `deploy-prod.yml`'s test filter,
      `docs/dev/agent-orchestration.md` and the other docs.
      `tools/test-builder-test-guard.sh:28-40`: the `--integration "ClassName~InvoiceSqlTests"` cases.
      `infra/modules/container-apps-environment.bicep:2-3` and `tools/verify-revision.sh:6, :9, :23,
      :55, :88`: comments about migrations.
- [x] `.claude/agents/ops.md:26` (mentions `az sql` and database work; list only here, edited by the
      main agent in this phase like the skills below).
- [x] Agent skills that describe SQL integration tests, migrations and `--migration-verified`:
      `.claude/skills/build-phase/SKILL.md` (`:44-45`, `:51`, `:66-72`, `:88-90`, `:102-105`),
      `.claude/skills/fix-bug/SKILL.md`, `.claude/skills/land-and-ship/SKILL.md` (`:8`, `:34-39`) and
      `.claude/skills/write-plan/SKILL.md` (`:29-34`). These are protected files: the main agent
      edits them in this phase, not a sub-agent.

**Pre-build review decisions** (2026-12-21; see Spec corrections, Pre-build review Phase 1)
- [x] `--integration` and `--skip-seed` removed entirely (no integration tests remain), with every
      tool, test script and doc that named them; `tools/test-*.sh` all pass.
- [x] The migration check and `ship --migration-verified` removed; `CLAUDE.md` point 5 and
      `test-worktree.sh` updated.
- [x] `'infra/**'` added to `deploy-prod.yml`'s push paths, so `SingleInstanceTests` runs in CI for an
      infra-only change (A2).
- [x] Stale references fixed: `infra/main.bicep` header (functions app, SQL, storage), `webExtraSettings`
      description, the "Registry, SQL, storage, vault" banner, the shared-settings comment;
      `tools/project.conf:1`, `:7-8`, `:40`; `PickAName.Core.csproj` and `AppHost/Program.cs`
      comments; `appsettings.Staging.json`; `docs/dev/ui-gotchas.md` (HttpContext note);
      `docs/WORKFLOW.md` (Deployment layer); `docs/principles/ai-agent-agreements.md` (the example
      citation); `tools/e2e-shard.py` docstring.
- [x] `.claude/` edits (protected; the main agent applies them): `agents/builder.md`, `agents/ops.md`,
      `skills/project-setup`, `discovery`, `build-phase`, `fix-bug`, `land-and-ship`, `write-plan`.
      The exact list is in the builder's report.
- [x] The dead sign-in/out helper `wwwroot/js/app.js` deleted with its script tag in `App.razor`;
      `TopBar.razor` lost its `IJSRuntime` and antiforgery injections.
- [x] `PageObjects/AppShell.cs` (with `UsersPage`) deleted; `Tests/HomePageTests.cs` added.
- [x] The test moved from `TokenSignInTests` keeps its name, `HealthVersionAnswersAnonymously`.
- [x] Verify uses `bash -n tools/azure-bootstrap.sh` and `az bicep build --file infra/main.bicep`
      (both pass), not `azure-bootstrap.sh --plan`.

**Tests**
- [x] Delete `tests/PickAName.Tests/Integration/` (`AppFactory.cs`, `MigrationTests.cs`, `SeedTests.cs`,
      `SqlServer.cs`, `TokenSignInTests.cs`), `TestHelpers/TestDb.cs`, `Services/UserDirectoryServiceTests.cs`,
      `Security/PermissionsTests.cs`, `Security/ReturnUrlTests.cs`, and the guards with nothing left to
      guard: `Architecture/DbContextPerOperationTests.cs`, `DecimalPrecisionTests.cs`, `ModelInspection.cs`,
      `E2EResetCoverageTests.cs`, `RouteAuthorizationSnapshotTests.cs` and `Fixtures/route-authorization.json`
      (A20).
- [x] `tests/PickAName.Tests/PickAName.Tests.csproj:22,25`: remove EF InMemory and Testcontainers; keep
      `Mvc.Testing` and `TimeProvider.Testing`; fix the comment at `:3-8`.
      `tests/PickAName.Tests/MSTestSettings.cs:1-2`: the comment about SQL containers and in-memory
      databases.
- [x] `tests/PickAName.Tests/Architecture/ProjectReferenceTests.cs:2,58`: read Core's assembly from
      `typeof(CoreServiceCollectionExtensions)` instead of `AppDbContext`; drop the Identity note at `:17-18`.
- [x] New `tests/PickAName.Tests/Web/HealthEndpointTests.cs` with a `WebApplicationFactory<Program>` (no
      database, so no Docker).
- [x] New `tests/PickAName.Tests/Architecture/SingleInstanceTests.cs` (A2, PR-TEST-12): reads
      `infra/main.bicep` (`webMaxReplicas`) and `infra/modules/web-app.bicep` (`maxReplicas`) and fails
      when either default is above 1 or either lacks `@maxValue(1)`, with a scan floor (both files
      found, both parameters found) and a planted violation.
- [x] E2E: delete `Tests/AuthenticationTests.cs`, `Tests/AuthorizationTests.cs`, `PageObjects/LoginPage.cs`
      and `Fixtures/TestUsers.cs`; delete `PageObjects/AppShell.cs` (and its `UsersPage` class; decided, pre-build review). Replace
      `Fixtures/DatabaseHelper.cs` with `StackReset.cs` calling `/api/test/reset-sessions`, from
      `PlaywrightTestBase.cs:20`; fix the comments in `AssemblyInfo.cs` and `PickAName.E2ETests.csproj:3-9`.

**Docs** (same commit, PR-DEL-09; after "Before any code" step 1)
- [x] `CLAUDE.md`: The Stack (Data, Identity, Local dev and Tests rows), the project table (Core, Shared,
      UI), How Changes Get Made points 4 and 5 (integration classes, `--migration-verified`), Where the
      Detail Lives (drop `data-access.md` and `authorization.md`).
- [x] Delete `docs/dev/data-access.md`, `docs/dev/authorization.md` and `infra/MIGRATION-SAFETY.md`. Update
      `docs/dev/local-dev.md` (no containers), `e2e-tests.md` (the reset), `unit-tests.md` (integration
      tests), `deploy-and-migrations.md` (no migrations), `common-errors.md` (SQL and Identity rows),
      `production-logs.md`, `infra/SETUP.md`, `infra/RUNBOOK-ROLLBACK.md`, both test folders' `CLAUDE.md`
      and `README.md`.
- [x] Principles per A20; `docs/plans/foundation-implementation.md`'s status notes that this plan
      removed its Phases 2 and 3.
- [x] Cross-cutting rows per "Before any code" step 1 (done in planning).
- [x] `docs/specs/01-cap-user-identity-authentication.md` and `02-cap-permission-based-authorization.md`:
      Status Shelved with a short blockquote saying why (done in planning, review round 1); after
      this phase the blockquote can say the code is gone.
- [x] Test data reset: no tables; the E2E reset is `/api/test/reset-sessions`.

**Unit tests** (expected values from the spec or hand arithmetic, never from running the code):
- [x] `HealthEndpointTests.ReadinessAnswersWithoutADatabase` and `HealthVersionAnswersAnonymously` (moved
      from `TokenSignInTests`, name kept; decided, pre-build review) — A18.
- [x] `SingleInstanceTests.WebAppNeverScalesPastOneReplica` and `TheGuardCatchesTwoReplicas` — A2.
- [x] `ProjectReferenceTests`, `HtmlEscapingGuardTests` and `BuildIdentityTests` still pass.

**Integration tests:**
- [x] None: there is no SQL Server, and the web host tests run with the unit tests.

**End-to-end tests:**
- [x] `HomePageTests.HomeOpensWithoutSigningIn` (`tests/PickAName.E2ETests/Tests/HomePageTests.cs`, page
      object `PageObjects/HomePage.cs`) — the home page answers at `/` with no redirect to a sign-in
      page (who can open it, not its words; PR-TEST-17). Written; runs in the final run.

**Users see:** nothing in production (not deployed). Locally, the home page opens without signing
in. **Verify:** after `./tools/worktree.sh up`, `docker ps` shows no containers for this instance and
`/health/ready` is 200; `az bicep build --file infra/main.bicep` succeeds; `bash -n
tools/azure-bootstrap.sh` passes (decided in the pre-build review: no `--plan` run, which needs
`az login`); CI is green on `main`. Checked 2026-12-21 in the worktree: no `pickaname` containers,
`/health/ready` 200, `/` 200 with no redirect, `/api/test/reset-sessions` 200, both bicep builds and
`bash -n` pass.

### Phase 2 — The in-memory session engine

Before building, run one clean-context review of this phase against the code as it stands then.

Needs: Phase 1 (Core without EF).

- [x] Packages, each with a `PackageVersion` in `Directory.Packages.props` (PR-BIZ-03): in Core,
      `Microsoft.Extensions.Options`, `Microsoft.Extensions.Options.ConfigurationExtensions`,
      `Microsoft.Extensions.Options.DataAnnotations` and `Microsoft.Extensions.Hosting.Abstractions`
      (10.0.16, MIT) and `QRCoder` (1.10.0, MIT); in the test project, `ZXing.Net` (0.16.11,
      Apache-2.0) and `StbImageSharp` (2.30.16, MIT or Unlicense, pure C#, to decode the PNG). Run the vulnerable-package scan after adding them (PR-DEL-11).
- [x] `src/PickAName.Core/AppOptions.cs` (A6): `BaseUrl` bound from `App`, validated at startup
      (absolute `https` outside Development, any absolute `http` or `https` URL in Development); a
      `PostConfigure` step trims the trailing slash and the validator only validates (m7);
      `http://localhost:5100` in `src/PickAName.UI/appsettings.Development.json`; set in the
      `WebApplicationFactory` tests' configuration.
- [x] `src/PickAName.Core/Sessions/RaffleSessionOptions.cs` (A15; CAP-03-CFG-01 to 03), bound in
      `AddCoreServices` with `AddOptions<T>().BindConfiguration(...)`, `ValidateDataAnnotations()` and
      `ValidateOnStart()`, so the method keeps its signature (m8); defaults in
      `src/PickAName.UI/appsettings.json`.
- [x] `Sessions/SessionIds.cs`: `NewSessionId()` (12 characters, base62, `RandomNumberGenerator.GetString`)
      and `IsWellFormed(string?)` (CAP-03-BR-07, A6); `HostCredential.Hash(string)` (SHA-256, A4).
- [x] `Sessions/RaffleSession.cs`: internal mutable state, changed only under the store's one lock
      (id, name, keepDisconnectedEntrants, host credential hash, attached host circuits and whether
      each is connected, absence start (set at creation, A8), entrants, wins, `Version`, subscribers) and the immutable `RaffleSessionSnapshot` (id, name, keepDisconnectedEntrants, join link,
      entrant names and count, win count). `EndReason`: HostEnded, Replaced, Expired (Restart is never
      raised; the process is gone). Data entity RaffleSession; A1, A16.
- [x] `Sessions/RaffleSessionStore.cs` (singleton, A1): the one `Lock` and both maps; add, find by id,
      find by host hash, remove from both maps in one locked step (BR-06), clear (for the E2E reset),
      count. No per-session or per-credential lock objects.
- [x] `Sessions/RaffleSessionService.cs` (singleton; result objects with `Success` and `ErrorMessage`,
      PR-ARCH-05):
      - `Create(hostCredential, name, keepDisconnectedEntrants, replaceSessionId)`: trims; refuses a name
        over CFG-03 with CAP-03-WARN-01 (BR-01) before touching any session; when the credential hosts
        a live session, ends it as Replaced first only if it equals `replaceSessionId`, otherwise
        returns `AlreadyHosting` with that session's id and name (BR-04, A22, UC-01 5.alt.1); creates
        it absent (A8); emits AE-01 after the lock is released. Refusals emit nothing (CAP-03-DEC-14).
        The name limit counts text elements after trimming (BR-01, A15). The whole check and create run
        under the store's one lock, so two tabs pressing Create together make one session.
      - `FindForHost(hostCredential)`; `Find(sessionId)`, null for unknown or malformed (BR-07);
        `ResolveViewer(sessionId, hostCredential)` returning `Host`, `Entrant` or `Ended` (BR-03, BR-12).
      - `End(sessionId, hostCredential)`: refuses another credential (BR-03); ends with HostEnded (UC-03
        step 4); emits AE-02.
      - `HostAttached(sessionId, circuitId)` returning `Attached` or `SessionEnded` (m3),
        `HostDetached(sessionId, circuitId)` (the host screen's `Dispose`), `HostConnected(circuitId)` /
        `HostDisconnected(circuitId)` (connection up and down) and `HostCircuitClosed(circuitId)`, through
        the store's circuit-to-session index (BR-05, A8).
      - `ExpireAbsentSessions()`: ends every session absent for CFG-01 or more (UC-04); emits AE-03.
      - `ExpireNow(sessionId)`: ends one session now with reason Expired and emits AE-03, for the test
        endpoint (m2).
      - `TryAddEntrant(sessionId, name)`, refusing past CFG-02 (BR-11), and `SetEntrantConnected` (A16),
        each raising `Changed`.
      - `Subscribe(sessionId, onChanged, onEnded)`: under the lock, returns the current snapshot (with
        its `Version`) or `Ended`, plus an `IDisposable` (A7, A10). `SubscribeEnded(sessionId, onEnded)`
        for entrant phones, the end only (m10).
      - Every operation above runs its check and its change under the store's one lock and raises
        events and activity records after releasing it, with the snapshot and version captured inside
        (A1, A7).
- [x] `Sessions/SessionExpiryService.cs`: a `BackgroundService` with a 15-second `PeriodicTimer` on the
      `TimeProvider` (A9), registered in `AddCoreServices`.
- [x] `Sessions/JoinLinkQrCode.cs` (A12): `CreatePngDataUri(joinLink)` with QRCoder.
- [x] `Sessions/SessionActivity.cs` (A14): AE-01 `RaffleSessionCreated` (Create: sessionId, hasName,
      keepDisconnectedEntrants, replacedPreviousSession), AE-02 `RaffleSessionEnded` (Delete: sessionId,
      entrantCount, winCount, endReason), AE-03 `RaffleSessionExpired` (SessionLifecycle: sessionId,
      entrantCount, winCount); the `UserActivity.Record` overload and `UserActivity:Enabled` switch; the
      Core `ActivitySource` added to tracing at `src/PickAName.ServiceDefaults/Extensions.cs:79`.
- [x] No creation limits (A17, decided): nothing to build; the code cites CAP-03-DEC-10 where a limit would go.
- [x] `src/PickAName.UI/Endpoints/TestEndpoints.cs` (Development only, checked in each handler,
      PR-TEST-11): `reset-sessions` clears the store without raising events;
      `POST /api/test/sessions/{id}/entrants` adds a named entrant (the CAP-04 stand-in);
      `POST /api/test/sessions/{id}/expire` ends that session now as if CFG-01 had passed;
      `GET /api/test/sessions/count`.
- [x] Test data reset: no tables; `reset-sessions` covers the whole store.
- [x] No component calls the service yet (ships dark, PR-DEL-12).
- [x] `Sessions/SnapshotSequencer.cs` (M1): `Accept(snapshot)` and `AcceptEnded()`, thread-safe, for
      Phase 3's host screen and `EntrantPlaceholder`.
- [x] `Telemetry/ActivityRecorder.cs` (m6): `IActivityRecorder`, `UserActivityRecorder`,
      `UserActivityOptions` (`UserActivity:Enabled`, default true) read through `IOptionsMonitor`;
      `Telemetry/CoreTelemetry.cs`, the Core `ActivitySource` (`PickAName.Core`).
- [x] `SessionExpiryService` catches and logs each tick's exception and keeps running (m4); it raises
      an internal `SweepFinished` signal after each sweep for its test (m5).
- [x] The entrant and win shapes for CAP-04 and CAP-05 (m11, A16): device credential hash,
      `DisconnectedSince`, wins tagged with their pool round, a nullable `Reveal` on the snapshot.
- [x] `HealthEndpointTests` and the new web host tests set `App:BaseUrl` in the factory
      (`TestHelpers/TestWebApp.cs`), not from a file the app also reads.
- [x] The vulnerable-package scan after adding the packages (PR-DEL-11):
      `dotnet list PickAName.CI.slnf package --vulnerable --include-transitive` finds none
      (2026-12-22).

**Unit tests** (`tests/PickAName.Tests/Sessions/`, `FakeTimeProvider`, values from the spec):
- [x] `RaffleSessionServiceTests.AC_03_01_CreateKeepsTheNameAndKeepDisconnectedDefaultsOn` — AC-03-01, BR-02.
- [x] `RaffleSessionServiceTests.AC_03_02_BlankOrSpacesOnlyNameMeansNoName` (null, "", "   ") — AC-03-02.
- [x] `RaffleSessionServiceTests.AC_03_03_SixtyCharactersAreAccepted` (60 characters, and the same padded
      with spaces, stored trimmed) — AC-03-03, BR-01.
- [x] `RaffleSessionServiceTests.AC_03_27_NamesAreCountedInUserPerceivedCharacters` (60 text elements
      mixing "🎉", "👍🏽", "é" written as e + combining accent, and "ñ": accepted; 61: refused with
      CAP-03-WARN-01) — AC-03-27, BR-01.
- [x] `RaffleSessionServiceTests.AC_03_04_SixtyOneCharactersAreRefused` (the exact CAP-03-WARN-01 text,
      store count 0, no AE-01) — AC-03-04, PR-TEST-03.
- [x] `RaffleSessionServiceTests.AC_03_05_KeepDisconnectedOffIsKeptAndHasNoSetter` — AC-03-05, BR-02.
- [x] `RaffleSessionServiceTests.AC_03_08_09_OnlyTheCreatingCredentialResolvesAsHost` (same, another,
      none) — AC-03-08, AC-03-09, BR-03, BR-12.
- [x] `RaffleSessionServiceTests.AC_03_10_HostEndRemovesTheSessionAndRaisesEnded` and
      `EndWithAnotherCredentialIsRefused` — AC-03-10, BR-03, BR-06.
- [x] `RaffleSessionServiceTests.AC_03_12_CreateWhileHostingIsRefusedWithoutReplace` (returns
      `AlreadyHosting` with the live session's id and name; it stays live; no event) — AC-03-12, BR-04.
- [x] `RaffleSessionServiceTests.ReplaceNamingAnotherSessionIsRefused` (another tab created a session
      after WARN-03 was shown: `replaceSessionId` names the old one, the browser now hosts a different
      one; `AlreadyHosting`, nothing ended) — BR-04, A22.
- [x] `RaffleSessionServiceTests.ReplaceOfASessionThatAlreadyEndedJustCreates` — A22.
- [x] `RaffleSessionServiceTests.AC_03_26_CreateWhileHostingFromTheFormReturnsAlreadyHosting` (no
      `replaceSessionId`; nothing created or ended; the result names the hosted session) — AC-03-26.
- [x] `RaffleSessionServiceTests.AC_03_25_ALongNameInReplaceModeEndsNothing` (61 characters with
      `replaceSessionId` set: refused, the old session still live and unchanged) — AC-03-25, BR-01, BR-04.
- [x] `RaffleSessionServiceTests.AC_03_13_ReplaceEndsTheOldSessionFirst` (old one ended as Replaced with
      `Ended` raised, new one live, ids differ, one AE-02 Replaced then one AE-01 with
      replacedPreviousSession) — AC-03-13, BR-04.
- [x] `RaffleSessionServiceTests.TwoSimultaneousCreatesMakeOneSession` — BR-04.
- [x] `RaffleSessionExpiryTests.AC_03_15_ReconnectingAt29MinutesResetsTheTimer` (absent 29:00, back,
      absent 29:00 again, 58 minutes after the first drop: still live) — AC-03-15, BR-05.
- [x] `RaffleSessionExpiryTests.AC_03_16_ThirtyMinutesAbsentEndsIt` (live at 29:59; ended by 30:15, one
      tick after 30:00; `Ended` raised with Expired; one AE-03) — AC-03-16.
- [x] `RaffleSessionExpiryTests.OneTabStillConnectedKeepsItLive` (two circuits, one drops for 31
      minutes) — BR-05.
- [x] `RaffleSessionExpiryTests.ATabThatLeftTheHostScreenNoLongerHoldsItOpen` (one circuit attached,
      then `HostDetached` as the tab goes home while its connection stays up: ended at 30:00 plus one
      tick) — BR-05, A8.
- [x] `RaffleSessionExpiryTests.AClosedCircuitIsDroppedAndAReconnectAfterDetachDoesNotReattach` — A8.
- [x] `RaffleSessionExpiryTests.ANewSessionStartsAbsent` (created, never attached: ends 30 minutes
      after creation) — A8, data entity hostAbsentSince.
- [x] `RaffleSessionConcurrencyTests.EndDuringSubscribeReportsEnded` (end and subscribe from two
      threads, many iterations: every subscriber either gets a snapshot and then `Ended`, or gets
      `Ended` from `Subscribe`; none is left waiting) — A7.
- [x] `RaffleSessionConcurrencyTests.CreateRacingEndLeavesOneConsistentState` (a replace-create and an
      end of the same session from two threads: afterwards the browser hosts at most one live session,
      both maps agree, and exactly the events for what happened were recorded) — A1, BR-04.
- [x] `RaffleSessionConcurrencyTests.ExpiryRacingReattachKeepsOrEndsConsistently` (at 30:00 an expiry
      sweep and a host attach race: either the session is live with the tab attached and no AE-03, or it
      ended with one AE-03 and the attach was refused; never ended with a tab attached) — A1, A8.
- [x] `RaffleSessionConcurrencyTests.StaleSnapshotsAreIgnoredByVersion` (`SnapshotSequencer` handed
      versions 3 then 2 accepts 3 only; nothing after `Ended`) — A7, M1.
- [x] `RaffleSessionServiceTests.NoPerBrowserBookkeepingRemainsAfterASessionEnds` (after host end,
      replace and expiry: the host-hash index and the session map are empty for that browser, and the
      store holds no other per-browser object) — A1, BR-06.
- [x] `RaffleSessionExpiryTests.TheLimitFollowsConfiguration` (5 and 720 minutes) — CFG-01.
- [x] `RaffleSessionExpiryTests.AcrossTheFallBackHourTheLimitIsStill30Minutes` (America/Chicago,
      2026-11-01, PR-TEST-04) — BR-05.
- [x] `RaffleSessionServiceTests.AC_03_17_19_UnknownOrMalformedIdsAreNotFound` (never existed, ended, 13
      characters, a slash, empty) — AC-03-17, AC-03-19, BR-07.
- [x] `SessionIdsTests.AC_03_20_IdsAreDistinctAndFromTheAlphabet` (10,000 ids: distinct, 12 characters,
      base62 only) — AC-03-20, BR-07.
- [x] `RaffleSessionServiceTests.AC_03_21_AnEndedSessionLeavesNothingInTheStore` (both maps empty, `Find`
      null, a held snapshot not updated) — AC-03-21, BR-06.
- [x] `RaffleSessionServiceTests.CAP_03_BR_11_The501stEntrantIsRefused` (500 accepted, the 501st refused,
      count 500) — BR-11, CFG-02.
- [x] `RaffleSessionOptionsTests.RangesAreEnforcedAtStartup` (4, 5, 720, 721 minutes; 9, 10, 2000, 2001
      entrants; 19, 20, 200, 201 characters) — CFG-01 to 03.
- [x] `SessionActivityTests.AC_03_24_EachLifecycleEventIsRecordedOnceWithoutNames` (a fake recorder over
      create, host end, expire and replace; exact properties; no session name, entrant name or credential
      in any value; a refused create and a refused end record nothing) — AC-03-24, CAP-03-DEC-14.
- [x] `UserActivityEmissionTests.TheRealEmitterWritesEachPropertyAndTheTraceId` (the real logging scope,
      PR-TEST-16) and `DisabledEmitsNothing` (NF-ACT-07).
- [x] `JoinLinkQrCodeTests.AC_03_01_TheQrCodeEncodesTheJoinLink` (takes the data URI from
      `CreatePngDataUri`, base64-decodes the PNG, decodes its pixels with StbImageSharp and reads the
      code with ZXing.Net; equals `https://www.picka.name/join/k7Qm2xVt9LpR`) — AC-03-01.
- [x] `AppOptionsTests.BaseUrlIsValidated_Refused` and `BaseUrlIsValidated_AcceptedAndTrimmed`
      (relative, `ftp`, `http` outside Development and empty are refused with the exact message; a
      trailing slash is trimmed) — A6, m7.
- [x] `RaffleSessionServiceTests.AChangeSendsEverySubscriberAHigherVersion` (an entrant added and a
      connected flag changed each reach both host tabs with version 2, then 3; an ended-only
      subscription hears neither) and `AddingAnEntrantToAnEndedOrUnknownSessionIsRefused` — A7, m9.
- [x] `RaffleSessionServiceTests.SubscribeEndedHearsOnlyTheEnd`, `ADisposedSubscriptionHearsNothing`,
      `AFailingSubscriberDoesNotStopTheOthers`, `TheNameLimitMessageNamesTheConfiguredLength`,
      `TheEntrantLimitFollowsConfiguration`, `AC_03_17_AnEndedIdIsNotFound` — A7, m10, CFG-02, CFG-03,
      BR-07.
- [x] `RaffleSessionExpiryTests.ExpireNowEndsItAsExpired` (m2) and
      `AttachingToAnotherSessionLeavesTheFirst` (m3).
- [x] `SessionExpiryServiceTests.TheTimerSweepsEvery15Seconds` (the hosted service on a
      `FakeTimeProvider`: no end at 29:45, ended by the 30:00 tick, awaited through the sweep signal)
      and `AFailingSweepIsLoggedAndTheNextTickRunsAnyway` (an error logged, the next tick runs) —
      A9, m4, m5.
- [x] `RaffleSessionOptionsTests.DefaultsAreTheSpecsValues` (30, 500, 60) — CFG-01 to 03.
- [x] `SessionIdsTests.IsWellFormedAcceptsOnly12AlphabetCharacters`,
      `AC_03_20_TwoSessionsInARowHaveDifferentLinks`, `TheCredentialIsKeptAsItsSha256` (the FIPS
      180-2 vector for "abc") — BR-07, AC-03-20, PR-SEC-10.
- [x] `UserActivityEmissionTests.AFailureToEmitIsLoggedAndNeverThrown` (NF-ACT-06) and
      `ServiceDefaultsTracesTheCoreSource` (A14, m12).
- [x] `SessionTestEndpointsTests` (`Web/`, in process): `EntrantsExpireCountAndResetDriveTheStore`
      and `TheAppRefusesToStartWithoutABaseUrl` — m2, PR-TEST-14, A6.

**Integration tests:**
- [x] None: nothing depends on SQL Server.

**End-to-end tests:**
- [x] None: no screen reaches the engine yet (PR-TEST-09, the change has no surface).

**Users see:** nothing. **Verify:** `/api/test/sessions/count` answers 0 on a fresh local stack.

### Phase 3 — The host's screens

Before building, run one clean-context review of this phase against the code as it stands then.

Needs: Phase 2.

- [x] `src/PickAName.UI/Security/HostBrowserMiddleware.cs` and `HostBrowser.cs` (A4, A5): the cookie, the
      credential put in `HttpContext.Items` for the same request, and the scoped service with
      `[PersistentState]` filled from `HttpContext.Items` during prerender and `RegisterPersistentService`,
      wired in `Program.cs` ahead of `MapRazorComponents` (`:82`). The credential is never logged.
- [x] `src/PickAName.UI/Security/CanonicalHostMiddleware.cs` (A24), first in the pipeline, off in
      Development, `/health` exempt.
- [x] `Components/Sessions/UpdateCoalescer.cs` (A7) and `Components/Sessions/HostedSessionNotice.cs`
      (A10), small UI classes the components call, so the timing and the was-host decision are
      unit-tested.
- [x] `Components/Pages/Home.razor` (`@rendermode InteractiveServer`): **Let's Get Started** goes to
      `/new` (shown only when this browser hosts no live session); for a browser hosting a live session the home page shows CAP-03-WARN-03 with
      **Return to my session** (goes to `/join/{id}`) and **End it and start a new one** (goes to
      `/new?replace={id}`, A22) in place of **Let's Get Started**, with the name when there is one
      (UC-01 2.alt.1, A21); it never shows the host screen itself.
      CAP-03-WARN-04 above the button when `localStorage` names a session that is no longer live (A10,
      UC-02 2.alt.1). The empty state per the UI table.
- [x] `Components/Pages/CreateSession.razor` (`@page "/new"`, optional `replace` query parameter, A22):
      **Session name** (a label tied to the input, PR-UI-12) and
      **Keep entrants who disconnect** (`MudSwitch`, on; PR-UI-05); `EditForm` for convenience while the
      service decides (PR-UI-06, PR-ARCH-04); CAP-03-WARN-01 under the field with the typed text kept
      (PR-UI-03, NF-ERR-03); **Create Session** disabled and showing progress while it works (UI
      table); on success, go to `/join/{id}`. In replace mode it passes `replaceSessionId`; the old
      session ends only when **Create Session** succeeds (2.alt.1.3, CAP-03-DEC-12), and leaving the form
      ends nothing (2.alt.1.4). On `AlreadyHosting` it shows CAP-03-WARN-03 for the session the service
      named, with **Return to my session** and **End it and start a new one**, and keeps the typed name
      (A22).
- [x] `Components/Pages/Join.razor` (`@page "/join/{SessionId}"`): `ResolveViewer` picks the host screen,
      the entrant placeholder (A6) or CAP-03-WARN-04 (BR-07). On an unknown id that matches the
      `localStorage` entry, go to `/` (A10). "Connecting…" until the circuit has the session (UI table).
- [x] `Components/Sessions/HostScreen.razor`: the session name above the QR panel (none when blank,
      AC-03-02); the QR image (with `alt` text) and the join link as text; the entrant count
      (`data-testid="entrant-count"`); "No one has joined yet. Scan the QR code to enter." at 0; **End
      session**; the starfield canvas behind (A13). Only once interactive, in
      `OnAfterRenderAsync(firstRender: true)` and never during prerender, it attaches to presence (A8)
      and subscribes (A7), showing CAP-03-WARN-04 at once if `Subscribe` returns `Ended`; it ignores
      snapshots older than the last version it rendered, writes `localStorage` (A10), goes home on
      `Ended`, and detaches and unsubscribes in `Dispose`. No control for the keep setting (BR-02,
      AC-03-05). At phone width the QR scales to the panel (PR-UI-01).
- [x] The End session confirm: a `MudDialog` with CAP-03-WARN-02's text and **End session** / **Cancel**
      (PR-UI-11, BR-08); confirming clears `localStorage`, then calls `End`.
- [x] `Components/Sessions/EntrantPlaceholder.razor`: the session name and a line that entry isn't open
      yet; on `Ended` it shows CAP-03-WARN-04 (UC-03 step 5, IF-02). CAP-04 replaces it.
- [x] `Components/Layout/ReconnectModal.razor` (with its `.razor.js`), placed in `App.razor` (A11):
      CAP-03-WARN-05 while disconnected or retrying; CAP-03-WARN-05 with **Reload** when reconnecting
      has failed; a reload on rejection.
- [x] `Security/HostPresenceCircuitHandler.cs` (A8), registered as a scoped `CircuitHandler`.
- [x] `wwwroot/js/starfield.js` (A13), loaded in `App.razor` (`:21-22`); `wwwroot/js/app.js` gains
      `hostedSession` get, set and clear (A10); `wwwroot/app.css` gains the starfield rules.
- [x] Every message is the spec's text (CAP-03-WARN-01 to 05), beside its control (PR-UI-03).
- [x] Test data reset: no tables; `reset-sessions` already clears the store.

**Pre-build review decisions** (2026-12-22; see Spec corrections, Pre-build review Phase 3)
- [x] M1: `HostBrowser` fills itself in its constructor from `HttpContext.Items` (through
      `IHttpContextAccessor`) and persists it; `Home`, `CreateSession`, `Join` and `HostScreen` treat an
      empty credential as "reload the page" (`Navigation.Refresh(forceReload: true)`) and never call
      `Create`, `End` or `FindForHost` with it. E2E `ABrowserThatStartedOnANotFoundPageCanCreate`.
- [x] M2: `starfield.init` calls `destroy` first (one loop, one resize observer); `ReconnectModal.razor.js`
      handles `paused` (WARN-05) and `resume-failed` (as `failed`); the resumed circuit's host screen
      attaches presence again. E2E `ACircuitResumeKeepsTheHostScreenWithOneStarfieldLoop` with
      `starfield.loopCount()`.
- [x] M3: Development-only `GET /api/test/sessions/{id}` returns `keepDisconnectedEntrants` (and
      `hostPresent`, for M2), never the name; asserted in `AC_03_01`, `AC_03_05`; unit test
      `SessionTestEndpointsTests.ASessionsKeepSettingIsReadableAndItsNameIsNot`.
- [x] M4: the canvas is in `HostScreen`'s markup at all times; `starfield.isRunning()` asserted in `AC_03_01`.
- [x] m1: scoped `CircuitIdentity` filled in `OnCircuitOpenedAsync`; `HostPresenceCircuitHandler` registered
      once as itself, `CircuitHandler` mapped to it.
- [x] m2: no `maxlength` on the session-name input.
- [x] m3: `HostBrowserMiddleware` runs only for endpoints with `ComponentTypeMetadata`;
      `HealthAndTestEndpointsSetNoCookie` covers `/_framework/blazor.web.js`, `/_blazor/negotiate` and a static asset.
- [x] m4: `wwwroot/js/app.js` created with its script tag in `App.razor`; stale line references fixed
      (`Program.cs`, `main.bicep` forwarded headers `:166`, the Code map, Cutover).
- [x] m5: `HostScreen.DisposeAsync` detaches presence and unsubscribes before `starfield.destroy`, and
      catches `JSDisconnectedException`.
- [x] m6: `PlaywrightTestBase.NewDeviceAsync()` (another browser context, closed in cleanup) and `NewTabAsync()`.
- [x] m7: the connection-down tests install their interception before `GotoAsync`, assert WARN-05 visible,
      try the click with `Force`, then read the session count from the test endpoint. The socket is
      closed from inside the page instead of through `RouteWebSocketAsync` (Spec corrections).
- [x] m8: `Join` prerenders only "Connecting…".
- [x] The host screen calls `starfield.updateNames(names)` with no winner argument and has no reveal.

**Unit tests:**
- [x] `HostBrowserCookieTests.APageRequestWithoutTheCookieGetsOne` (`WebApplicationFactory`: `HttpOnly`,
      `SameSite=Lax`, `Path=/`, 43 base64url characters) — BR-03, A4.
- [x] `HostBrowserCookieTests.AValidCookieIsKeptAndAMalformedOneReplaced` — BR-03.
- [x] `HostBrowserCookieTests.HealthAndTestEndpointsSetNoCookie` — A4.
- [x] `HostBrowserCookieTests.TheFirstRequestsPrerenderSeesTheIssuedCredential` (a request to `/` with
      no cookie: the value `HostBrowser` read during prerender equals the `Set-Cookie` value). The test
      observes it through `ConfigureTestServices`, replacing the scoped `HostBrowser` registration with
      a test subclass that records what it read; no production code changes for the test. — A5.
- [x] `CanonicalHostTests.OtherHostsRedirectToTheBaseUrlHost` (`picka.name/join/x?y=1` and the Azure
      hostname answer 301 to `https://www.picka.name/join/x?y=1`), `TheCanonicalHostIsServed`,
      `HealthIsNeverRedirected`, `DevelopmentNeverRedirects` — A24.
- [x] `UpdateCoalescerTests.ABurstWithin250MsSendsOneUpdateWithTheLatestNames` (`FakeTimeProvider`:
      10 changes in 200 ms give one call at 250 ms carrying the tenth list; a change at 600 ms gives a
      second call) and `AQuietChangeIsSentWithin250Ms` — A7, BR-09.
- [x] `HostedSessionNoticeTests` (stored id and not live: show WARN-04 and clear; stored id and live
      and this browser hosts it: no notice; no stored id: no notice; stored id differs from the
      browser's live session: no WARN-04, WARN-03 rules apply) — A10, AC-03-17, AC-03-18.

- [x] Also: `UpdateCoalescerTests.NothingIsSentAfterDispose`; `SessionTestEndpointsTests.ASessionsKeepSettingIsReadableAndItsNameIsNot` (M3).

**Integration tests:**
- [x] None: nothing depends on SQL Server.

**End-to-end tests** (written and building, 2026-12-22; ticked after the main agent's final run) (`tests/PickAName.E2ETests/Tests/HostSessionTests.cs`; page objects `HomePage`,
`CreateSessionPage`, `HostScreenPage`, `JoinPage`; a second browser context stands for another device,
a second page in the same context for another tab; entrants come from the test endpoint):
- [x] `AC_03_01_CreatingANamedSessionShowsTheHostScreen` (name, QR image present, join link matching
      `/join/[A-Za-z0-9]{12}$`, empty state, count 0) — AC-03-01.
- [x] `AC_03_02_ABlankNameShowsNoNameLine` — AC-03-02.
- [x] `AC_03_04_ALongNameIsRefusedBesideTheFieldAndKept` (session count stays 0) — AC-03-04.
- [x] `AC_03_05_TheKeepSettingHasNoControlOnTheHostScreen` — AC-03-05.
- [x] `AC_03_06_RefreshReturnsTheSameHostScreenAndEntrants` — AC-03-06 (winners come with CAP-05).
- [x] `AC_03_07_ASecondTabShowsTheHostScreenAndAnEntrantAppearsInBothWithinTwoSeconds` (the second tab opened from the join link, and a third through home and **Return to my session**; the count in both
      tabs with a 2,000 ms `Expect` timeout, BR-09; `starfield.currentNames()` includes the name) — AC-03-07.
- [x] `AC_03_08_TheHostOpeningTheJoinLinkSeesTheHostScreen` — AC-03-08.
- [x] `AC_03_09_AnotherBrowserSeesNoHostControls` — AC-03-09.
- [x] `AC_03_10_EndingSendsHostTabsHomeAndShowsEndedElsewhere` (two host tabs, one other browser, then
      the link again) — AC-03-10.
- [x] `AC_03_11_CancelLeavesTheSessionLive` — AC-03-11.
- [x] `AC_03_12_HomeWhileHostingOffersReturnOrReplace` (the home page in a hosting browser shows WARN-03, not the host screen) — AC-03-12.
- [x] `AC_03_13_ReplacingEndsTheOldSessionForItsEntrants` (the old link shows WARN-04 in the other
      browser; the new link differs, AC-03-20) — AC-03-13.
- [x] `AC_03_14_ReturnShowsTheExistingHostScreen` — AC-03-14.
- [x] `AC_03_25_BackingOutOfReplaceLeavesTheSessionLive` (End it and start a new one, then back to
      home: WARN-03 still names the old session, its link still shows the entrant view in the other
      browser) — AC-03-25.
- [x] `AC_03_26_ReplaceAfterAnotherTabCreatedShowsWarn03Again` (two tabs at WARN-03; one replaces; the
      other's Create shows WARN-03 for the newer session with its typed name kept; also the form opened
      at `/new` while hosting) — AC-03-26, A22.
- [x] `AFirstTimeBrowserCreatesWithoutAReload` (a fresh context: home, create, host screen; then a
      refresh still shows the host screen) — A5.
- [x] `AC_03_16_17_ExpiryShowsEndedToEntrantsAndTheReturningHost` (the expire test endpoint) — AC-03-16,
      AC-03-17.
- [x] `AC_03_18_AfterARestartTheHostAndOldLinkShowEnded` (`reset-sessions` stands in for the lost memory;
      the host's reload lands on home with WARN-04, the other browser's reload shows WARN-04) — AC-03-18.
- [x] `AC_03_19_AnUnknownLinkShowsEnded` — AC-03-19.
- [x] `AC_03_22_CreateWithTheConnectionDownShowsCantReach` (the circuit's WebSocket closed from inside the page
      and every `/_blazor` HTTP request aborted, so neither reconnecting nor long polling gets through;
      session count stays 0; see Spec corrections, Pre-build review Phase 3) — AC-03-22.
- [x] `AC_03_23_EndWithTheConnectionDownKeepsTheSession` (the same blocking of the socket and HTTP) — AC-03-23.
- [x] `ABrowserThatStartedOnANotFoundPageCanCreate` (a 404 page, **Go home**, create) — pre-build review M1.
- [x] `ACircuitResumeKeepsTheHostScreenWithOneStarfieldLoop` (`Blazor.pauseCircuit()` and `resumeCircuit()`: still the
      host screen, `starfield.loopCount()` is 1, presence back per the test endpoint, a new entrant still arrives) — M2.
- [x] `HomeCreateFormAndHostScreenFitEveryWidth` (a data-driven test at 375, 768, 1024, 1280 and 1920 px:
      every control of the home page, the create form and the host screen visible and reachable, no
      horizontal page scroll) — PR-UI-01, NF-ACC-01.
- AC-03-15, AC-03-21, AC-03-24, and AC-03-20 beyond AC-03-13's check, are unit-tested only: they are
  timer, randomness, storage and telemetry rules with no screen of their own.
- A real restart (the reload when the server rejects the circuit, A11) is not automated: restarting
  the web process from inside a test would take down the stack the suite is running on, which
  `worktree.sh` owns. `AC_03_18` covers what the page does after the reload; the reload itself is
  checked by hand under Verify. The reconnect-failed **Reload** state is also checked by hand: Blazor
  gives up only after its full retry schedule, too long for the suite.

**Users see:** on a deployed environment, the whole host flow: create, the QR and starfield screen,
return after a refresh or in another tab, End session. **Verify** (on the local stack until cutover,
then in production): the Aspire dashboard's structured logs (in production,
`AppTraces | where Message startswith 'UserActivity'`) show one `RaffleSessionCreated` per create and
one `RaffleSessionEnded` per end, with no session name; restarting the `ui` resource from the dashboard
reloads an open host tab onto CAP-03-WARN-04.

## Cutover and rollout

None of these steps is part of a phase. **(decided 2026-12-21)** www.picka.name moves to the new
app only after CAP-04 and CAP-05 have shipped; production runs one always-on replica (A3).

1. Run `tools/azure-bootstrap.sh` (after Phase 1 it creates no SQL or Storage), with `webPublicUrl`
   empty, so `App__BaseUrl` is the Azure hostname and the canonical-host redirect (A24) does nothing.
   Set `PRODUCTION_URL` in `tools/project.conf` to that Azure address; check `/health/version` there.
2. Ship and test the full flow at that address, including a deploy during a live session (expected:
   hosts and entrants land on CAP-03-WARN-04).
3. Only once CAP-04 and CAP-05 have shipped (decided): move DNS for `www.picka.name` (CNAME) and
   `picka.name` (A record and the TXT verification record) off `pickaname.azurewebsites.net`, then
   bind both with managed certificates (`az containerapp hostname bind --validation-method TXT`,
   `infra/SETUP.md`) and record them in `webCustomDomains` (`infra/main.bicep:59`), or the next
   `--infra` removes them.
   Moving DNS earlier would take entering and drawing away from a site that has them today. Do it at
   a quiet time: for the few minutes between the DNS change and the managed certificate being issued,
   `https://www.picka.name` fails with a TLS error.
4. In the same sitting, set `webPublicUrl` to `https://www.picka.name` (`infra/main.bicep:56`),
   preview with `./tools/azure-bootstrap.sh --plan` (and the apps what-if `infra/SETUP.md` asks for)
   and apply with `./tools/azure-bootstrap.sh --infra`, so `App__BaseUrl` (join links, QR codes) is `https://www.picka.name` and
   `picka.name` and the Azure hostname redirect there (A24); set `PRODUCTION_URL` to
   `https://www.picka.name` and commit it. Check: `curl -sI https://picka.name/` answers 301 to
   `https://www.picka.name/`, a new session's join link starts with `https://www.picka.name/join/`,
   and `/health/version` answers on `www`.
5. A week after the move, stop the old App Service site by hand (it isn't in `infra/`).

**Rollback:** until step 5, point `www.picka.name` and `picka.name` back at
`pickaname.azurewebsites.net`; the old App Service site stays up for that week for exactly this.

Don't set `webPublicUrl` to `www.picka.name` before DNS points at the new app: the Azure hostname
would then redirect visitors to the old site.

## Risks

| Risk | Mitigation |
|---|---|
| A deploy or platform restart mid-event ends every live session | Accepted (CAP-03-DEC-09). Ship outside event hours; pages land on CAP-03-WARN-04 instead of hanging (A11) |
| Someone raises the replica count and sessions split across replicas | `@maxValue(1)` and `SingleInstanceTests` (A2) |
| Scale-to-zero is turned on to save money and drops sessions | A3 (decided) says why production stays at one always-on replica |
| No bot check or rate limit on Create Session (A17, NF-SEC-11 exception): a script minting cookies can create sessions until memory runs out, or spam the site | Accepted for a free, low-traffic site (CAP-03-DEC-10). Bounded per session (60-character name, 500 entrants) and by 30-minute expiry; watch `RaffleSessionCreated` counts in Application Insights after cutover and revisit if abused. A restart clears every session |
| A browser that blocks cookies gets a new credential on every page load, so it can create a session (the first request's prerender sees the issued value, A5) but loses host status on a refresh or in a second tab, and its session then expires 30 minutes later | Rare on the host's own laptop; the open tab keeps working. Add help text if it comes up |
| Visitors reach the app under two hostnames (apex and `www`) and get two host cookies | `CanonicalHostMiddleware` redirects to the `App__BaseUrl` host (A24); cutover steps 3–4 |
| 500 entrant circuits on 0.5 vCPU / 1 GiB | CAP-04's plan load-tests a full session before cutover (PR-OPS-12) |
| Playwright's WebSocket routing can't sever the circuit as planned | Happened (Phase 3 build): a routed socket closing kills Playwright for .NET 1.51. The tests close the circuit's socket from inside the page (an init script keeps a handle to it) and abort `/_blazor` HTTP requests, so neither reconnecting nor long polling gets through (Spec corrections, Pre-build review Phase 3) |

## Spec corrections

### Planning (2026-12-21, overview v1.2.0)

- CAP-03 header: Implementation Plan links this file.
- CAP-03-BR-01 and CAP-03-WARN-01: the 60-character limit is CAP-03-CFG-03's default, so the rule
  and message follow the configured value.
- CAP-03-UC-01 2.alt.1.3 and AC-03-24: replacing a session emits CAP-03-AE-02 with endReason
  Replaced, as AE-02's endReason property already implied.
- CAP-03-BR-05: a host tab "connected to a live session" is a tab showing that session's host screen.
- CAP-03-BR-10: a restart emits no activity event (the process is gone).

### Stakeholder answers (2026-12-21)

- CAP-03-DEC-10 added: no abuse protection on Create Session for now, an exception to NF-SEC-11.
- CAP-03-DEC-11 added: a hosting browser opening the home page sees CAP-03-WARN-03, not the host
  screen. CAP-03-UC-02 step 1 no longer lists the home page; a second tab reaches the host screen
  through **Return to my session** or the join link. AC-03-07 reworded to match.
- `cross-cutting-concerns.md`: NF-SEC-01 to 03, NF-SEC-07 to 09, NF-AUD-01 to 03, NF-DATA-01, 02,
  07 and 08 marked Removed (2026-12-21, no accounts / no persistent data); NF-ACT-04, 05 and 08
  recorded as project overrides; NF-SEC-11 and NF-DR-01 carry their exceptions (CAP-03-DEC-10,
  CAP-03-DEC-09).

### Round 1 (2026-12-21, overview v1.3.0)

- CAP-03-DEC-12 added (stakeholder): **End it and start a new one** ends the old session only when the
  new one is created. CAP-03-UC-01 2.alt.1.3 rewritten, 2.alt.1.4 added (backing out leaves it live),
  the Replaced state transition and CAP-03-BR-04 amended, AC-03-25 added and traced to BR-04 and UC-01
  2.alt.1. Plan: A22, Phase 2 `Create(..., replaceSessionId)`, Phase 3 form and tests.
- CAP-03-DEC-13 added (stakeholder): no third-party analytics; the old site's Google Analytics is
  dropped. Current vs. New Behavior row added. Plan: A23.
- CAP-03-DEC-14 added: activity events apply to these anonymous actions as CAP-03 specifies, success
  only; a refused create or failed end emits nothing; NF-ACT-04, 05 and 08 do not apply. AC-03-24
  amended. `cross-cutting-concerns.md` project-override note now cites it. Plan: A14 and tests.
- WARN-03 made consistent with CAP-03-DEC-11: UC-01 step 1 and 2.alt.1.1, the Home row of the UI
  table, the CAP-03-WARN-03 trigger and AC-03-12 now say it appears when a hosting browser opens the
  home page, in place of **Let's Get Started**. Overview glossary "Host browser" updated.
- RaffleSession.name constraint follows CAP-03-CFG-03.
- CAP-01 and CAP-02 spec files marked Shelved with a blockquote, matching the overview.
- Overview: version 1.3.0, changelog rows in descending order with a 1.3.0 row.
- Plan only (no spec change): host presence detaches on leaving the host screen (A8); the first
  request's prerender reads the issued credential (A5); canonical-host redirect and cutover steps for
  `webPublicUrl` and `PRODUCTION_URL` (A24); A5's enhanced-navigation description corrected; packages
  and licenses listed; cost includes the registry (about $15 a month); stale references to deleted
  files listed in Phase 1; `maxReplicas` capped in `web-app.bicep` too; connection-loss tests block
  `/_blazor` HTTP; unit tests for the update coalescing and the was-host notice; why the real restart
  path isn't automated.

### Round 2 (2026-12-21, overview v1.4.0)

- CAP-03-UC-01 5.alt.1 added: Create Session while the browser already hosts a live session (the form
  opened at its address, or another tab created or replaced one) shows CAP-03-WARN-03 for the hosted
  session and keeps the typed name; AC-03-26 added and traced to BR-04 and UC-01 5.alt.1;
  CAP-03-WARN-03's trigger updated.
- CAP-03-BR-01, CAP-03-CFG-03 and UC-01 3.exc.1: names are counted in user-perceived characters after
  trimming, and the input's limit is advisory; AC-03-27 added (emoji and accented names at the
  boundary).
- AC-03-24 reworded: create, host end and expiry record one event each; a replace records one AE-02
  (Replaced) for the old session and one AE-01 (replacedPreviousSession = true) for the new one.
- RaffleSession.hostAbsentSince: set at creation, cleared when a host tab attaches, set again when the
  last host tab detaches or disconnects.
- CAP-03-WARN-05 and the Host screen row of the UI table: when reconnecting gives up, CAP-03-WARN-05
  shows with **Reload**.
- CAP-03-IF-02's trigger cites CAP-03-UC-01 2.alt.1.3.
- Overview: glossary "Session" lists every way a session ends; version 1.4.0 with a changelog row.
- Plan only (no spec change): one lock over the whole session store, `Subscribe` returning the current
  snapshot or `Ended`, versioned snapshots for ordering, and concurrency tests (A1, A7, A8, Phase 2);
  presence attaches only once interactive (A8, Phase 3); `App:BaseUrl` bound and validated in Core
  (A6); the reconnect-failed state (A11); exact `azure-bootstrap.sh` lines and `bash -n` and `--plan`
  in Phase 1 Verify; more stale references in Phase 1; the QR test decodes the real PNG
  (StbImageSharp); how the first-request credential test observes `HostBrowser`; E2E at all five
  widths; the TLS gap and the rollback line in Cutover; the Round 1 bullet that `$` expansion had
  mangled is restored; each phase opens with the pre-build review line.

### Pre-build review Phase 1 (2026-12-21)

No blocking issues. The minor items, resolved as decisions (plan only, no spec change):

- `--integration` and `--skip-seed` are removed entirely, not reworded: no integration tests remain
  and nothing is seeded (`tools/worktree.sh`, `tools/builder-test-guard.py`,
  `tools/test-builder-test-guard.sh`, `tools/run-dev.sh`, `tools/test-worktree.sh`, the docs).
- The migration check and `ship --migration-verified` are removed; `CLAUDE.md` point 5 and
  `tools/test-worktree.sh` follow.
- `'infra/**'` is in `deploy-prod.yml`'s push paths so `SingleInstanceTests` runs for infra-only
  changes (A2).
- More stale references fixed (main.bicep header and comments, `project.conf`, the Core and AppHost
  comments, `appsettings.Staging.json`, `ui-gotchas.md`, `WORKFLOW.md`, `ai-agent-agreements.md`,
  `e2e-shard.py`). `.claude/` edits are listed for the main agent (protected files).
- The dead `wwwroot/js/app.js` sign-in helper and `TopBar`'s unused injections are deleted.
- `PageObjects/AppShell.cs` and `UsersPage` are deleted; the new E2E test is
  `tests/PickAName.E2ETests/Tests/HomePageTests.cs`.
- The test moved from `TokenSignInTests` keeps its name: `HealthVersionAnswersAnonymously`.
- Phase 1's Verify drops `azure-bootstrap.sh --plan` (it needs `az login`); `bash -n` and
  `az bicep build` stand in.

### Pre-build review Phase 2 (2026-12-22)

One major and twelve minor items, resolved as decisions (plan only, no spec change):

- **M1** A Core `SnapshotSequencer` holds the version rule (`Accept(snapshot)`, `AcceptEnded()`); Phase 3's
  host screen and `EntrantPlaceholder` use it, and `StaleSnapshotsAreIgnoredByVersion` tests it (A7).
- **m1** QRCoder 1.10.0 brings `System.Drawing.Common` (8.0.34, MIT) in transitively; `PngByteQRCode`
  never loads it. A12 reworded; the vulnerable-package scan is clean.
- **m2** `ExpireNow(sessionId)` ends a session as Expired and emits AE-03, behind
  `POST /api/test/sessions/{id}/expire` (Development only).
- **m3** The presence API is stated in A8: the circuit handler passes the circuit id, the store keeps a
  circuit-to-session index under the same lock and clears it when a session ends, and `HostAttached`
  returns `SessionEnded` for an ended session.
- **m4** The expiry service catches and logs each tick's exception and keeps running; tested.
- **m5** Timing tests call `ExpireAbsentSessions()` directly on `FakeTimeProvider`; one test drives the
  hosted service and awaits its sweep signal.
- **m6** `IActivityRecorder` wraps the static `UserActivity` emitter and reads `UserActivity:Enabled`
  through options; the real-emitter test registers an `ActivityListener`; service tests use a fake.
- **m7** `App:BaseUrl`'s trailing slash is trimmed in a `PostConfigure` step; validation only validates.
- **m8** Options bind with `AddOptions<T>().BindConfiguration(...)`, so `AddCoreServices` keeps its
  signature (A15).
- **m9** Tests added: a change reaches every subscriber with a higher version; adding an entrant to an
  ended or unknown session is refused.
- **m10** `SubscribeEnded` gives entrant phones the end only (A7).
- **m11** Entrants carry a device credential hash and `DisconnectedSince`; wins record their pool round;
  the snapshot has room for the reveal. No CAP-04 or CAP-05 rule is implemented (A16).
- **m12** Core's `ActivitySource` is added at `src/PickAName.ServiceDefaults/Extensions.cs:80`.

### Pre-build review Phase 3 (2026-12-22)

Four major and eight minor items, resolved as decisions (plan only, no spec change):

- **M1** A circuit that started on a page the cookie middleware didn't run for (a 404) has no host
  credential. `HostBrowser` fills itself from `HttpContext.Items` in its constructor and persists it;
  components treat an empty credential as "reload the page" and never call the service with it.
- **M2** .NET 10 can pause and resume a circuit, which builds a new circuit for the same page:
  `starfield.init` is idempotent (it calls `destroy` first), the reconnect UI handles `paused` and
  `resume-failed`, and the new circuit's host screen attaches presence again.
- **M3** `GET /api/test/sessions/{id}` (Development only) returns `keepDisconnectedEntrants`, never the
  name, for `AC_03_01` and `AC_03_05`.
- **M4** The canvas is always in the host screen's markup; `starfield.isRunning()` proves the loop runs.
- **m1** A scoped `CircuitIdentity` carries the circuit id from the circuit handler to the host screen;
  the handler is registered once and `CircuitHandler` maps to it.
- **m2** No `maxlength` on the name input: browsers count UTF-16 units; CAP-03-CFG-03 counts
  user-perceived characters on the server.
- **m3** The cookie middleware runs only for component page requests (endpoint metadata).
- **m4** `wwwroot/js/app.js` is created (Phase 1 deleted the old one); stale line references fixed.
- **m5** The host screen detaches and unsubscribes before destroying the starfield, and tolerates a gone circuit.
- **m6** A second-browser-context helper in `PlaywrightTestBase`, closed in cleanup, for CAP-04 too.
- **m7** Connection-down tests intercept before opening the page, assert WARN-05, force the click and
  check the session count through the test endpoint.
- **m8** The join page prerenders only "Connecting…".
- The host screen sends names to the starfield with no winner; the reveal is CAP-05's.

Decisions made while building (plan only, no spec change):

- `RouteWebSocketAsync` can't sever the circuit in Playwright for .NET 1.51: when a routed socket
  closes, the client throws `KeyNotFoundException` in `WebSocketRoute.OnMessage` (the close event has
  no code) and the Playwright connection dies; the browser's offline mode leaves an open WebSocket
  alone. The tests use an init script that keeps a handle to each `/_blazor` socket and close it from
  the page with code 4000, while `RouteAsync` aborts every `/_blazor` HTTP request (the negotiate step
  of every reconnect, and long polling). Checked by hand: WARN-05 shows, nothing is created or ended,
  and the circuit comes back when the block lifts.
- The test endpoint also returns `hostPresent` (`RaffleSessionService.IsHostPresent`, the absence
  timer stopped), so the resume test can prove presence came back (M2).
- `Home` and `CreateSession` carry `data-interactive="yes"` once their circuit has rendered, so tests
  wait for the circuit on a marker instead of network idle.
- WARN-03's choices are one `AlreadyHostingNotice` component, used by the home page and the create form;
  WARN-04 is `SessionEndedNotice`. The End confirm is `EndSessionDialog` (a `MudDialog`).
- The placeholder's line is "Entry for this drawing isn't open yet." (static, replaced by CAP-04).

## Code map

| Area | Files |
|---|---|
| Startup and middleware | `src/PickAName.UI/Program.cs` (Key Vault `:16-20`, persistent `HostBrowser` and the circuit handler `:30-43`, canonical host `:49-52`, machine paths `:63-74`, host cookie `:77`, components `:82`); `src/PickAName.UI/Security/CanonicalHostMiddleware.cs` |
| Local stack | `src/PickAName.AppHost/Program.cs` (UI `:28-36`, base URL `:36`) |
| Telemetry, health, version | `src/PickAName.ServiceDefaults/Extensions.cs` (health `:33-61`, tracing sources `:80-83`) |
| Activity events | `src/PickAName.Core/Telemetry/UserActivity.cs:55`; from Phase 2 `src/PickAName.Core/Sessions/SessionActivity.cs` |
| Session engine (Phase 2) | `src/PickAName.Core/Sessions/` |
| Host credential and presence (Phase 3) | `src/PickAName.UI/Security/HostBrowserMiddleware.cs`, `HostBrowser.cs`, `CircuitIdentity.cs`, `HostPresenceCircuitHandler.cs` |
| Screens (Phase 3) | `src/PickAName.UI/Components/Pages/Home.razor`, `CreateSession.razor`, `Join.razor`, `Components/Sessions/` (`HostScreen`, `EntrantPlaceholder`, `EndSessionDialog`, `AlreadyHostingNotice`, `SessionEndedNotice`, `UpdateCoalescer`, `HostedSessionNotice`), `Components/Layout/ReconnectModal.razor` and `.razor.js` |
| Starfield and browser helpers | `src/PickAName.UI/wwwroot/js/starfield.js`, `js/app.js`, `app.css` |
| Test endpoints | `src/PickAName.UI/Endpoints/TestEndpoints.cs` |
| Infrastructure | `infra/main.bicep` (replicas `:47-50`, public URL `:56`, custom domains `:59`, forwarded headers `:166`), `infra/modules/web-app.bicep` (`App__BaseUrl` `:86`, scale `:113-115`) |
| Old site, for porting | branch `archive/original-site`: `PrizeWinner/Components/Pages/Home.razor`, `wwwroot/js/starfield.js`, `wwwroot/app.css`, `Hubs/PrizeWinnerHub.cs` |
| Guard tests | `tests/PickAName.Tests/Architecture/` |
| E2E fixtures and page objects | `tests/PickAName.E2ETests/Fixtures/` (`PlaywrightTestBase` with `NewTabAsync` and `NewDeviceAsync`, `TestApi`), `PageObjects/` (`HomePage`, `CreateSessionPage`, `HostScreenPage`, `JoinPage`) |

## External references

- ASP.NET Core 10, prerendered state persistence: `[PersistentState]`, `RegisterPersistentService` with
  an interactive server render mode, and state protected by Data Protection for interactive server
  (learn.microsoft.com, aspnetcore-10.0, checked 2026-12-21).
- ASP.NET Core 10, Blazor SignalR guidance and the reconnection UI (learn.microsoft.com, checked
  2026-12-21).
- Playwright for .NET, `Page.RouteWebSocketAsync`, added in 1.48; the suite pins 1.51.0
  (playwright.dev, checked 2026-12-21).
- Azure Container Apps Consumption prices for `centralus` (Azure retail prices API, checked
  2026-12-21): vCPU active $0.000024 and idle $0.000003 per second; memory $0.000003 per GiB-second;
  a monthly free grant of 180,000 vCPU-s, 360,000 GiB-s and 2 million requests.
- QRCoder 1.10.0, MIT; ZXing.Net 0.16.11, Apache-2.0 (tests only); Microsoft.Extensions.Options,
  .Options.ConfigurationExtensions, .Options.DataAnnotations, .Hosting.Abstractions,
  .Logging.Abstractions, .DependencyInjection.Abstractions, MIT (nuget.org, checked 2026-12-21).
- Azure Container Registry Basic, `centralus`: $0.1666 a day (Azure retail prices API, checked
  2026-12-21).
