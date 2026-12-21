# Migration Safety

> Read this before writing a migration that drops, renames or tightens anything, or a data
> migration of any kind.

## Why the Rules Exist

The web app applies pending migrations at startup, before it serves. During a deploy the previous
revision is still serving against the database the new one just migrated, and after a rollback the
previous build runs against the new schema indefinitely. **So every migration must leave the
previous build working.**

## Safe

| Operation | Why |
| --- | --- |
| Add a table, a view, an index | The old code doesn't reference it |
| Add a nullable column, or one with a default | The old code ignores it; its INSERTs still succeed |
| Widen a column (`nvarchar(50)` to `nvarchar(100)`) | Old values still fit |

## Unsafe in One Step

| Operation | What the previous build does |
| --- | --- |
| Drop or rename a column or table | `Invalid column name` / `Invalid object name` |
| Narrow a type | `String or binary data would be truncated` |
| Add a NOT NULL column without a default | `Cannot insert the value NULL` |
| Add a unique index over data that isn't unique yet | The migration itself fails, in production only |

## Two Deploys for a Breaking Change

1. **Add and coexist.** Add the new column (nullable), write both, read the new one with a fallback,
   and backfill. Ship it.
2. **Remove.** In a later deploy, once nothing reads the old column, drop it.

## A Data Migration Needs the Data

A migration that rewrites rows passes on a fresh database because the rows it rewrites aren't
there: every UPDATE matches nothing. The collisions exist only in production. In TurfHand a rename
of permission keys passed every test and crash-looped in production on `Msg 2601`, duplicate key,
because one role already held the new name. Two lessons from that one:

- **De-duplicate before the rename, never after.** A unique index is checked per statement, so a
  tidy-up DELETE at the end of the batch never runs; the UPDATE throws first.
- **Run it against production's rows first:** `./tools/backup-prod.sh`, then
  `./tools/worktree.sh up --skip-seed`, and query the result. `./tools/worktree.sh ship` refuses a
  new migration until you pass `--migration-verified`.

And the mirror image: **a backfill never reaches rows seeded after it.** Migrations run before
seeding, so on every fresh database (and in any code path that creates rows, like provisioning a
new tenant) the backfilled value never arrives. Set the value everywhere the row is created, and
check a fresh database as well as a restore.

## SQL Server Specifics That Bite

- **Filtered indexes don't allow `OR`** (`Msg 156`). Drop the filter and use `INCLUDE`.
- **The unit tests can't see any of this.** The in-memory provider ignores indexes, constraints and
  DDL entirely. A migration isn't tested until real SQL Server has run it: start the stack and let
  it apply, and use a Testcontainers integration test for anything constraint-shaped.
- **Hand-run `sqlcmd` against a table with a filtered index needs `-I`** (QUOTED_IDENTIFIER ON), or
  every write fails with `Msg 1934`. The app is unaffected; SqlClient turns it on.

## When a Migration Fails in Production

The new revision dies at startup, Container Apps keeps the previous revision serving, and the deploy
fails at `tools/verify-revision.sh`. EF Core runs each migration in a transaction, so a single
failed migration leaves nothing behind, but earlier migrations in the same deploy stay applied.
Read the console log for the error, fix forward, and see [RUNBOOK-ROLLBACK.md](RUNBOOK-ROLLBACK.md).

## Checklist

- [ ] Only safe operations, or split across two deploys
- [ ] The previous build still works against the new schema
- [ ] A data migration de-duplicates before it renames
- [ ] Applied to a copy of production (`backup-prod.sh` + `up --skip-seed`), and the result queried
- [ ] Applied to a fresh database too, when it backfills
