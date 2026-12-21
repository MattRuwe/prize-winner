# Authorization: Permissions, Roles and the Snapshot

> Read this before adding any `[Authorize]`, permission check, policy or built-in role. The rules are
> PR-SEC-01 to PR-SEC-04 in [`../principles/security.md`](../principles/security.md).

## How It Works

- **Authentication** is ASP.NET Core Identity. Browsers get a cookie from
  `Endpoints/AccountEndpoints.cs`; other clients get a bearer token from `/api/auth/token`
  (`Endpoints/TokenEndpoints.cs`). Both use the same lockout and produce the same principal.
- **Permissions** are string constants in `TemplateApp.Shared/Constants/Permissions.cs`. A permission
  names one thing a person may do, described as a feature, not as code.
- **Roles** are in `Roles.cs`. `Permissions.BuiltInRoles` says what each role grants. A person holds
  roles; what they may do is the union of their roles' permissions (`Permissions.GrantedBy`).
- **Policies:** `PermissionPolicies.AddPermissionPolicies` registers one policy per permission, named
  after it, so `[Authorize(Policy = Permissions.X)]` resolves. `PermissionAuthorizationHandler`
  answers from the role claims the sign-in already carries, so a check costs no database work.

## Two Different Questions, and Only One Is a Permission

The most expensive mistake here is answering the wrong question. Sort every check before you write it:

| Question | What answers it | Example |
|----------|-----------------|---------|
| **May this person do X?** | A permission | "can they manage users" |
| **What is this person to the business?** | A relationship record | "is this person staff", "is this person a customer" |

A category of person is recorded as data, never inferred from a role. Once roles can be edited,
"which users are staff" has no answer unless something still records the category. Pickers, payroll,
directories and reports ask the relationship; screens and actions ask permissions.

## Adding a Function Only Some People Should Reach

**Give it its own permission, both halves in the same change:**

1. Declare the constant in `Permissions.cs` and add it to `Permissions.All`.
2. Grant it in `Permissions.BuiltInRoles` to every built-in role that should have it.

A permission declared and granted to nobody is a screen no one can open, and the failure looks like a
broken page rather than a missing grant.

Then gate the site with it:

```razor
@attribute [Authorize(Policy = Permissions.UsersManage)]          @* pages *@
<AuthorizeView Policy="@Permissions.UsersManage"> ... </AuthorizeView>  @* parts of a page *@
```

```csharp
endpoints.MapPost(...).RequireAuthorization(Permissions.UsersManage);       // endpoints
if (!PermissionAuthorizationHandler.HasPermission(user, Permissions.UsersManage)) ...   // inline
```

The service that does the work checks too, or takes the already-authorized user id from a caller that
did (NF-SEC-04).

**Don't borrow a permission because its grants happen to match.** A permission's meaning is what
someone edits when they change a role. Sharing one between unrelated features means changing it for
one silently changes the other.

**Start coarse.** Splitting a permission later is safe: everyone who held the original gets both
halves. Merging two is a privilege escalation for anyone who held only one, and it's impossible once
stored roles point at both.

**A permission key is permanent.** Never rename or remove one that anything gates; stored role
definitions point at keys.

## Adding a Built-In Role

Missing any of these is silent:

1. The constant in `Roles.cs`, and in `Roles.All`.
2. Its permission set in `Permissions.BuiltInRoles`.
3. The Identity role row: `Seeder.SeedAsync` creates every role in `Roles.All` idempotently. A role
   that's defined but has no Identity row can be described and never assigned, because
   `AddToRolesAsync` throws.
4. Regenerate the route snapshot and **read the diff**: every line is somebody gaining or losing a
   screen.

## The Two Nets, and Keeping Them Honest

- **`RouteAuthorizationSnapshotTests`** (unit suite, every build) reflects over the compiled app and
  asserts each routed page still admits exactly the roles the snapshot records. It understands an
  attribute that names a permission, so it survives changes to which roles grant what. Regenerate
  deliberately: `UPDATE_SNAPSHOTS=1 dotnet test --filter RouteAuthorizationSnapshotTests`, read the
  diff of `tests/TemplateApp.Tests/Fixtures/route-authorization.json`, and put it in the commit
  message.
- **A signed-in check per role** (E2E, or an integration test against the running stack) requests
  the changed routes as each kind of user. A policy declared but never registered passes the
  snapshot and fails here.

**Both pass before a change to authorization, not only after.** A net put up after the fall isn't a
net.

A guard that fails the build on `[Authorize(Roles = ...)]` or a `RequireRole` used as a gate
(`AuthorizationNamesPermissionsTests`) isn't in the template yet. Add it when a second role-sensitive
page appears; until then, code review checks it.

## Traps Already Paid For

These come from the app this template came from.

- **A singleton consuming a scoped service fails container validation at startup**, so the app never
  listens. It presents as "the stack won't come up", with nothing useful on the console, while Aspire
  reports the application started. The permission handler here holds no dependencies; one that ever
  reads the database must be scoped.
- **Not every `IsInRole` is a gate.** A branch that chooses what to show, behind a gate that already
  checked a permission, is fine, and so is code that records what role someone acted as. Those must
  never be turned into permissions. Say so in a comment where it's not obvious.
- **A surface a person without an `AppUser` row can reach** (a platform operator, an impersonator)
  must handle "no user" rather than throw, or the page shows its error state for exactly the people
  investigating a problem.
- **Never put a password in a URL.** Telemetry keeps the query string, and so do browser history and
  request logs. Send it in a POST body (PR-SEC-06).

<!-- [opt:multitenancy] -->
## With Tenancy

- **A login belongs to one tenant**, carried as the `AppClaims.TenantId` claim and set into
  `ITenantContext` by `Tenancy/TenantContextMiddleware.cs`. The tenant never comes from a URL or form
  value the person can change.
- **Identity role names are global.** If tenants ever define their own roles, resolve a custom role
  by tenant and name together, and create its Identity role when the custom role is created.
  Otherwise two tenants with a role of the same name share each other's permissions, and a revoked
  custom role keeps granting what it granted.
- **Test every authorization change with a second tenant present.** The development seed has one
  (`Seeder.DevAccounts.SecondTenant`).
<!-- [/opt:multitenancy] -->

<!-- [opt:mcp] -->
## Agents (MCP)

`/mcp` (`Mcp/AppMcp.cs`) requires a bearer token and the `AgentAccess` permission. An agent acts as
the person whose token it holds, so every tool also checks the permission its screen would. Revoking
`AgentAccess` from a role disconnects every agent that person's role allowed.
<!-- [/opt:mcp] -->
