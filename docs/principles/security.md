# Security (SEC)

Owner: the product owner

Secrets, cookies and tokens, public forms, rendering, and privacy. Pick-a-Name has no accounts or
sign-in: the browser that creates a session is its host (CAP-03-DEC-01), so the account and
permission rules are retired below (CAP-03 plan A20).

---

### PR-SEC-01: Authorization names permissions, never roles (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-SEC-02: "May they do X?" is a permission; "what are they to us?" is a record (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-SEC-03: A new gated function gets its own permission, declared and granted (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-SEC-04: The route authorization snapshot passes before and after an authorization change (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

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

### PR-SEC-07: Sign-in refusals look the same, and lockout is on (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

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

### PR-SEC-09: Set cookies on HTTP responses, never from an interactive component

**Principle.** A cookie is set or cleared on an HTTP response: by middleware during the page request,
or by an HTTP endpoint a page posts to. An interactive component never tries to set one, and never
reads one; it asks a scoped service that was filled during prerender.

**Why.** An interactive component runs over the circuit's WebSocket, where there's no HTTP response
to put a cookie on and `HttpContext` is null. The failure shows as `HttpContext is null`, or a
cookie that silently never sticks.

**Applied here.** The host cookie (`pan-host`, CAP-03-BR-03) is issued by
`Security/HostBrowserMiddleware.cs` on page requests, and handed to the circuit through the scoped
`HostBrowser` service's persisted state (CAP-03 plan A4, A5). Components ask `HostBrowser`.

**Discharges.** None.

---

### PR-SEC-10: Security tokens are long, random, single-use, short-lived, and never logged

**Principle.** Invitation, reset and access-link tokens come from a cryptographically secure
generator with at least 256 bits, are single-use, expire, are superseded by a newer one, and appear
only in the message sent to the person, never in a UI, a response to anyone else, a log, or
telemetry.

**Why.** A token is a password with a timer. One in a log is a password in a log.

**Applied here.** A custom token is stored hashed: the host credential (`pan-host`, 256 random bits,
CAP-03 plan A4) is kept in the session store only as its SHA-256, and never logged.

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

### PR-SEC-13: Copies of production lose their credentials before anything runs on them (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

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



