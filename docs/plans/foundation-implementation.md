# Implementation Plan — The Foundation: CAP-01, CAP-02 and CAP-03

> **Status: Done** (2026-11-09). This plan built the code every project starts with. It is also the
> worked example of the plan format: copy [the template](templates/implementation-plan-template.md)
> for a new plan, and read this one to see the template filled in.
>
> - **Phase 1**, the solution and the local stack: done 2026-11-09.
> - **Phase 2**, sign-in (CAP-01): done 2026-11-09.
> - **Phase 3**, permissions and the user directory (CAP-02): done 2026-11-09.
<!-- [opt:multitenancy] -->
> - **Phase 4**, tenant isolation (CAP-03): done 2026-11-09.
<!-- [/opt:multitenancy] -->
<!-- [opt:functions] -->
> - **Phase 5**, the background worker: done 2026-11-09.
<!-- [/opt:functions] -->
<!-- [opt:mobile] -->
> - **Phase 6**, the mobile app: done 2026-11-09.
<!-- [/opt:mobile] -->
<!-- [opt:mcp] -->
> - **Phase 7**, the MCP server: done 2026-11-09.
<!-- [/opt:mcp] -->
>
> **History:** Written and built 2026-11-09 as part of the project template. It has not been
> through review rounds: there was no stakeholder interview behind it. Treat its decisions as
> defaults a project may revisit through an interview like any other.
>
> Read [CAP-01](../specs/01-cap-user-identity-authentication.md) and
> [CAP-02](../specs/02-cap-permission-based-authorization.md) first.
<!-- [opt:multitenancy] -->
> Then [CAP-03](../specs/03-cap-multi-tenant-data-isolation.md).
<!-- [/opt:multitenancy] -->

## The short version

Every project starts with a running system: people sign in, every page and endpoint is gated by a
named permission, and administrators can see who has an account. The system runs locally as one
Aspire stack per worktree and deploys to Azure Container Apps.

Nothing here is business functionality. It is the floor the first real capability stands on, and
each piece exists because a production system needed it: an identity every action is traced to,
a permission model that makes adding a role free, guard tests for the mistakes agents make most,
and a build identity the deploy gate can trust.

### Phases

| Phase | What it covers | Ships alone | Users see a change | Status |
|---|---|---|---|---|
| 1 | Solution, Aspire stack, telemetry, health and build identity, images | Yes | No | Done 2026-11-09 |
| 2 | Sign-in and sign-out, tokens for programs, lockout (CAP-01 UC-01 to UC-03) | Yes | Yes | Done 2026-11-09 |
| 3 | Permissions, built-in roles, access denied, user directory (CAP-02 UC-01, UC-02) | Yes | Yes | Done 2026-11-09 |
<!-- [opt:multitenancy] -->
| 4 | Tenants, tenant-scoped data and the people list by tenant (CAP-03 UC-01) | Yes | Yes | Done 2026-11-09 |
<!-- [/opt:multitenancy] -->
<!-- [opt:functions] -->
| 5 | The background worker: a timer and a queue trigger, run as its container | Yes | No | Done 2026-11-09 |
<!-- [/opt:functions] -->
<!-- [opt:mobile] -->
| 6 | The Android app and the mobile API | Yes | Yes | Done 2026-11-09 |
<!-- [/opt:mobile] -->
<!-- [opt:mcp] -->
| 7 | The MCP server and its example tools (CAP-02-BR-11) | Yes | No | Done 2026-11-09 |
<!-- [/opt:mcp] -->

### Waiting on

| Item | From | Blocks |
|---|---|---|
| CAP-01-OQ-01, password recovery | Stakeholder, per project | Nothing until non-administrator accounts exist |
<!-- [opt:multitenancy] -->
| CAP-03-OQ-01, who creates tenants | Stakeholder, per project | Adding a second real organization |
<!-- [/opt:multitenancy] -->

## Before any code

None. Azure setup is in `infra/` and `docs/dev/deploy-and-migrations.md`, and is needed only to ship.

## Architecture calls

- **A1 Projects** (PR-ARCH-01, PR-ARCH-09). `Shared` holds constants and contracts with no
  dependencies; `Core` holds entities, the DbContext, migrations and services; `UI` is the web app;
  `ServiceDefaults` is telemetry and health; `AppHost` runs everything locally. Dependencies point
  UI → Core → Shared.
- **A2 Data access** (PR-DATA-01, PR-DATA-02). Services take `IDbContextFactory<AppDbContext>`
  and open one context per public operation. The only scoped `AppDbContext` registration exists for
  Identity's stores (`src/TemplateApp.UI/Program.cs`). `DbContextPerOperationTests` holds the rule.
