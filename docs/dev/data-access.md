# Data Access: Contexts, Queries, Time and Telemetry

> Read this before writing or splitting a service that touches the database, before showing or
> comparing a date or time, or when a "nothing happens" or "a second operation was started" report
> comes in. The rules are the DATA principles in
> [`../principles/data-architecture.md`](../principles/data-architecture.md); this guide is the how.

## One Context per Operation

Blazor Server gives each circuit one scoped `AppDbContext`, and it doesn't serialize async event
handlers. While one handler awaits something slow, the circuit runs the next click's handler on the
same context, EF Core's concurrency detector throws
`InvalidOperationException: A second operation was started on this context instance`, and the
exception tears down the circuit. The person sees a page that quietly stops responding: every button
does nothing. On a phone it's reported as "I tapped Upload and nothing happened."

In the app this template came from, that ran in production for at least a month, one to seven times a
day, on four unrelated pages, before a failed notification's log carried the exception as its reason.

**The rule:** a service takes `IDbContextFactory<AppDbContext>` and opens its own context per public
operation.

```csharp
public sealed class WidgetService(IDbContextFactory<AppDbContext> contextFactory, TimeProvider clock)
{
    public async Task<WidgetResult> RenameAsync(int id, string name, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var widget = await db.Widgets.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (widget is null) return WidgetResult.NotFound;
        await ApplyRenameAsync(db, widget, name, ct);   // helper takes the context first
        await db.SaveChangesAsync(ct);
        return WidgetResult.Ok;
    }

    private static Task ApplyRenameAsync(AppDbContext db, Widget widget, string name, CancellationToken ct) { ... }
}
```

- **One context per operation, not per method.** A private helper takes the context as its first
  parameter, so everything one operation does stays on one context and stays atomic. Splitting a
  context inside an operation breaks a transaction without anyone noticing.
- **A public method never takes a context.** That hands the lifetime back to the caller. When an
  in-service caller needs to share its own context, add a private overload and keep the public
  method as the front door.
- **The synchronous `CreateDbContext()` exists** for the rare call site that can't be async.

`DbContextPerOperationTests` (Architecture) enforces both rules. The scoped `AddDbContext`
registration stays in `Program.cs` anyway, because Identity's stores, the readiness health check and
startup migration resolve a context directly.

<!-- [opt:multitenancy] -->
With tenancy on, services get their contexts through `TenantDbContextFactory`, which sets the
context's `CurrentTenantId` from `ITenantContext` before handing it out. The query filter compares
against that instance's value, so a context made for no tenant sees nothing.
<!-- [/opt:multitenancy] -->

**When a "nothing happens" report comes in**, search the logs before debugging the click handler:

```kql
ContainerAppConsoleLogs_CL | where Log_s has 'A second operation was started on this context'
```

### A save that persists nothing

The trap when splitting a service: a method that changes an entity the **caller** loaded and then
calls `SaveChangesAsync` on its own context writes nothing. The new context tracks only what it
fetched. There's no error, and the unit suite can't see it, because tests share one context and the
write appears to land.

The fix is to re-read the row through your own context, change it there, and copy the result back
onto the caller's instance if the caller keeps rendering it:

```csharp
var row = await db.Invoices.FirstOrDefaultAsync(i => i.Id == invoice.Id, ct);
if (row is null) return false;
row.Status = InvoiceStatus.Overdue;
await db.SaveChangesAsync(ct);
invoice.Status = row.Status;   // the caller renders from what it passed in
```

To find them: look for a method that creates a context, calls `SaveChangesAsync`, and never queries
or `Add`s through it.

**The nastier variant**, which that search misses: a method that takes an entity, opens its own
context, queries through it (so it looks ordinary), and then writes to the entity it was handed or
something reached through it. The query makes it look like a context user; the write lands on the
caller's change tracker and is never saved. In the app this template came from, one did exactly this
to a parent's status, and an automatic completion feature silently stopped firing. One E2E test
against real SQL caught it.

**So: a method that writes to an entity it didn't load takes the caller's context.** Make it
`internal` and pass the context first. Where the caller is in another assembly, the method stays
public, takes the context, and is named in an exemption list in `DbContextPerOperationTests` with the
reason. The guard has no exemptions today; add a pinned list when the first one is needed.

### A child component racing its parent

1. A page's `OnInitializedAsync` awaits a query.
2. Blazor renders the page during that await.
3. The render mounts a child component (a badge, a favorites star, a sub-panel).
4. The child's `OnInitializedAsync` hits the same context.

`OnAfterRenderAsync(firstRender: true)` doesn't avoid it; "first render" happens after the parent's
first await. Components call services, and every service owns its contexts, so this is closed off at
the source (PR-ARCH-02).

### Unit tests share one context on purpose

The test fixtures hand one context to every service under test, which keeps fixtures simple and
fast. The blind spot is real: a flow that quietly stopped being atomic, or a lost write, still passes
there. E2E against real SQL covers it.

