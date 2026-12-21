# How Work Flows

Every piece of work in this project moves through the same layers, with the spec at the bottom and
everything else standing on it. The person driving the project doesn't need to know the steps or
name them. They say what they want, and the agent works out where that request sits, picks up from
there, and says in one line what comes next.

```
 6  Operations       bugs in the logs come back as spec changes
 5  Deployment       migrations proven on production data; the running revision checked
 4  Tests            written from the spec, not the code
 3  Implementation   cites the plan and the spec
 2  Plan             the spec run through the principles
 1  Spec             what the system does, and why
    Principles       how we build anything here (feeds every layer)
```

**Forward one layer at a time.** A spec change gets a plan before it gets code, and code gets tests
before it ships. **Back from any layer.** A question the spec doesn't answer, a case the spec
missed, a rule too vague to test, real data that breaks an assumption, or a bug in production sends
the work back to the spec, and it climbs again from there. Going back to the interview is only
needed when the answer is a decision only the product owner can make.

## Work Items

The agent tracks each piece of work as an item in `tools/flow.sh`. An item has a type, a stage, and
the stage's skill. Every session is shown the open items when it starts, so the work survives
restarts, compaction and new sessions without a handoff prompt.

| Type | Use it for | Stages |
|------|-----------|--------|
| `project` | Setting up a new project from the template | setup → discovery → done |
| `feature` | A new capability | interview → plan → review → build → land → ship → verify → done |
| `enhancement` | A change to what an existing capability does | same as feature |
| `bug` | The system does something the spec says it shouldn't, or the spec never covered | triage → build → land → ship → verify → record → done |
| `change` | Work that doesn't change behavior: refactors, upgrades, tooling, docs, the static words and pictures on a page (PR-PROD-13) | build → land → ship → verify → done |

A plan's phases each ship on their own, so a feature loops `build → land → ship → verify` once per
phase. `flow.sh advance` handles the loop from the item's `phase` field (`2/5`).

**Picking the type.** If the request would change what a user sees, or what a rule says, it is a
feature or an enhancement, even when it sounds small. A `change` never changes behavior. When it's
unclear whether something is a bug or an enhancement, check the spec: if the spec says what should
happen and the code doesn't do it, it's a bug; if the spec is silent or says something else, it's an
enhancement, and the bug-fix skill's spec check will say so.

## The Stages

| Stage | Skill | Done when | Waits on |
|-------|-------|-----------|----------|
| setup | `project-setup` | The project is named, optional parts chosen, `tools/init.sh` run, the build passes, the stakeholder approved the first commit | Stakeholder |
| discovery | `discovery` | The overview lists the capabilities, personas, scope exclusions and priorities; the stakeholder picked what to build first | Stakeholder |
| interview | `interview` | The capability spec meets the readiness bar in [`process/requirements-gathering.md`](process/requirements-gathering.md) (Phases 1–5) | Stakeholder |
| plan | `write-plan` | `docs/plans/<name>-implementation.md` exists in the plan format, citing rule IDs, principle IDs, and real files and lines (Phase 6) | Agent |
| review | `review-loop` | Fresh-agent rounds over the spec and plan have converged (Phase 7); spec and plan are committed and landed | Agent, then stakeholder |
| triage | `fix-bug` | The bug is reproduced, the spec is checked, and it is clear whether the code or the spec is wrong | Agent |
| build | `build-phase` | One phase (or the fix) is built in its own worktree with its tests, the final test run passes (targeted tests while building, E2E last), the diff is read, and the stakeholder approved the commit | Agent, then stakeholder |
| land | `land-and-ship` | `worktree.sh land` merged it into local `main` | Stakeholder approval |
| ship | `land-and-ship` | `worktree.sh ship` pushed `main`, with the unpushed list read and approved | Stakeholder approval |
| verify | `land-and-ship` | The new revision is running the commit, and the change is proven in production; the plan's phase table says so | Agent |
| record | `record-lesson` | The fix is written down where the next session will see it: spec changelog, principle, guide, guard test or script | Agent |

## Approvals

The agent never commits, lands or ships without asking, and a yes for one doesn't carry over to the
next. Every other step it takes on its own, and it keeps going until a stage is waiting on the
stakeholder. See `docs/principles/ai-agent-agreements.md`.

## Where the Record Lives

| What | Where |
|------|-------|
| What the system does | `docs/specs/` (one file per capability, plus the overview and its changelog) |
| How we build anything | `docs/principles/` |
| How to build this piece, and how far along it is | `docs/plans/<name>-implementation.md` (the phase table is the tracker) |
| The same, for the stakeholder to follow | The item's plan view: a published page generated from the plan, its link on the item (`docs/dev/plan-view.md`) |
| Which step each piece of work is on | `tools/flow.sh` (local state in `.git/flow/`, shown at every session start) |
| What to work on next | `docs/INDEX.md` and the overview's Capabilities Overview table |
