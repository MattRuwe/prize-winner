# Security (SEC)

Owner: the product owner

Authorization, sign-in, secrets, sensitive actions, and privacy. The how-to for permissions and the
traps already paid for are in [`../dev/authorization.md`](../dev/authorization.md).

---

### PR-SEC-01: Authorization names permissions, never roles

**Principle.** Every gate names a permission: `[Authorize(Policy = Permissions.X)]` on a page or
controller, or a permission check in a service. No `[Authorize(Roles = ...)]`, and no `IsInRole` used
as a gate.

**Why.** A role is a bundle that changes. A gate written against a role has to be found and edited
every time a role is added or reshaped, and one missed gate is an escalation or a lockout. A gate
written against a permission never changes when roles do.

**Applied here.** Permissions are constants in `TemplateApp.Shared/Constants/Permissions.cs`; roles in
`Roles.cs`; what each built-in role grants in `Permissions.BuiltInRoles`. A policy is registered for
every permission. A guard test that fails on a role-named `[Authorize]` (`AuthorizationNamesPermissionsTests`)
isn't in the template yet; add it with the first page that needs a second role (PR-TEST-13).
An `IsInRole` that only chooses what to show, behind a gate that already checked a permission, is
allowed and says so in a comment.

**Discharges.** NF-SEC-02.

---

### PR-SEC-02: "May they do X?" is a permission; "what are they to us?" is a record

**Principle.** Before writing a check, sort it. Whether someone may do something is a permission.
What someone is to the business (staff, a customer, a contact) is a relationship stored as a record,
never inferred from a role.

**Why.** Once customers can define their own roles, "which users are staff" has no answer unless
something still records the category. Pickers, payroll, directories and reports ask about the
relationship record; screens and actions ask about permissions.

**Applied here.** Add a relationship entity when a capability needs to know what a person is. A
permission is never granted just to mark a category of person.

**Discharges.** NF-SEC-03.

---

### PR-SEC-03: A new gated function gets its own permission, declared and granted

**Principle.** A function only some people should reach gets a new permission, declared in
`Permissions.cs` and granted in `Permissions.BuiltInRoles` to every built-in role that should have
it, both halves in the same change. Don't borrow an existing permission because its grants happen to
match. Start coarse. A permission key is permanent: never rename or remove one that anything gates.

**Why.** A permission declared and granted to nobody is a screen no one can open, and it looks like a
broken page. A borrowed permission means editing it for one feature silently changes the other.
Splitting a permission later is safe (everyone who held it gets both halves); merging two is a
privilege escalation for anyone who held one. Stored role definitions point at keys, so a renamed
key revokes access silently.

**Applied here.** `Permissions.All` must list every constant; extend `PermissionsTests` so it fails on
one that's missing. Its tests are named for the acceptance criteria they prove (`AC_02_01_…`).

**Discharges.** NF-SEC-02, NF-AUD-02.

---

### PR-SEC-04: The route authorization snapshot passes before and after an authorization change

**Principle.** `RouteAuthorizationSnapshotTests` records which roles can open each routed page. It
must pass before a change to authorization and after it, and a deliberate change regenerates the
snapshot with the diff read line by line and put in the commit message.

**Why.** A net put up after the fall isn't a net. In the app this template came from, the snapshot is
what let authorization be rewritten from roles to permissions while proving nobody's access changed.
Every line of a regenerated diff is somebody gaining or losing a screen.

**Applied here.** The snapshot is `tests/TemplateApp.Tests/Fixtures/route-authorization.json`. To
regenerate it: `UPDATE_SNAPSHOTS=1 dotnet test --filter RouteAuthorizationSnapshotTests`, then read
the diff. A policy declared but never registered passes the snapshot and fails at run time, which is why
an E2E or integration check signs in as each role on the changed routes.

**Discharges.** NF-SEC-02.

---

### PR-SEC-05: Secrets never enter source control, config files or logs

**Principle.** No credential, key, connection string with a password, or token is committed: not in
`appsettings*.json`, not in a script, not in a tracked `.claude/settings*.json` permission rule, and
not in a log line or a commit message.

**Why.** Git history is forever, and a secret pasted into an allow rule or a script is as committed as
one in code.

**Applied here.** Development: `dotnet user-secrets`. Production: Key Vault (PR-OPS-05). Development
seed passwords are public by design and exist only in Development.

**Discharges.** NF-SEC-05.

---

### PR-SEC-06: Never put a password or token in a URL