- **A3 Decimal precision by convention** (PR-DATA-06). `AppDbContext.ConfigureConventions` gives
  every decimal (18,4); `DecimalPrecisionTests` checks every decimal has a precision.
- **A4 Sign-in over HTTP** (PR-SEC-09). The login page collects fields in MudBlazor and submits a
  hidden form to `POST /api/account/login` through `templateApp.submitForm`
  (`src/TemplateApp.UI/wwwroot/js/app.js`); a cookie can only be set on an HTTP response.
- **A5 Tokens** (PR-SEC-17, CAP-01-DEC-01). ASP.NET Core Identity's bearer token handler, issued by
  `POST /api/auth/token` and refreshed by `POST /api/auth/refresh`
  (`src/TemplateApp.UI/Endpoints/TokenEndpoints.cs`). Refresh validates the security stamp
  (CAP-01-BR-07).
- **A6 Permissions** (PR-SEC-01, PR-SEC-03). `Permissions` (`src/TemplateApp.Shared/Constants/Permissions.cs`)
  is the catalog and the role grants; one policy per permission
  (`src/TemplateApp.UI/Security/PermissionAuthorization.cs`); permissions are resolved from role
  claims, with no database work per check.
- **A7 Machine paths answer with a status** (CAP-02-BR-10). `/api`, `/mcp` and `/health` turn off
  status-code pages and answer 401/403 instead of redirecting (`Program.cs`, `RedirectOrStatus`).
- **A8 Build identity** (PR-DEL-06). The image's commit is a file written in the Dockerfile's last
  stage (`/app/BUILD_SHA`), served at `/health/version` as `{ "sha": "..." }`; never an
  environment variable.
- **A9 Activity events** (PR-OPS-06, PR-OPS-07). `UserActivity.Record`
  (`src/TemplateApp.Core/Telemetry/UserActivity.cs`) writes `UserActivity {action}` with
  `actorUserId` and `actorRole` as scope properties. The error page shows the trace ID as the
  reference.
<!-- [opt:multitenancy] -->
  With tenants, `tenantId` is a third property.
<!-- [/opt:multitenancy] -->
<!-- [opt:multitenancy] -->
- **A10 Tenant isolation by convention** (PR-DATA-15, PR-SEC-15, CAP-03-DEC-01). Entities
  implement `ITenantScoped`; `AppDbContext` adds a query filter on `CurrentTenantId` and stamps the
  tenant on insert. `TenantDbContextFactory` replaces EF's factory and sets the tenant from the
  scoped `TenantContext`, which `TenantContextMiddleware` fills for requests and
  `TenantCircuitHandler` for circuits. `AppUser` carries a tenant but is not filtered (CAP-03-BR-06).
<!-- [/opt:multitenancy] -->
<!-- [opt:functions] -->
- **A11 Background work** (PR-ARCH-12, PR-OPS-13, PR-INT-10). The worker is an Azure Functions
  isolated app, run locally as its container from its Dockerfile. Binding placeholders have their
  defaults in the Dockerfile, because the Functions host resolves them before the worker starts.
<!-- [/opt:functions] -->
<!-- [opt:mcp] -->
- **A12 Agents** (PR-SEC-16, PR-INT-11). The MCP server runs in the web app at `/mcp`, stateless,
  behind a bearer token and the `agents` permission; each tool also checks its own permission.
<!-- [/opt:mcp] -->

## Phases

### Phase 1 — The solution and the local stack

Needs: nothing.

- [x] `TemplateApp.slnx` and `TemplateApp.CI.slnf` (the CI filter leaves out the mobile app); central
      package versions in `Directory.Packages.props`, with pins for transitive packages that carry
      advisories (PR-DEL-11); `Directory.Build.targets` stops the build output globbing itself.
- [x] `src/TemplateApp.AppHost/Program.cs`: SQL Server and Azurite containers named per instance
      (`templateapp-<instance>-sql`, `-storage`), the UI on `TEMPLATEAPP_UI_PORT`, falling back to
      `UI_PORT_BASE` in `tools/project.conf` (PR-OPS-02).
- [x] `src/TemplateApp.ServiceDefaults/Extensions.cs`: OpenTelemetry to the dashboard or Azure
      Monitor, `/health/live`, `/health`, `/health/version` (PR-OPS-09).
- [x] Data protection keys in blob storage (`Program.cs`).
- [x] `src/TemplateApp.UI/Dockerfile`: ReadyToRun publish, non-root user, `SOURCE_COMMIT` build arg
      written to `/app/BUILD_SHA`.

