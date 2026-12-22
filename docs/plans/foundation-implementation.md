# Implementation Plan — The Foundation: CAP-01, CAP-02 and CAP-03

> **Status: Done** (2026-11-09). This plan built the code every project starts with. It is also the
> worked example of the plan format: copy [the template](templates/implementation-plan-template.md)
> for a new plan, and read this one to see the template filled in.
>
> - **Phase 1**, the solution and the local stack: done 2026-11-09.
> - **Phase 2**, sign-in (CAP-01): done 2026-11-09.
> - **Phase 3**, permissions and the user directory (CAP-02): done 2026-11-09.
>
> **Superseded in part (2026-12-21).** Pick-a-Name has no accounts and no database. Phase 1 of the
> [CAP-03 plan](host-raffle-session-implementation.md) removed this plan's Phases 2 and 3 (sign-in,
> permissions, the user directory) and the SQL Server, EF Core, Azurite and Azure SQL/Storage parts
> of its Phase 1. What remains of Phase 1 is the solution layout, Aspire, telemetry, health and the
> deploy pipeline. CAP-01 and CAP-02 are Shelved.
>
> **History:** Written and built 2026-11-09 as part of the project template. It has not been
> through review rounds: there was no stakeholder interview behind it. Treat its decisions as
> defaults a project may revisit through an interview like any other.
>
> Read [CAP-01](../specs/01-cap-user-identity-authentication.md) and
> [CAP-02](../specs/02-cap-permission-based-authorization.md) first.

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

### Waiting on

| Item | From | Blocks |
|---|---|---|
| CAP-01-OQ-01, password recovery | Stakeholder, per project | Nothing until non-administrator accounts exist |

## Before any code

None. Azure setup is in `infra/` and `docs/dev/deploy-and-migrations.md`, and is needed only to ship.

## Architecture calls

- **A1 Projects** (PR-ARCH-01, PR-ARCH-09). `Shared` holds constants and contracts with no
  dependencies; `Core` holds entities, the DbContext, migrations and services; `UI` is the web app;
  `ServiceDefaults` is telemetry and health; `AppHost` runs everything locally. Dependencies point
  UI → Core → Shared.
- **A2 Data access** (PR-DATA-01, PR-DATA-02). Services take `IDbContextFactory<AppDbContext>`
  and open one context per public operation. The only scoped `AppDbContext` registration exists for
  Identity's stores (`src/PickAName.UI/Program.cs`). `DbContextPerOperationTests` holds the rule.
- **A3 Decimal precision by convention** (PR-DATA-06). `AppDbContext.ConfigureConventions` gives
  every decimal (18,4); `DecimalPrecisionTests` checks every decimal has a precision.
- **A4 Sign-in over HTTP** (PR-SEC-09). The login page collects fields in MudBlazor and submits a
  hidden form to `POST /api/account/login` through `templateApp.submitForm`
  (`src/PickAName.UI/wwwroot/js/app.js`); a cookie can only be set on an HTTP response.
- **A5 Tokens** (PR-SEC-17, CAP-01-DEC-01). ASP.NET Core Identity's bearer token handler, issued by
  `POST /api/auth/token` and refreshed by `POST /api/auth/refresh`
  (`src/PickAName.UI/Endpoints/TokenEndpoints.cs`). Refresh validates the security stamp
  (CAP-01-BR-07).
- **A6 Permissions** (PR-SEC-01, PR-SEC-03). `Permissions` (`src/PickAName.Shared/Constants/Permissions.cs`)
  is the catalog and the role grants; one policy per permission
  (`src/PickAName.UI/Security/PermissionAuthorization.cs`); permissions are resolved from role
  claims, with no database work per check.
- **A7 Machine paths answer with a status** (CAP-02-BR-10). `/api`, `/mcp` and `/health` turn off
  status-code pages and answer 401/403 instead of redirecting (`Program.cs`, `RedirectOrStatus`).
