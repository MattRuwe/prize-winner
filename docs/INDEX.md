# Pick-a-Name: Project Documentation

Status lives in one place, the Capabilities Overview table in
[`specs/00-specification-overview.md`](specs/00-specification-overview.md). This file holds the work
queue and a map of the docs. Which step each piece of work is on is in `tools/flow.sh status`.

## What to Work On Next

Product discovery fills this list, ranked. The next capability to build is the highest-priority one
whose dependencies are all implemented.

| Priority | ID | Capability | Dependencies | Notes |
|----------|----|-----------|--------------|-------|
| 1 | CAP-07 | Nine more looks, three of them seasonal | CAP-07 (four looks live) | Being built: [plans/more-looks-implementation.md](plans/more-looks-implementation.md) |
| 2 | — | Check the app at a live event in 2027 | CAP-03 to CAP-07 (implemented) | The two open boxes of the cutover readiness checklist in [plans/enter-and-draw-implementation.md](plans/enter-and-draw-implementation.md): the full phone rehearsal, and a deploy during a live test session (never during the event itself) |

## Map

| Folder | Holds |
|--------|-------|
| [`WORKFLOW.md`](WORKFLOW.md) | The layers, the work item types and stages, and approvals |
| [`process/`](process/requirements-gathering.md) | How specs, plans and review rounds are written |
| [`specs/`](specs/00-specification-overview.md) | What the system does: the overview, one file per capability, cross-cutting concerns |
| [`principles/`](principles/README.md) | How we build anything here, one file per domain |
| [`plans/`](plans/) | How to build each piece, and how far along it is |
| [`dev/`](dev/) | Topic guides for working in the code |