**Principle.** Passwords and tokens travel in a POST body or a message body. A link that carries a
token (an invitation, a reset) is the one exception, and its page exchanges the token through a POST
before doing anything.

**Why.** Telemetry keeps the query string, and so do browser history and request logs.

**Applied here.** Sign-in, password reset and invitation forms post to controller endpoints.

**Discharges.** NF-SEC-06.

---

### PR-SEC-07: Sign-in refusals look the same, and lockout is on

**Principle.** An unknown email, a wrong password, a deactivated account and a locked account get the
same message and the same redirect, and leave no session cookie. Identity lockout is enabled.

**Why.** Different messages tell an attacker which emails have accounts. In the app this template came
from, the test audit (PR-TEST-01) found there was no lockout on failed passwords at all.

**Applied here.** `lockoutOnFailure: true` on every password sign-in, browser and token alike, and one
message constant for every failure (`AccountEndpoints.InvalidCredentialsMessage`); lockout settings in
configuration (NF-SEC-09). Failed sign-ins emit an activity event with the entered email and no
actor, and the reason doesn't distinguish the cases (NF-ACT-04).

**Discharges.** NF-SEC-08, NF-SEC-09.

---

### PR-SEC-08: Render what people type as text

**Principle.** User-entered text is rendered through normal Razor output, which encodes it. Nothing
wraps user content in `MarkupString`, and nothing builds HTML by concatenating it.

**Why.** An admin page that renders customer-typed text as HTML lets a customer run script as the
administrator.

**Applied here.** `HtmlEscapingGuardTests` (Architecture) fails on any `MarkupString` or
`AddMarkupContent` in the UI. A genuinely trusted source (static content the team wrote) is added to
a pinned exemption list in that test, deliberately, in review. Markdown that people write
is rendered with raw HTML disabled.

**Discharges.** NF-SEC-10.

---

### PR-SEC-09: Sign in and out over HTTP, never from an interactive component

**Principle.** Setting or clearing the auth cookie happens in HTTP endpoints under `/api/account/*`.
An interactive component never calls `SignInAsync` or `SignOutAsync`; it submits a form that posts to
the endpoint.

**Why.** An interactive component runs over the circuit's WebSocket, where there's no HTTP response
to put a cookie on and `HttpContext` is null. The failure shows as `HttpContext is null` or a sign-in
that silently doesn't stick.

**Applied here.** `Endpoints/AccountEndpoints.cs`. The login page collects the fields with MudBlazor,
then submits a hidden form through `templateApp.submitForm` in `wwwroot/js/app.js`; antiforgery is
validated on the post. Clients that aren't a browser (the mobile app, an agent) get a bearer token
from `/api/auth/token` (`Endpoints/TokenEndpoints.cs`) with the same lockout and the same principal.

**Discharges.** NF-SEC-01.

---

### PR-SEC-10: Security tokens are long, random, single-use, short-lived, and never logged

**Principle.** Invitation, reset and access-link tokens come from a cryptographically secure
generator with at least 256 bits, are single-use, expire, are superseded by a newer one, and appear
only in the message sent to the person, never in a UI, a response to anyone else, a log, or
telemetry.

**Why.** A token is a password with a timer. One in a log is a password in a log.

**Applied here.** Prefer Identity's token providers. A custom token is stored hashed.

**Discharges.** NF-SEC-07, NF-ACT-03.

---

### PR-SEC-11: Public forms pass a human check and a rate limit, on every host they're served from

**Principle.** Every unauthenticated submission is checked server-side by a human-verification
service and rate-limited per source. Every hostname the app or a form is served from is on the
verification service's allowed-hosts list before it goes live.

**Why.** In the app this template came from, a new domain was missing from the bot check's allowed
hosts. The widget refused to produce a token, the form never posted, and so nothing reached the
server and nothing showed in the logs: zero sign-ups for eight days, found in a browser console. That
list lives in the vendor's dashboard, not the repo, which is why it's easy to forget.

**Applied here.** Add the allowed-hosts step to the plan's rollout whenever a domain changes. Before
fixing a verification failure seen only in Playwright, confirm it in a real browser (PR-AI-17).

**Discharges.** NF-SEC-11.

---

### PR-SEC-12: Privacy: keep sensitive data out of telemetry, and don't hold what you don't need

**Principle.** No telemetry, log or activity event holds sensitive personal information (passwords,
card numbers, bank or government numbers, full tokens). Personal information sent to a third-party
store is the minimum a diagnostic question needs: ids and roles before names and emails. Data about a
person who isn't a user is erased when its purpose ends. Agent reports and commit messages carry
counts and ids, not customer data.