**Unit tests:**
- [x] `BuildIdentityTests` — the SHA file is read and validated; anything not a SHA is never reported.
- [x] `DecimalPrecisionTests`, `DbContextPerOperationTests`, `HtmlEscapingGuardTests`,
      `E2EResetCoverageTests` — the guards, each with a scan floor and a planted violation.

**Integration tests:**
- [x] `MigrationTests.EveryMigrationAppliesAndTheModelHasNoPendingChanges`.
- [x] `TokenSignInTests.HealthVersionAnswersAnonymously`.

**End-to-end tests:** None for this phase: it has no screen. Phase 2's tests run on its stack.

**Users see:** nothing. **Verify in production:** `/health/version` reports the commit that shipped.

### Phase 2 — Sign-in (CAP-01)

Needs: Phase 1.

- [x] `AppUser` (`src/TemplateApp.Core/Entities/AppUser.cs`) with a display name (CAP-01-BR-08);
      migration `InitialCreate`.
- [x] Identity with lockout at 5 attempts for 15 minutes (CAP-01-BR-04, CFG-01, CFG-02), unique
      email (BR-02), security stamp checked on every request (BR-07) — `Program.cs`.
- [x] `AccountEndpoints` (`src/TemplateApp.UI/Endpoints/AccountEndpoints.cs`): login with one
      message for every failure (BR-03), local return addresses only (BR-06), logout; activity events (BR-09).
- [x] `TokenEndpoints`: token and refresh (UC-03).
- [x] `Login.razor`, `GuestLayout.razor`, the top bar's name and Sign out.
- [x] `Seeder` (`src/TemplateApp.Core/Data/Seeder.cs`): roles always, dev accounts in Development, the
      first administrator from `Seed:AdminEmail` in production (BR-10).

