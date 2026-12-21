# Software Architecture (ARCH)

Owner: the product owner

Boundaries, layering, dependency direction, and where a use case runs. Read with
[data-architecture.md](data-architecture.md); the database rules are there.

The solution:

```
src/
  TemplateApp.AppHost/          Aspire orchestrator for local development
  TemplateApp.ServiceDefaults/  OpenTelemetry, resilience, health checks
  TemplateApp.Shared/           DTOs, models, enums, constants: plain net10.0, no packages
  TemplateApp.Core/              EF Core, migrations, entities, and most services
  TemplateApp.UI/               Blazor Server app: components, HTTP endpoints, web-bound services
<!-- [opt:functions] -->
  TemplateApp.Functions/        background jobs: timers and queues
<!-- [/opt:functions] -->
<!-- [opt:mobile] -->
  TemplateApp.Mobile/           MAUI Blazor Hybrid client
<!-- [/opt:mobile] -->
tests/
  TemplateApp.Tests/            unit, integration (tagged) and architecture tests
  TemplateApp.E2ETests/         Playwright end-to-end tests
```

---

### PR-ARCH-01: Put a service in Core unless it needs the web

**Principle.** A service lives in `TemplateApp.Core` by default. It goes in `TemplateApp.UI` only when
it takes `IHttpContextAccessor`, `ClaimsPrincipal`, `IJSRuntime`, a MudBlazor type, another ASP.NET
type, or a package only the web app references.

**Why.** Every other host references Core and none may reference UI, so a rule that lands in UI can't
be reached by a background job, the mobile API or an agent tool. Starting in Core costs nothing.
Moving a service later costs about a day, plus every test that pinned its namespace.

**Applied here.** Taking a `ClaimsPrincipal` is what pins a service to UI, so use the dual shape: a
thin UI method `DoThingAsync(ClaimsPrincipal user)` that resolves the user id and calls
`DoThingForUserAsync(int userId)` in Core, which holds the logic. `UserManager` is fine in Core, but a
host that doesn't register Identity can't resolve it. Core grants `InternalsVisibleTo` to the test
project, the same as UI. When a namespace is split across both projects, a global using added to one
`.csproj` goes into the other and into the test project's.

**Discharges.** None directly. It keeps NF-SEC-04 reachable from every host.

---

### PR-ARCH-02: Components call services; they hold no queries and no business rules

**Principle.** A Razor component renders state and calls services. It never injects a database
context or context factory, never calls `SaveChangesAsync`, never runs an EF query operator, and never
decides a business rule or an authorization check on its own.

**Why.** A rule in markup can't be reached from the mobile API, agent tools or background jobs, and
it can't be unit tested. In the app this template came from, an audit expected three components with
business logic and found seventeen, because the first sweep searched only for the `@inject` form and
missed nine using `[Inject]` properties. One of them held a property-ownership authorization check,
copied byte for byte into six pages.