- **A8 Build identity** (PR-DEL-06). The image's commit is a file written in the Dockerfile's last
  stage (`/app/BUILD_SHA`), served at `/health/version` as `{ "sha": "..." }`; never an
  environment variable.
- **A9 Activity events** (PR-OPS-06, PR-OPS-07). `UserActivity.Record`
  (`src/PickAName.Core/Telemetry/UserActivity.cs`) writes `UserActivity {action}` with
  `actorUserId` and `actorRole` as scope properties. The error page shows the trace ID as the
  reference.

## Phases

### Phase 1 — The solution and the local stack

Needs: nothing.

- [x] `PickAName.slnx` and `PickAName.CI.slnf` (the CI filter leaves out the mobile app); central
      package versions in `Directory.Packages.props`, with pins for transitive packages that carry
      advisories (PR-DEL-11); `Directory.Build.targets` stops the build output globbing itself.
- [x] `src/PickAName.AppHost/Program.cs`: SQL Server and Azurite containers named per instance
      (`pickaname-<instance>-sql`, `-storage`), the UI on `PICKANAME_UI_PORT`, falling back to
      `UI_PORT_BASE` in `tools/project.conf` (PR-OPS-02).
- [x] `src/PickAName.ServiceDefaults/Extensions.cs`: OpenTelemetry to the dashboard or Azure
      Monitor, `/health/live`, `/health`, `/health/version` (PR-OPS-09).
- [x] Data protection keys in blob storage (`Program.cs`).
- [x] `src/PickAName.UI/Dockerfile`: ReadyToRun publish, non-root user, `SOURCE_COMMIT` build arg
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

- [x] `AppUser` (`src/PickAName.Core/Entities/AppUser.cs`) with a display name (CAP-01-BR-08);
      migration `InitialCreate`.
- [x] Identity with lockout at 5 attempts for 15 minutes (CAP-01-BR-04, CFG-01, CFG-02), unique
      email (BR-02), security stamp checked on every request (BR-07) — `Program.cs`.
- [x] `AccountEndpoints` (`src/PickAName.UI/Endpoints/AccountEndpoints.cs`): login with one
      message for every failure (BR-03), local return addresses only (BR-06), logout; activity events (BR-09).
- [x] `TokenEndpoints`: token and refresh (UC-03).
- [x] `Login.razor`, `GuestLayout.razor`, the top bar's name and Sign out.
- [x] `Seeder` (`src/PickAName.Core/Data/Seeder.cs`): roles always, dev accounts in Development, the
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

- [x] `Permissions` and `Roles` (`src/PickAName.Shared/Constants/`): the catalog and the
      built-in grants (CAP-02-BR-03).
- [x] `PermissionAuthorization.cs`: a policy per permission (BR-02), the handler (BR-03, BR-04).
- [x] `Routes.razor`: sign in when signed out (BR-07), `AccessDeniedContent` when refused (BR-08).
- [x] Every page names a permission or `[AllowAnonymous]` (BR-06).
- [x] `UserDirectoryService` (`src/PickAName.Core/Services/UserDirectoryService.cs`) and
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
| Local stack | `src/PickAName.AppHost/Program.cs` |
| Startup, identity, authorization wiring | `src/PickAName.UI/Program.cs` |
| Sign-in, tokens, E2E reset | `src/PickAName.UI/Endpoints/` |
| Permission catalog | `src/PickAName.Shared/Constants/Permissions.cs` |
| Database, conventions, seed, reset | `src/PickAName.Core/Data/` |
| Activity events | `src/PickAName.Core/Telemetry/UserActivity.cs` |
| Guard tests | `tests/PickAName.Tests/Architecture/` |
| E2E fixtures and page objects | `tests/PickAName.E2ETests/Fixtures/`, `PageObjects/` |

## External references

- ASP.NET Core Identity bearer tokens and `MapIdentityApi` (checked 2026-11-09): the token endpoints follow its sign-in and refresh logic.
- Aspire 13 hosting for SQL Server and Azure Storage emulator (checked 2026-11-09).
