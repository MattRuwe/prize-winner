# Claude Instructions — Pick-a-Name

This file holds the rules that apply to every change. Everything else is read on demand: the
principles in `docs/principles/`, the topic guides in `docs/dev/`, the skills in `.claude/skills/`,
and the `CLAUDE.md` files inside some project folders, which load on their own when you work there.

> **The specs are the source of truth for what the system does.** Spec first, plan second, code
> third. Code and specs are not allowed to drift apart silently.

---

## The Flow

The stakeholder (the product owner) should never have to know the process or name a step. They say
what they want; you work out where it sits in the flow and carry it forward. Every session starts
with a **Flow** notice from `tools/flow.sh` listing the open work items, each with its stage and the
skill for that stage. [`docs/WORKFLOW.md`](docs/WORKFLOW.md) explains the layers and stages.

**On every request:**

1. **Match it to an open item.** If it continues one, load that stage's skill and pick up where the
   item's `next` says.
2. **Or classify it as new work** and create an item (`tools/flow.sh new <slug> --type <type> --title "..."`):

   | It is a | When | Starts at |
   |---------|------|-----------|
   | `feature` | a new capability | interview |
   | `enhancement` | a change to what an existing capability does, however small | interview |
   | `bug` | something broken, an error, a reference ID, production misbehaving | triage |
   | `change` | no behavior change: refactor, upgrade, tooling, docs, or only the static words and pictures on a page (PR-PROD-13, PR-TEST-17: not in the spec, not tested) | build |

   A question, an explanation or a lookup isn't work; just answer it.
3. **Say where the work is in one line**, then do it: "This is a change to how invoices are
   numbered, so it starts with a few questions to update the spec." No process lecture.
4. **Keep going until the stage waits on the stakeholder** (an answer or an approval). Don't stop to
   ask whether to continue.
5. **Move the item** when a stage's exit criteria are met (`tools/flow.sh advance <slug>`), and send
   it back a layer when the work turns up something the layer below doesn't answer
   (`tools/flow.sh back <slug> <stage> --reason "..."`). Log decisions as you go
   (`tools/flow.sh log`), so a restart or compaction loses nothing.

**Every plan has a plan view**: a page published as an Artifact, generated from the plan and the
item by `tools/plan-view.py`, that shows the stakeholder what the plan does and how far its
checklist has got. Publish it as soon as the plan has a shape, record the link on the item
(`plan_view`), and republish every time the plan changes, ticks included. Include the link when you
report progress or ask for an approval. Steps in [`docs/dev/plan-view.md`](docs/dev/plan-view.md).

| Stage | Skill | | Stage | Skill |
|-------|-------|-|-------|-------|
| setup | `project-setup` | | triage | `fix-bug` |
| discovery | `discovery` | | build | `build-phase` |
| interview | `interview` | | land, ship, verify | `land-and-ship` |
| plan | `write-plan` | | record | `record-lesson` |
| review | `review-loop` | | "what's next?" | `whats-next` |

**Never skip a layer going forward.** A request to "just add a field" to a screen is an enhancement:
the spec changes first, then the plan, then the code. The interview can be short; it can't be
skipped. Going back is always allowed, and asking the stakeholder is only needed when the answer is
theirs to decide.

---

## Approvals

**Ask before every commit, every land and every ship. A yes covers that one step only**, unless the
stakeholder gave standing permission in so many words. "Fix X" authorizes the work, not the commit.
A push to `main` deploys production. Keep each ask to a line or two with what's needed to decide:

> Phase 2 is built and verified. Commit it?

Read `git log --oneline origin/main..main` before asking to ship, and name any commits that aren't
from this work. Never chain `ship` after `land` in one command. The rest of the working agreements
are in [`docs/principles/ai-agent-agreements.md`](docs/principles/ai-agent-agreements.md); read it
before committing, landing or shipping.

**Before refusing something because of a rule, quote the rule's exact text.** A rule remembered
loosely can stop work it was never about. If a rule looks obsolete, say so.

---

## How Changes Get Made

**Every change is made on its own branch, in its own git worktree, against its own Aspire stack.**
Several agents can work this repo at once, and the primary checkout and its stack (with its live
sessions) are the two things they would otherwise fight over.

```bash
./tools/worktree.sh new <name> --start   # branch + worktree off main, with its own stack
./tools/worktree.sh verify --unit "ClassName~SomeTests"   # while building: only what you changed
./tools/worktree.sh verify --e2e "ClassName~SomeTests"
                                         # the final run: build, all unit tests (the gate), E2E last
./tools/worktree.sh land                 # rebase, re-verify if main moved, fast-forward local main, clean up
./tools/worktree.sh ship                 # push main: THIS DEPLOYS
```

1. **Never edit the primary checkout.** It stays on `main` and clean. If you started editing it,
   `./tools/worktree.sh new <name> --adopt` moves the work out and stashes the primary clean.
   Scratch files go in the session scratchpad. (Setting up a new project is the one exception.)
2. **A worktree's stack belongs to that worktree.** Never run E2E against the primary's slot-0
   stack: every test resets its live sessions.