## Transactions

The context is registered with `EnableRetryOnFailure`. A retrying strategy refuses a transaction you
start yourself, because it can't replay half of one. Wrap the whole unit of work:

```csharp
var strategy = db.Database.CreateExecutionStrategy();
await strategy.ExecuteAsync(async () =>
{
    await using var tx = await db.Database.BeginTransactionAsync(ct);
    ... // several saves
    await tx.CommitAsync(ct);
});
```

The in-memory provider ignores transactions; a unit test of code that opens one builds its context
with `.ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))`.

## Queries That Ship

**Filter and order on the entity, then project.** EF can't translate an `OrderBy` on a projected
record, so this throws `could not be translated` at run time while every in-memory test passes:

```csharp
// Wrong: orders the projection
db.Widgets.Select(w => new WidgetRow(w.Id, w.Name)).OrderBy(r => r.Name)

// Right
db.Widgets.OrderBy(w => w.Name).Select(w => new WidgetRow(w.Id, w.Name))
```

A query whose shape matters gets a `*SqlIntegrationTests` test against real SQL Server (see
[unit-tests.md](unit-tests.md), "What Needs Real SQL Server").

Use `AsNoTracking()` for reads you won't save. Page anything that can grow (NF-PERF-03).

## Decimals

An unconfigured `decimal` would default to `decimal(18,2)`, so 0.0123 would be stored as 0.01.
`AppDbContext.ConfigureConventions` gives every decimal `(18,4)` by default; a property that needs
another scale configures it explicitly. `DecimalPrecisionTests` holds every decimal in the model to
having a precision.

## Migrations and Seeding

```bash
dotnet ef migrations add Name --project src/TemplateApp.Core --startup-project src/TemplateApp.UI
```

Migrations apply on startup in every environment, followed by `Seeder.SeedAsync`. Before a migration
ships, it runs against real SQL Server and against pre-migration rows: see
[deploy-and-migrations.md](deploy-and-migrations.md) and PR-DEL-05.

- **The seeder is idempotent** and guards each row on the column its unique index is on. A seeder
  that guards on email when the index is on another column crashes startup over a production restore
  with `Msg 2601` and exit 134, after the schema has already migrated, so it looks like a hang.
- **A backfill runs before the seed**, so on a fresh database it touches nothing. Set a new column's
  value everywhere the row is created, and check a fresh database as well as a restore (PR-DATA-11).
- **Only add in a migration**; split breaking changes across two releases (PR-DATA-09).
- **De-duplicate before a rename** (PR-DATA-10).

## Time: Store UTC, Show Business Time

The requirements are NF-TZ-01 to NF-TZ-04 in
[`../specs/cross-cutting-concerns.md`](../specs/cross-cutting-concerns.md).

- **Take `TimeProvider`, never the static clock.** `clock.GetUtcNow()` in services; tests use a fake
  provider with a fixed instant.
- **Never call `ToLocalTime()`, `DateTime.Now` or `DateTime.Today` on the server.** The server runs
  UTC in Azure, so they silently give UTC. Things flip to Overdue five to six hours early in the
  evening, and a dialog's default date becomes tomorrow after 7 PM Central.
- **"Today" and period boundaries are business-local.** Compute the boundary in the business time
  zone, then convert to UTC for the query. The first capability that needs it adds one Core service
  for the conversion; everything after uses it.
- **Razor components too.** A date picker's default or `MaxDate` comes from that service, not
  `DateTime.Today`. To E2E-test it, set the business zone far east and far west (UTC+14 and UTC-12
  together catch a server-clock default at any hour).
- **Date-only values stay dates.** Use `DateOnly`, compare with business-local today, and never shift
  them to UTC.
- **A time a person types** is converted from business time to UTC on write.
- **DST:** in America/Chicago, 2026-03-08 is 23 hours long and 2026-11-01 is 25.

## Telemetry Values Must Be Scalars

`UserActivity.Record` passes its fields to `ILogger.BeginScope` as a list of key-value pairs, and the
provider turns each pair into its own property. A non-primitive value in a scope is rendered with
`ToString()`: a dictionary arrives as the literal text
`System.Collections.Generic.Dictionary`2[System.String,System.String]` and every property inside it
is lost. In the app this template came from, that shipped and went unnoticed for the whole life of
the activity feature, because the event itself arrived with the right action and actor, and every
feature's unit test asserted against a fake emitter.

**When adding telemetry:** put scalars in the scope directly and serialize anything structured to
JSON. **When testing it:** a fake only proves the call site; one test exercises the real emitter and
reads the captured scope (PR-TEST-16).

## Normalizing on Write

- **Email:** trim before every lookup and save. Identity's normalized names and SQL Server's
  case-insensitive collation handle case. Never trim a password.
- **Phone numbers and other identifiers:** convert to one canonical form (for phones, E.164) on
  write. Test with the messy form a person types.
