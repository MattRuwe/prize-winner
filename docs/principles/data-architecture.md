# Data Architecture (DATA)

Owner: the product owner

Entity ownership, database contexts, query patterns, deletion, time, and migrations. Code examples
and traps are in [`../dev/data-access.md`](../dev/data-access.md). Deploying a migration is in
[delivery-change.md](delivery-change.md).

---

### PR-DATA-01: A service opens its own database context for each public operation

**Principle.** A service takes `IDbContextFactory<AppDbContext>` and opens a new context in
each public method: `await using var context = await _dbFactory.CreateDbContextAsync();`. It never
holds a context across operations.

**Why.** Blazor Server gives each circuit one scoped context, and it doesn't serialize async event
handlers. While one handler awaits a slow call, the next click runs on the same context, EF Core
throws `A second operation was started on this context instance`, and the exception tears down the
whole circuit. To the person, every later button does nothing. In the app this template came from,
that ran in production for at least a month, one to seven times a day, on four unrelated pages, and
was traced only when a failed notification's log carried the concurrency exception as its reason.

**Applied here.** `DbContextPerOperationTests` (Architecture) fails on a service that injects
`AppDbContext` directly. The scoped `AddDbContext` registration stays, because Identity's
stores, the readiness health check and startup migration resolve a context directly. When a "nothing
happens" report comes in, search the logs for `A second operation was started` before debugging the
click handler.

**Discharges.** NF-ERR-04.

---

### PR-DATA-02: One context per operation, not per method

**Principle.** Everything one operation does runs on one context. A private helper takes the
context as its first parameter. A public method never takes a context; when an in-service caller
needs to share one, add a private overload and keep the public method as the front door.

**Why.** Splitting a context inside an operation breaks its atomicity without any visible sign:
the first save commits, the second fails, and the database is half-changed.

**Applied here.** `DbContextPerOperationTests` also fails on a public method with a context
parameter. Multi-save operations use a transaction through the execution strategy (PR-DATA-04).

**Discharges.** NF-ERR-04.

---

### PR-DATA-03: A method that writes to an entity it didn't load takes the caller's context

**Principle.** If a method changes an entity that was loaded by its caller, it takes the caller's
context as its first parameter and is `internal`. A method that opens its own context only writes to
entities it loaded through that context.

**Why.** A new context tracks only what it fetched. Changing an entity the caller loaded and then
saving your own context writes nothing, with no error. The unit suite can't see it, because tests
share one context and the write appears to land. In the app this template came from, six methods
had this shape after a service split, and the worst one also queried through its own context, so it
looked ordinary: it set a parent's status to Completed on the caller's entity, saved its own
context, and a whole automatic completion feature silently stopped firing. One E2E test against real
SQL caught it.

**Applied here.** To find the simple form, look for a method that creates a context, calls
`SaveChangesAsync`, and never queries or adds through it. The fix is to re-read the row through your
own context, change it there, and copy the result back onto the caller's instance if the caller
keeps rendering it. Where `internal` isn't possible across assemblies, the method stays public, takes
the context, and is named in an exemption list in `DbContextPerOperationTests` with the reason
(add the list, pinned, when the first one is needed).

**Discharges.** NF-ERR-04.

---

### PR-DATA-04: Use the execution strategy for transactions

**Principle.** The context uses `EnableRetryOnFailure`. An operation that needs a transaction wraps
it in `context.Database.CreateExecutionStrategy().ExecuteAsync(...)`, never a bare
`BeginTransactionAsync`.

**Why.** A retrying execution strategy refuses a user-initiated transaction, because it can't replay
half of one. The failure appears only against real SQL Server; the in-memory provider ignores
transactions.

**Applied here.** See `../dev/data-access.md`, "Transactions". In unit tests, a context that opens a
transaction needs `.ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))`.

**Discharges.** NF-ERR-04.

---

### PR-DATA-05: Filter and order on the entity, then project

**Principle.** A query applies `Where` and `OrderBy` to entity properties before `Select` projects to
a DTO or record.