**Unit tests:**
- [x] `ReturnUrlTests.AC_01_07_OnlyLocalPathsAreFollowed` — AC-01-07.
- [x] `UserDirectoryServiceTests.AC_01_05_ALockedOutAccountShowsAsLockedUntilTheLockoutEnds` — AC-01-05 (the directory's view of it).

**Integration tests:**
- [x] `TokenSignInTests` — AC-01-03, AC-01-04, AC-01-05, AC-01-10.
- [x] `MigrationTests.AC_01_08_TwoAccountsCannotShareAnEmail` — AC-01-08.

**End-to-end tests:**
- [x] `AuthenticationTests` — AC-01-01, AC-01-02, AC-01-03, AC-01-06, AC-01-09.

**Users see:** a sign-in page; every other page needs a signed-in person.

### Phase 3 — Permissions and the user directory (CAP-02)

Needs: Phase 2.

- [x] `Permissions` and `Roles` (`src/TemplateApp.Shared/Constants/`): the catalog and the
      built-in grants (CAP-02-BR-03).
- [x] `PermissionAuthorization.cs`: a policy per permission (BR-02), the handler (BR-03, BR-04).
- [x] `Routes.razor`: sign in when signed out (BR-07), `AccessDeniedContent` when refused (BR-08).
- [x] Every page names a permission or `[AllowAnonymous]` (BR-06).
- [x] `UserDirectoryService` (`src/TemplateApp.Core/Services/UserDirectoryService.cs`) and
      `Users.razor` with its loading, error, empty and rows states (UC-02, PR-UI-04).

**Unit tests:**
- [x] `PermissionsTests` — AC-02-01 to AC-02-06.
- [x] `RouteAuthorizationSnapshotTests` — AC-02-07, AC-02-08.
- [x] `UserDirectoryServiceTests.UC_02_02_ListsEveryoneByNameWithTheirRoles`.

**Integration tests:**
- [x] `TokenSignInTests` — AC-02-09, AC-02-10.
- [x] `MigrationTests.TheUserDirectoryQueryTranslatesToSql`.

**End-to-end tests:**
- [x] `AuthorizationTests` — AC-02-06 and UC-02-02.

**Users see:** a Users page for administrators, and an access-denied page for everyone else.

<!-- [opt:multitenancy] -->
### Phase 4 — Tenant isolation (CAP-03)

Needs: Phases 2 and 3.

- [x] `Tenant`, `AppUser.TenantId`; migration `AddMultitenancy`, which puts any existing people in
      one tenant before adding the foreign key (PR-DATA-09).
- [x] `ITenantScoped`, `ITenantContext`, `TenantContext` (`src/TemplateApp.Core/Data/ITenantScoped.cs`);
      the query filter and insert stamping in `AppDbContext` (CAP-03-BR-04, BR-05).
- [x] `TenantDbContextFactory` registered in place of EF's factory (`Program.cs`).
- [x] `TenantContextMiddleware` and `TenantCircuitHandler` (`src/TemplateApp.UI/Tenancy/`), the tenant
      claim (`AppClaimsPrincipalFactory`), `tenantId` on log scopes and activity events (BR-08).
- [x] `UserDirectoryService` filters people by tenant (BR-06).
- [x] Two seeded tenants in Development; `Tenants` kept by the E2E reset, with the reason.

**Unit tests:**
- [x] `TenantEntityRegistrationTests` — AC-03-01, AC-03-02, with a planted violation.
- [x] `TenantIsolationTests` — AC-03-03 to AC-03-09.

**End-to-end tests:**
- [x] `Tests/Multitenancy/TenantIsolationTests` — AC-03-08.

**Users see:** an administrator sees only their own organization's people.
<!-- [/opt:multitenancy] -->

<!-- [opt:functions] -->
### Phase 5 — The background worker

Needs: Phase 1.

- [x] `src/TemplateApp.Functions`: `HeartbeatTimer` and `WorkItemProcessor` as the two shapes to
      copy; Key Vault read the same way as the web app.
- [x] `Dockerfile` with binding placeholder defaults; the AppHost builds and runs it, named
      `templateapp-<instance>-functions`, with its own queue connection (`WorkItemsStorage`).

**Unit tests:** None: the examples hold no rules. Real work lives in Core services, tested there.

**End-to-end tests:** None: the worker has no screen.

**Users see:** nothing. **Verify:** the container's log says "Job host started" and lists both functions.
<!-- [/opt:functions] -->

<!-- [opt:mobile] -->
### Phase 6 — The mobile app

Needs: Phase 2.

- [x] `src/TemplateApp.Mobile`: MAUI Blazor Hybrid for Android; `ApiClient` signs in for a token,
      keeps it in secure storage, refreshes it, and calls `/api/mobile/me`.
- [x] `MobileEndpoints` (`src/TemplateApp.UI/Endpoints/MobileEndpoints.cs`): bearer only (PR-SEC-17).
- [x] Plain HTTP only to the emulator's host address (`network_security_config.xml`).

**Integration tests:**
- [x] `Mobile/MobileApiTests` — the token's owner, and 401 without a token.

**End-to-end tests:** None: Playwright cannot drive the Android app; the API it calls is covered above.

**Users see:** an app that signs in and shows who you are.
<!-- [/opt:mobile] -->

<!-- [opt:mcp] -->
### Phase 7 — The MCP server

Needs: Phase 3.

- [x] `src/TemplateApp.UI/Mcp/AppMcp.cs`: `/mcp`, stateless HTTP, bearer token plus `agents`
      (CAP-02-BR-11); `whoami` and `list_users`, which checks `users.view` itself (CAP-02-BR-09).

**Unit tests:**
- [x] `Mcp/DirectoryToolsTests` — a tool refuses without its permission.

**Integration tests:**
- [x] `Mcp/McpEndpointTests` — AC-02-11.

**End-to-end tests:** None: the endpoint has no screen.

**Users see:** nothing; an agent with an administrator's token can connect.
<!-- [/opt:mcp] -->

## Risks

| Risk | Mitigation |
|---|---|
| The seeded dev password reaches a real environment | Dev accounts are seeded only in Development; production gets one administrator from configuration, once |
| A transitive package gains a security advisory | NuGet audit fails the build (warnings are errors); pin the fixed version in `Directory.Packages.props` |

## Spec corrections

### Planning (2026-11-09, overview v1.0.0)

- The three specs were written with the code, from the template's defaults, not from an interview.

## Code map

| Area | Files |
|---|---|
| Local stack | `src/TemplateApp.AppHost/Program.cs` |
| Startup, identity, authorization wiring | `src/TemplateApp.UI/Program.cs` |
| Sign-in, tokens, E2E reset | `src/TemplateApp.UI/Endpoints/` |
| Permission catalog | `src/TemplateApp.Shared/Constants/Permissions.cs` |
| Database, conventions, seed, reset | `src/TemplateApp.Core/Data/` |
| Activity events | `src/TemplateApp.Core/Telemetry/UserActivity.cs` |
| Guard tests | `tests/TemplateApp.Tests/Architecture/` |
| E2E fixtures and page objects | `tests/TemplateApp.E2ETests/Fixtures/`, `PageObjects/` |

## External references

- ASP.NET Core Identity bearer tokens and `MapIdentityApi` (checked 2026-11-09): the token endpoints follow its sign-in and refresh logic.
- Aspire 13 hosting for SQL Server and Azure Storage emulator (checked 2026-11-09).
