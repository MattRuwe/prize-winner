# Pick-a-Name: Project Documentation

Status lives in one place, the Capabilities Overview table in
[`specs/00-specification-overview.md`](specs/00-specification-overview.md). This file holds the work
queue and a map of the docs. Which step each piece of work is on is in `tools/flow.sh status`.

## What to Work On Next

Product discovery fills this list, ranked. The next capability to build is the highest-priority one
whose dependencies are all implemented.

| Priority | ID | Capability | Dependencies | Notes |
|----------|----|-----------|--------------|-------|
| 1 | CAP-03 | Host a Raffle Session | None | Must Have. Its plan also removes the shelved CAP-01/02 code and the SQL Server, EF Core and Identity parts of the skeleton (no database) |
| 2 | CAP-04 | Enter a Raffle | CAP-03 | Must Have |
| 3 | CAP-05 | Draw Winners | CAP-03, CAP-04 | Must Have |
| 4 | CAP-06 | Manage Entrants | CAP-03, CAP-04, CAP-05 | Could Have; which controls is still open |

## Map

| Folder | Holds |
|--------|-------|
| [`WORKFLOW.md`](WORKFLOW.md) | The layers, the work item types and stages, and approvals |
| [`process/`](process/requirements-gathering.md) | How specs, plans and review rounds are written |
| [`specs/`](specs/00-specification-overview.md) | What the system does: the overview, one file per capability, cross-cutting concerns |
| [`principles/`](principles/README.md) | How we build anything here, one file per domain |
| [`plans/`](plans/) | How to build each piece, and how far along it is |
| [`dev/`](dev/) | Topic guides for working in the code |
