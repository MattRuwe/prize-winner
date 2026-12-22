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
| 2 | CAP-04 | Enter a Raffle | CAP-03 | Must Have. Specified ([spec](specs/04-cap-enter-raffle.md)); plan written, reviewed ([plan](plans/enter-and-draw-implementation.md), shared with CAP-05). Its plan load-tests a full 500-entrant session before cutover |
| 3 | CAP-05 | Draw Winners | CAP-03, CAP-04 | Must Have. Specified ([spec](specs/05-cap-draw-winners.md)); plan written, reviewed ([plan](plans/enter-and-draw-implementation.md)). Amends the CAP-03 host screen. www.picka.name moves to the new app once CAP-04 and CAP-05 ship |
| 4 | CAP-06 | Manage Entrants | CAP-03, CAP-04, CAP-05 | Could Have; not in the first release (2026-12-21). Which controls is still open (CAP-06-OQ-01) |

## Map

| Folder | Holds |
|--------|-------|
| [`WORKFLOW.md`](WORKFLOW.md) | The layers, the work item types and stages, and approvals |
| [`process/`](process/requirements-gathering.md) | How specs, plans and review rounds are written |
| [`specs/`](specs/00-specification-overview.md) | What the system does: the overview, one file per capability, cross-cutting concerns |
| [`principles/`](principles/README.md) | How we build anything here, one file per domain |
| [`plans/`](plans/) | How to build each piece, and how far along it is |
| [`dev/`](dev/) | Topic guides for working in the code |