**Why.** Telemetry lives in a third-party store for months. In the app this template came from,
activity events carried each actor's email into a store with 90-day retention, while the user id and
role answered nearly every question without it; whether to keep it is a spec decision, raised rather
than quietly changed.

**Applied here.** The activity emitter filters sensitive values and marks a redaction (NF-ACT-03).
Query-parameter values named as sensitive are replaced with `[REDACTED]` (NF-ACT-05).

**Discharges.** NF-ACT-03, NF-ACT-05, NF-DATA-03.

---

### PR-SEC-13: Copies of production lose their credentials before anything runs on them

**Principle.** A local restore or a cloud copy of production has every stored credential blanked by
a scrub script before an app starts on it, and the script fails if any remain. A new secret column is
added to the scrub in the same change.

**Why.** A production copy running with production credentials can send real messages and charge
real cards from a laptop.

**Applied here.** `tools/backup-prod.sh` runs the scrub after import. A guard test fails on a
credential column the scrub doesn't cover (add it with the first stored credential; PR-TEST-13).

**Discharges.** NF-INT-05, NF-SEC-05.

---

### PR-SEC-14: CI reaches Azure with short-lived identity, and only from `main`

**Principle.** GitHub Actions signs in to Azure with OpenID Connect federated credentials, not a
stored secret. The deploy environment can be used only by `main`. Inputs reach scripts through `env:`,
validated before any sign-in.

**Why.** A long-lived cloud secret in a repository can be read by any workflow change. A branch that
can run the deploy job can deploy anything.

**Applied here.** `.github/workflows/` and `infra/`: a federated credential per environment, a GitHub
environment with a branch policy, and branch protection on `main`.

**Discharges.** NF-SEC-05.

<!-- [opt:multitenancy] -->
---

### PR-SEC-15: A login belongs to one tenant, and so does everything it reaches

**Principle.** Each login belongs to exactly one tenant, and the tenant comes from the signed-in
person's claim, never from a URL or form value the person can change. Every link the system sends
names the person's own tenant. Anything that resolves a tenant's custom role matches on the tenant as
well as the role name.

**Why.** Identity role names are global while a custom role belongs to one company, so two tenants
that both name a role "Billing" would share each other's permissions if matched by name alone.

**Applied here.** `ITenantContext` is filled from the claim at sign-in (PR-DATA-15). People aren't
covered by the query filter, so user lookups filter by tenant explicitly and are tested with a second
tenant present.

**Discharges.** NF-SEC-13, NF-SEC-14.
<!-- [/opt:multitenancy] -->

<!-- [opt:mcp] -->
---

### PR-SEC-16: An agent acts as a person, with that person's permissions, plus its own

**Principle.** An AI agent connects to the MCP endpoint as a person, with a bearer token issued to
that person, and needs the `AgentAccess` permission to connect at all. Each tool checks the same
permission its matching screen would.

**Why.** An agent can do in a minute what a person does in a day. It must never be able to do
anything its person couldn't, and granting or revoking `AgentAccess` on a role turns agents on or off
for everyone who holds it.

**Applied here.** `Mcp/AppMcp.cs` maps `/mcp` with the bearer scheme and a `PermissionRequirement`
for `AgentAccess`. Tools that change data are separate from tools that read, and each is listed in
the spec that owns its data. If agents ever get their own sign-in flow (OAuth for a hosted
connector), keep it apart from the mobile sign-in (PR-SEC-17).

**Discharges.** NF-SEC-02, NF-SEC-03.
<!-- [/opt:mcp] -->

<!-- [opt:mobile] -->
---

### PR-SEC-17: The mobile API takes bearer tokens only, and names its permissions

**Principle.** Every `/api/mobile` endpoint authenticates with a bearer token from `/api/auth/token`,
never the browser's cookie, and names its permission like any page. When the mobile app and agents
need different audiences or session lengths, they get separate sign-in endpoints and token scopes,
and neither token can reach the other's surface.

**Why.** A cookie-authenticated API can be driven by any page the person visits. And the two token
holders have different audiences: in the app this template came from, the mobile app was for
everyone in the field while agent access was for administrators, and routing both through one
authorize endpoint would have put a broad sign-in path inside the boundary meant to keep agents
narrow.

**Applied here.** `Endpoints/MobileEndpoints.cs` requires `IdentityConstants.BearerScheme`. Verify
that no token and a garbage token each get 401.

**Discharges.** NF-SEC-02.
<!-- [/opt:mobile] -->