**Why.** EF Core can't translate an order on a projected record, so the query throws `could not be
translated` at run time. The in-memory provider runs it happily, so every unit test passes. In the
app this template came from, two agent-facing tools shipped this way and threw on every production
call. The fix came with a Testcontainers test running the exact calls that failed.

**Applied here.** A query whose shape matters goes in a `*SqlIntegrationTests` class (PR-TEST-08).

**Discharges.** None.

---

### PR-DATA-06: Give every decimal an explicit precision

**Principle.** Every `decimal` property in the model has an explicit precision and scale.

**Why.** EF Core defaults an unconfigured decimal to two decimal places on SQL Server. A review in
the app this template came from caught that 0.0123 inches of rain would have been stored as 0.01,
and anything under half a hundredth as zero, before a line of the feature was written.

**Applied here.** `DecimalPrecisionTests` (Architecture) reflects over the model and fails on any
decimal without a configured precision. Money is `decimal(18,2)` unless the spec says otherwise;
measured quantities take the precision their spec states.

**Discharges.** NF-DATA-05, NF-DATA-06.

---

### PR-DATA-07: Store UTC, compute "today" in business time, keep dates as dates

**Principle.** Moments are stored in UTC. "Today" and every period boundary are computed in the
business time zone, then converted to UTC for the query. Date-only values are `DateOnly` (or a date
at local midnight, consistently) and compared with business-local today. Nothing on the server calls
`DateTime.Today`, `DateTime.Now` or `ToLocalTime()`.

**Why.** The server runs in UTC, so `DateTime.Today` and `ToLocalTime()` silently give UTC. In the
app this template came from, things flipped to Overdue five to six hours early, and a payment
dialog defaulted to tomorrow after 7 PM Central, which the server then refused.

**Applied here.** Services take `TimeProvider` rather than reading the clock, so tests can fix the
time. The first capability that needs a business-local date adds one Core service that owns the
conversion (`GetBusinessTodayAsync()`, `ConvertFromUtc`, `ConvertToUtc`), and every later caller uses
it rather than calling `TimeZoneInfo` inline. Razor components too: a dialog's default date comes from the service. A time a person
types is converted to UTC on write. Tests cover the DST days (America/Chicago 2026-03-08 is 23 hours,
2026-11-01 is 25).

**Discharges.** NF-TZ-01, NF-TZ-02, NF-TZ-03, NF-TZ-04.

---

### PR-DATA-08: Migrations live in Core and apply at startup; seeding is idempotent and guards on the real index

**Principle.** Migrations are in `TemplateApp.Core` and apply on startup in every environment,
followed by `Seeder.SeedAsync`. The seeder can run any number of times, and each seeded row is
skipped by checking the column the unique index is actually on.

**Why.** A seeder that guards on email when the unique index is on the identity user id crashes the
app on startup (exit 134, `Msg 2601`) the first time it runs over a restored production copy. The
schema is already migrated when it dies, so it looks like a startup hang, not a seed bug.

**Applied here.**
`dotnet ef migrations add Name --project src/TemplateApp.Core --startup-project src/TemplateApp.UI`.
`Seeder.SeedAsync(isDevelopment)` creates the built-in roles always, the first administrator once in
production from configuration, and the `Seeder.DevAccounts` only in Development. Development seed
data is skipped over a production restore (`run-dev.sh --skip-seed`). The development password is
public and those accounts exist nowhere else.

**Discharges.** None.

---

### PR-DATA-09: Change the schema in a way the running version survives

**Principle.** A migration only adds: a nullable column, a column with a default, a table, an
index, a wider column. A breaking change (drop, rename, narrow, a new `NOT NULL` without a default)
is split across two releases: add and write both, then remove the old one a release later.

**Why.** During a deploy the old revision keeps serving against the schema the new revision just
migrated. If the new revision fails to start, the old one keeps serving for good. A dropped or
renamed column breaks the version that's still answering customers.

**Applied here.** Before a migration ships: only additive operations, or the two-phase pattern
named in the plan; the old code still runs against the new schema; the migration has run against
pre-migration rows (PR-DEL-05).

**Discharges.** NF-DR-01.

---

### PR-DATA-10: De-duplicate before a rename, never after

**Principle.** A data migration that renames or merges values removes the rows that would collide
first, then renames.

**Why.** A unique index is enforced per statement, so a clean-up `DELETE` at the end of the batch
never runs; the `UPDATE` throws first. In the app this template came from, a migration renamed one
permission key to another that the same role already held, and production rejected it with
`Msg 2601 ... duplicate key value is (1, receipts)`. It passed locally, because a fresh seed never had
the old key, so the `UPDATE` matched nothing.

**Applied here.** Test a data migration on a database holding the rows it rewrites (PR-DEL-05).

**Discharges.** NF-DR-01.

---

### PR-DATA-11: A backfill also sets the value everywhere the row is created

**Principle.** When a new column gets a backfill in a migration, the same value is also set at every
place that creates the row: the seeder and any provisioning code. Check a fresh database as well as
a restored copy.

**Why.** Migrations run before seeding, so on a fresh database the table is empty when the backfill
runs and every seeded row takes the model's default. A restored production copy is the one
environment that can't show it. In the app this template came from, a flag that made a service
advance a schedule was backfilled correctly in production and missing on every fresh database and
every new customer account. Three full E2E runs passed over it. Querying the database after startup
caught it.

**Applied here.** A fresh database takes `./tools/worktree.sh down` and `up`, because a plain restart
keeps the old data.

**Discharges.** None.

---

### PR-DATA-12: Deactivate what history points at; restrict deletes

**Principle.** A record other records refer to is deactivated (`IsActive = false`), not deleted, and
history that refers to it keeps displaying. Foreign keys default to `DeleteBehavior.Restrict`;
cascade is a deliberate choice named in the plan.

**Why.** A cascade delete that removes history is unrecoverable and silent. A hard delete that a
foreign key blocks is at least loud.

**Applied here.** Active-only lists filter on `IsActive`. A person's removal keeps their past
activity attributed to them.

**Discharges.** NF-DATA-02.

---

### PR-DATA-13: Normalize on write: trim and fold emails, canonicalize identifiers

**Principle.** Email addresses are trimmed before every lookup and save, and compared without
regard to case. Phone numbers and other identifiers are stored in one canonical form, converted on
write. Passwords are never trimmed.

**Why.** A padded or differently cased email reads as a second person. An identifier stored in two
forms breaks every de-duplication that compares them.

**Applied here.** Identity's normalized names and SQL Server's case-insensitive collation handle
case; code trims. Tests seed the messy form a person would type (`402-555-0111`, ` Pat@Example.com `)
and assert the stored canonical value (PR-TEST-04).

**Discharges.** NF-DATA-04.

---

### PR-DATA-14: The system sets created and changed times, in one place

**Principle.** Every entity has `CreatedAt` and `UpdatedAt` in UTC, set by the context when it
saves. Call sites never set them by hand.

**Why.** Hand-set timestamps get missed, and a background process that bumps `UpdatedAt` makes the
field useless for its real question, "when did a person last touch this". A process that must not
count as a change sets nothing.

**Applied here.** The first entity that needs timestamps adds an interface (for example
`IHasTimestamps`) that `AppDbContext.SaveChangesAsync` stamps. Identity's own tables are the
exception.

**Discharges.** NF-DATA-01.

<!-- [opt:multitenancy] -->
---

### PR-DATA-15: Every tenant-owned entity is filtered by tenant, automatically

**Principle.** Every entity that belongs to a tenant implements `ITenantScoped`, carries `TenantId`,
and is covered by a global query filter on the current tenant. The context stamps `TenantId` on
insert. No query of an `ITenantScoped` entity adds the tenant filter by hand, and `IgnoreQueryFilters()` appears only in code
whose job is to work across tenants, with a comment saying why.

**Why.** A hand-written tenant filter is forgotten exactly once, and that once leaks another
company's data. A filter in one place can't be forgotten.

**Applied here.** `AppDbContext` applies the filter to every `ITenantScoped` entity by convention and
stamps `TenantId` on insert, refusing a write that names another tenant; a context acting for no
tenant sees nothing and can insert nothing. `TenantDbContextFactory` sets the context's tenant from
`ITenantContext`. `TenantEntityRegistrationTests` (`tests/TemplateApp.Tests/Multitenancy/`) fails on an entity with a `TenantId`
that doesn't implement `ITenantScoped`. `AppUser` isn't query-filtered, so user lookups filter by
tenant by hand. Background work creates one DI scope per tenant and sets `ITenantContext` before
resolving services. A seed helper that calls synchronous `SaveChanges` must set the tenant first, or
the row lands in tenant 0 and the filter hides it. Identity role names are global, so anything that
resolves a tenant's custom role matches on tenant as well as name.

**Discharges.** NF-SEC-13.
<!-- [/opt:multitenancy] -->