**Applied here.** Add `InterfaceLayeringTests` to `tests/TemplateApp.Tests/Architecture/` with the first
real feature (it isn't in the template yet; PR-TEST-13). It scans every
`.razor` and `.razor.cs` under `Components/` and fails on a context, a factory, a save or a query
operator. It has no exemption list. The count is zero and stays zero.

**Discharges.** NF-SEC-04.

---

### PR-ARCH-03: The web UI talks to services over the Blazor circuit, with no separate API

**Principle.** Pages inject services directly (`@inject SomeService`) and get updates back over the
Blazor Server circuit. There is no separate SignalR hub, Redis backplane, or REST layer between the
web UI and its own services.

**Why.** An internal API doubles every change (DTO, endpoint, client, auth) and adds a place for the
two halves to disagree. Blazor Server already runs the component on the server, next to the services.

**Applied here.** HTTP endpoints exist only where HTTP is the point: setting cookies (see PR-SEC-09),
issuing bearer tokens, receiving webhooks, health and version endpoints, test-only endpoints in
Development, and the optional mobile API and MCP endpoint. They're minimal-API groups in
`TemplateApp.UI/Endpoints/`, each thin, calling a Core service.

**Discharges.** None.

---

### PR-ARCH-04: Decide everything on the server

**Principle.** Database access, secrets, calls to outside services, authorization, calculations,
blob storage and audit logging run on the server. Client-side validation is only for the person's
convenience; the server validates every submission again.

**Why.** Anything decided on the device can be skipped by sending the request directly.

**Applied here.** Services in Core validate their inputs and return a result object (PR-ARCH-05);
forms use `DataAnnotationsValidator` for convenience and the service for the decision.

**Discharges.** NF-SEC-04, NF-ERR-03.

---

### PR-ARCH-05: Return results for expected failures; throw only for programmer errors

**Principle.** A business service returns a result object for every failure a person could cause or
an outside service could produce. It throws only for a programmer error (a null that can't happen,
an impossible state).

**Why.** An exception thrown into a Blazor event handler with nothing to catch it kills the circuit,
and every later click does nothing. Results make every failure path visible in the signature, where
a test can assert it.

**Applied here.**

| Layer | Pattern |
|-------|---------|
| External service client | Log the response body, then throw `HttpRequestException` |
| Business service | Catch it and return a result with `Success = false` and an `ErrorMessage` |
| Blazor component | `try`/`catch`, a Snackbar message, and a log entry |
| Global safety net | `<ErrorBoundary>` in the layout; it recovers on navigation and shows the correlation id |

New result types use `Success` (bool) and `ErrorMessage` (string?).

**Discharges.** NF-ERR-01, NF-ERR-02, NF-ERR-05.

---

### PR-ARCH-06: Catch the narrowest exception, and log every catch

**Principle.** Catch the most specific exception type you can handle. A bare `catch` always logs.
Never catch a timeout or an exception just to keep going.

**Why.** A swallowed exception moves a failure instead of removing it. The work carries on and dies
later somewhere unrelated, and the reader is sent to the wrong code. In the app this template came
from, unmasking one swallowed timeout exposed a real bug that had been hidden for months.

**Applied here.** Code review rejects `catch { }` and `catch (Exception) { }` without a log call.
The same rule holds in tests (PR-TEST-10).

**Discharges.** NF-INT-03.

---

### PR-ARCH-07: Write a flow once, and pass in what varies

**Principle.** When two flows differ in one small way, write the flow once and pass in the
difference, usually as a strategy. Don't add a second implementation of a business operation.

**Why.** Two implementations drift. The copy is the one that stops recomputing totals on the server
or forgets a guard. A near-copy that goes through "to clean up later" tends to stay.

**Applied here.** When a plan or diff adds a near-copy of a service method, component or flow, pull
the shared body out in the same change and say so in the plan.

**Discharges.** None.

---

### PR-ARCH-08: Identify the signed-in person by id, in one place

**Principle.** The signed-in person is identified by the `NameIdentifier` claim, which is their
`AppUser.Id`. Code that needs to know who's acting reads it through one helper and passes the id to
Core. Nothing looks a person up by the email claim.

**Why.** Copies of a lookup drift: one trims and lowercases the email, another doesn't, and the two
disagree about who is signed in. A lookup by email also mixes people up the moment two records share
an address. In the app this template came from, a lookup by email mixed up two customers until it
was replaced.

**Applied here.** `Actor.From(ClaimsPrincipal)` (UI, `Security/`) builds the actor for activity
events. When a capability needs more than the id and roles in a component, add one UI service for
it rather than reading claims in each page, and give it a `Try…` form for surfaces a person with no
`AppUser` row can reach.

**Discharges.** NF-SEC-03.

---

### PR-ARCH-09: Dependencies point one way

**Principle.** `Shared` references nothing. `Core` references `Shared`. `UI`, `Functions` and `Mobile`
reference `Core` or `Shared`. Nothing references `UI`.

**Why.** A reference from Core to UI pulls the web stack into background jobs and makes the layering
in PR-ARCH-01 meaningless. `Shared` stays package-free so the mobile project can use the DTOs
without dragging in EF Core.

**Applied here.** `ProjectReferenceTests` (PR-TEST-13) reads each `.csproj` and fails on a reference
that points the wrong way, a web package or the ASP.NET Core framework in Core, or a web assembly in
Core's compiled references. Identity's EF stores package is allowed in Core: it holds users and roles
and needs no web host. The AppHost is exempt; it references every project to run it.

**Discharges.** None.

---

### PR-ARCH-10: Never let a singleton consume a scoped service

**Principle.** A singleton never takes a scoped dependency, directly or through another service.
Something that needs a database context is scoped, or takes the context factory.

**Why.** The container validates lifetimes at startup in Development, and a violation stops the app
before it listens. It shows up as "the stack won't come up": nothing useful on the console, and
Aspire reports the application started. In the app this template came from, the permission handler
was registered as a singleton and hit exactly this.

**Applied here.** This template's permission handler reads only the role claims and holds no
dependencies, so it's safe as a singleton; one that ever needs the database becomes scoped. Keep
`ValidateScopes` and `ValidateOnBuild` on in Development.

**Discharges.** None.

---

### PR-ARCH-11: Put each outside system behind one interface with a Development stand-in

**Principle.** Every outside system (email, texting, payments, storage providers, maps, AI services)
is reached through one interface in Core, with a real implementation and a Development implementation
that only logs or keeps messages in memory. A `Mode` setting chooses between them, and Development is
the default.

**Why.** Local stacks, tests and non-production environments must never send a real message or move
real money. One interface also makes the vendor replaceable (PR-BIZ-02).

**Applied here.** Configuration like `EmailProvider:Mode` = `Development` | `Production`. The AppHost
sets Development explicitly for every host it starts. See PR-INT-01 for the rest of the rule.

**Discharges.** NF-INT-05.

<!-- [opt:functions] -->
---

### PR-ARCH-12: Scheduled and heavy work runs in Functions, never in the web app

**Principle.** Work the server schedules for itself (timers, sweeps, retention, reminders) and
heavy processing (image renditions, document extraction, bulk recalculation) runs in
`TemplateApp.Functions`. The web app registers no `AddHostedService` and contains no
`BackgroundService`.

**Why.** A hosted service in the web app runs once per replica, so scaling out doubles it, and it
competes with people's requests for the same CPU. Heavy work on a circuit blocks the person who
started it. The web app's container is also allowed to sleep, and a sleeping host runs no timers.

**Applied here.** The interfaces for heavy work (an image rendition generator, a document extractor)
are registered only in the Functions host, so the web app's dependency graph can't resolve them even
by accident. The web app enqueues; a queue trigger does the work. Work that merely runs in the
browser session, like a timer component on a person's circuit, stays in the web app. Shared services
(notifications, time zone, branding) live in Core so both hosts run one implementation. Rules for
the Functions project are in `src/TemplateApp.Functions/CLAUDE.md`.

**Discharges.** NF-PERF-02.
<!-- [/opt:functions] -->

<!-- [opt:mobile] -->
---

### PR-ARCH-13: The mobile app has its own small API and shares only DTOs

**Principle.** The mobile client calls a small, versioned API under `/api/mobile`, served by thin
controllers over Core services. It shares `TemplateApp.Shared` DTOs with the server and nothing else.

**Why.** The web UI has no API (PR-ARCH-03), and a phone can't hold a circuit open. Old app versions
stay installed for months, so the mobile API is a contract the server keeps.

**Applied here.** Endpoints live in `Endpoints/MobileEndpoints.cs` in the UI project, take a bearer
token rather than the cookie, and name their permissions like any page (PR-SEC-17). A breaking change gets a new route; the old one stays until no supported
build calls it. The mobile project is left out of the CI solution filter (PR-DEL-10).

**Discharges.** NF-SEC-04.
<!-- [/opt:mobile] -->
