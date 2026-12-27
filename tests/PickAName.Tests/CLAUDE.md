# Unit, Guard and Web Host Tests

> Loaded when you work in this folder. The rules for writing tests are in
> [`docs/dev/unit-tests.md`](../../docs/dev/unit-tests.md) and [`docs/principles/testing.md`](../../docs/principles/testing.md).

## What lives where

| Folder | What | Runs in |
|---|---|---|
| `Security/`, `Services/`, ... | Unit tests: rules and calculations | By class while building; all of them in the gate (`./tools/worktree.sh verify`) and CI |
| `Architecture/` | Guard tests: rules the build enforces, by scanning source, `infra/` or assemblies | The gate and CI |
| `Web/` | The real app in process (`WebApplicationFactory<Program>`): endpoints, middleware, cookies | The gate and CI; no Docker |

## Running them

While building, run only the classes for what you changed. Every unit and guard test runs once, in
the final run (PR-TEST-15).

```bash
./tools/worktree.sh verify --unit "ClassName~HealthEndpointTests"             # while building
./tools/worktree.sh verify                                                    # build + every test here: the gate
```

There is no database, so there are no integration tests. Nothing in this project may need Docker:
the gate and CI run every class.

## Names cite the spec

A test that proves an acceptance criterion is named for it: `AC_03_20_IdsAreDistinctAndFromTheAlphabet`.
When it goes red, its name says which promise broke. Expected values come from the spec or from
arithmetic you did by hand, never from running the code.

## Guard tests

Each guard has a **scan floor** (it fails if it looked at suspiciously little) and a **planted
violation** (a self-test proving it can catch what it forbids). Two guards in the project this
template came from had blind spots that let real violations through; both rules exist because of that.
A new guard follows the same shape.

- `ProjectReferenceTests` fails when Core picks up a web dependency or anything references UI.
  A service that needs the web belongs in UI; one that doesn't belongs in Core (PR-ARCH-01).
- `SingleInstanceTests` fails when `infra/` lets the web app run more than one replica. Live
  sessions are in one process's memory, so a second replica would split them (CAP-03 plan A2).
- `HtmlEscapingGuardTests` fails on raw markup rendering without an exemption.
- `LookStylesGuardTests` fails when a `SessionLook` is missing any of its parts (`docs/dev/adding-a-look.md`), its
  stylesheet leaves out a color the pages use, or a file every look shares names one (CAP-07-BR-01).