3. **Only `main` is ever pushed.** Feature branches stay local.
4. **Run targeted tests while building; run the full set once, at the end, with E2E last.** While
   iterating, run only the unit test classes for what you changed (`verify --unit`). No full unit
   run and no E2E until the final run. The final run is build + every unit test (the gate), then
   the change's E2E classes. A change with a user-facing surface adds its E2E class. When the final
   run fails, fix it and rerun only what failed. PR-TEST-15 has the detail.
5. **Landing is not shipping.** `land` never pushes; `ship` pushes `main`, and a push to `main`
   deploys. There is no database, so there are no migrations to prove before a ship.
6. **Cleanup is part of the work.** `land` and `abandon` delete the worktree and branch and stop its stack.
7. **Long jobs run detached.** The agent's shell kills a job after ten minutes. Start long runs with
   `setsid nohup ... & disown` and watch the log file.

**Large work runs through sub-agents** (`builder`, `reviewer`, `ops` in `.claude/agents/`). The main
agent keeps the stakeholder conversation, every approval and the flow item, and checks every report
itself. Read [`docs/dev/agent-orchestration.md`](docs/dev/agent-orchestration.md) before you
orchestrate. **Never use the Agent tool's `isolation: "worktree"` here.**

---

## Where the Detail Lives

| Read | When |
|------|------|
| [`docs/principles/`](docs/principles/README.md) | Every plan and every build: the domains the work touches. How we build anything here, as `PR-AREA-NN` rules. |
| [`docs/process/requirements-gathering.md`](docs/process/requirements-gathering.md) | Any spec work. The interview, the spec format, the plan format, the review loop. |
| [`docs/specs/00-specification-overview.md`](docs/specs/00-specification-overview.md) | Capabilities, their status and dependencies, the information model, the glossary |
| [`docs/INDEX.md`](docs/INDEX.md) | What to work on next |
| [`docs/dev/common-errors.md`](docs/dev/common-errors.md) | **When you hit an error, search this first** by the literal error text |
| [`docs/dev/local-dev.md`](docs/dev/local-dev.md) | Stacks, worktrees, ports, WSL traps |
| [`docs/dev/ui-gotchas.md`](docs/dev/ui-gotchas.md) | Blazor Server and MudBlazor traps |
| [`docs/dev/unit-tests.md`](docs/dev/unit-tests.md) | Assertions, fixtures, guard tests, web host tests |
| [`docs/dev/e2e-tests.md`](docs/dev/e2e-tests.md) | Playwright against the stack, waits, the session reset |
| [`docs/dev/deploy-and-migrations.md`](docs/dev/deploy-and-migrations.md) | CI/CD, deploys, checking the revision |
| [`docs/dev/production-logs.md`](docs/dev/production-logs.md) | Which telemetry table answers which question |
| [`docs/dev/agent-orchestration.md`](docs/dev/agent-orchestration.md) | Sub-agents, briefs, checking their work |
| [`docs/dev/plan-view.md`](docs/dev/plan-view.md) | Publishing and updating the plan view, the stakeholder's live copy of a plan |

Where a lesson goes when something goes wrong is the `record-lesson` skill. A fix isn't done until
the lesson is written where the next session will see it.

---

## The Stack

All .NET 10.

| Layer | Technology |
|-------|------------|
| UI | Blazor Server with MudBlazor; pages call services directly over the circuit, no separate API layer |
| Data | None stored. Live sessions are held in the web app's memory and end when it restarts (CAP-03-DEC-09); the web app runs as exactly one replica |
| Identity | No accounts or sign-in. The browser that creates a session is its host, recognized by a random credential in an HttpOnly cookie (CAP-03) |
| Local dev | .NET Aspire: the web app (no containers), one stack per worktree |
| Hosting | Azure Container Apps from Bicep (`infra/`), deployed by GitHub Actions on push to `main` |
| Telemetry | OpenTelemetry to the Aspire dashboard locally, Application Insights in production |
| Tests | MSTest, with `WebApplicationFactory` for the web host in process; Playwright for E2E against an Aspire stack |

| Project | Holds |
|---------|-------|
| `src/PickAName.AppHost` | The Aspire app model |
| `src/PickAName.ServiceDefaults` | Telemetry, health checks, `/health/version` |
| `src/PickAName.Shared` | DTOs and constants (empty for now) |
| `src/PickAName.Core` | Domain services and the in-memory state they keep. A service lives here unless it needs the web. |
| `src/PickAName.UI` | The Blazor Server app and the services that need the web (the host cookie, circuits) |
| `tests/PickAName.Tests` | Unit tests, guard tests in `Architecture/`, in-process web host tests in `Web/` |
| `tests/PickAName.E2ETests` | Playwright E2E tests and page objects |

---

## Writing Style

Write in plain, everyday American English: chat, commit messages, code comments and docs. Direct,
understated and unfussy. Say the thing plainly and stop; don't oversell or overqualify. If something
is broken, say it's broken. Use US spelling, including in file names.

| Don't write | Write |
|-------------|-------|
| whilst, amongst | while, among |
| straight away | right away |
| have a look at | check, look at |
| in future | going forward |

Save "X, not Y" for the line that carries the point; a contrast on every line stops landing.

Commit messages: `feat: CAP-NN Phase N, <what users get>`, `fix: <what users saw, now fixed>`,
`docs: ...`, `chore: ...`. One commit per phase or fix: code, tests, and spec and plan updates
together.
