---
name: write-plan
description: Writes the implementation plan for a specified capability - the spec run through the engineering principles, with phases that each ship alone and checklists citing rule IDs, principle IDs, files and tests. Use when a flow item is at stage "plan".
---

# The Plan (Layer 2)

Phase 6 of [`docs/process/requirements-gathering.md`](../../../docs/process/requirements-gathering.md).
The plan is where the spec turns into engineering, and it is also the tracker.

## Read first

1. The spec(s) for the item, all of them, and the overview's dependency graph and information model.
2. `docs/principles/README.md`, then every domain the work touches. Software architecture, data,
   testing, security and delivery almost always apply.
3. The code the work will touch. A plan that names the wrong file or a behavior the code doesn't
   have is worse than no plan. Cite `file:line` for every claim about existing code, and check each
   one.
4. `docs/plans/templates/implementation-plan-template.md` and the worked example
   `docs/plans/foundation-implementation.md`.

Work in the item's spec worktree (`tools/flow.sh show <slug>`).

## Write it

Copy the template to `docs/plans/<name>-implementation.md` and fill every section in order:

- **Phase table**: what each phase covers, whether it ships alone, whether users see it, status.
  Every phase leaves production working. A migration that rewrites data gets its own early phase.
- **Architecture calls**: each one names the principle IDs it applies (`PR-DATA-03`). A spec
  requirement a principle forbids is a question for the stakeholder, not a silent exception.
- **Per phase**: a `- [ ]` checklist naming files and `file:line`, migrations, permissions, test
  data reset coverage, help text; unit tests named by acceptance criterion (`AC-NN-MM`); integration
  test classes for anything that depends on real SQL Server; E2E tests for every user-facing surface
  or a one-sentence reason there are none; what to verify in production.
- **Code map** and **risks**.

## Publish the plan view as you go

As soon as the plan has its short version and phase table, record the plan on the item, render the
plan view and publish it (`docs/dev/plan-view.md`), so the stakeholder can watch the plan fill in:

```bash
tools/flow.sh set <slug> plan=docs/plans/<name>-implementation.md
tools/plan-view.py <slug> --out <scratchpad>/plan-view-<slug>.html
# publish with the Artifact tool, then:
tools/flow.sh set <slug> plan_view=<the artifact URL>
```

Give the link in one line. Republish when the plan is complete.

If writing the plan turns up a question the spec doesn't answer, that is the most common reason to
go back a layer. If it needs the stakeholder, ask it now (one question, options) and put the answer
in the spec; if not, fix the spec and say so.

## Done when

The plan is complete in the template's format, every claim about the code was checked, and the plan
view shows the finished plan.

```bash
tools/flow.sh set <slug> plan=docs/plans/<name>-implementation.md phase=1/<number of phases>
tools/flow.sh advance <slug> --next "Review round 1"
```

Then load `review-loop` and keep going.
