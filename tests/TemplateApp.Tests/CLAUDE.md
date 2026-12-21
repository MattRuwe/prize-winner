# Unit, Guard and Integration Tests

> Loaded when you work in this folder. The rules for writing tests are in
> [`docs/dev/unit-tests.md`](../../docs/dev/unit-tests.md) and [`docs/principles/testing.md`](../../docs/principles/testing.md).

## What lives where

| Folder | What | Runs in |
|---|---|---|
| `Security/`, `Services/`, ... | Unit tests: rules and calculations, in-memory EF Core | By class while building; all of them in the gate (`./tools/worktree.sh verify`) and CI |
| `Architecture/` | Guard tests: rules the build enforces, by scanning source or the model | The gate and CI |
| `Integration/` | Real SQL Server in a Testcontainers container, and the real app in process (`AppFactory`) | By name, before landing; needs only Docker |

## Running them

While building, run only the classes for what you changed. Every unit and guard test runs once, in
the final run (PR-TEST-15).

```bash
./tools/worktree.sh verify --unit "ClassName~PermissionsTests"                # while building
./tools/worktree.sh verify                                                    # build + unit + guard tests: the gate
dotnet test tests/TemplateApp.Tests --filter "TestCategory=Integration&ClassName~MigrationTests"
./tools/worktree.sh verify --integration "ClassName~MigrationTests"             # the same, through the gate
```

Integration classes share one SQL Server container per run (`Integration/SqlServer.cs`), and each
class gets its own database. Tag every class that needs Docker `[TestCategory("Integration")]`, or
the gate and CI will try to start a container.

## Names cite the spec

A test that proves an acceptance criterion is named for it: `AC_02_06_AMemberIsRefusedTheUserDirectory`.
When it goes red, its name says which promise broke. Expected values come from the spec or from
arithmetic you did by hand, never from running the code.

## Guard tests

Each guard has a **scan floor** (it fails if it looked at suspiciously little) and a **planted
violation** (a self-test proving it can catch what it forbids). Two guards in the project this
template came from had blind spots that let real violations through; both rules exist because of that.
A new guard follows the same shape.

- `RouteAuthorizationSnapshotTests` compares who can open each page with
  `Fixtures/route-authorization.json`. An intended change: regenerate with
  `UPDATE_SNAPSHOTS=1 dotnet test tests/TemplateApp.Tests --filter RouteAuthorizationSnapshotTests`
  and review the diff in the same commit.
- `ProjectReferenceTests` fails when Core picks up a web dependency or anything references UI.
  A service that needs the web belongs in UI; one that doesn't belongs in Core (PR-ARCH-01).
- `E2EResetCoverageTests` fails when a new table is missing from `TestDataReset`. Add it there,
  children before parents.
