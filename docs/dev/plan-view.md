# The Plan View

The stakeholder shouldn't have to open the repo to see what a plan will do or how far along it is.
Every item with a plan gets a **plan view**: one page, published as a Claude Artifact, that shows the
whole plan with its checklist, the progress of each phase, what's up next, and the item's recent
history. The agent republishes it every time the plan changes and gives the stakeholder the link.

The plan file in `docs/plans/` is still the record and the tracker. The page is generated from it by
`tools/plan-view.py` and is never edited by hand: to change what the page says, change the plan (or
the flow item) and publish again. That way the page can't drift from the plan.

## What the page shows

- **The status band**: the plan's name, the item's stage and phase in plain words, the item's
  `next`, and the overall count ("22 of 49 done").
- **Checklist by phase**: each phase's `- [ ]` items done out of total, with the current phase
  marked. Checklists outside the phases (like "Before any code") get their own row.
- **Up next**: the open items in the current phase.
- **Recent activity**: the last lines of the item's history (`tools/flow.sh log`).
- **The plan itself**, all of it, with its checklists ticked. Links into the repo show as paths.

The current phase is the one the item's `phase` names (`3/7` is the `### Phase 3` heading), or the
first phase with open items.

## When to publish

| When | What changed |
|------|--------------|
| `write-plan`, as soon as the plan has its short version and phase table | First publish. Record the link, give it to the stakeholder. |
| `write-plan`, when the plan is complete | The rest of the sections. |
| `review-loop`, after each round's fixes are applied | Spec corrections, reshaped phases, the status header. |
| `build-phase`, each time checklist items are ticked | Ticks, the phase's status. At least after each builder report, and always before asking to commit. |
| `land-and-ship`, after verify | The phase table ("Done, verified in production"), the next phase. |
| Any time the work is sent back a layer, or the item's `next` changes in a way the stakeholder should see | The stage and next step. |

The rule underneath: **if the plan changed since the last publish, publish before you next talk to
the stakeholder.** When you report progress or ask for an approval, include the link.

## How

The main agent publishes. Sub-agents (`builder`) tick the checklist in the plan file in their
worktree, and the main agent republishes after reading their report. `reviewer` never touches it.

**Render** the page into the session's scratchpad (the Artifact tool only publishes files under the
working directory or the scratchpad, and worktrees sit beside the primary checkout):

```bash
tools/plan-view.py <slug> --out <scratchpad>/plan-view-<slug>.html
```

It finds the plan in the item's worktree when it has one, so uncommitted ticks show up, and in the
primary checkout otherwise. It prints the counts, ready for a one-line update.

**First publish** (the item's `plan_view` is empty): publish that file with the Artifact tool, with
`icon: "checklist"` and a one-sentence `description` ("Implementation plan for CAP-04 Invoicing:
what it builds, phase by phase, and how far along it is"). Then record the link and pass it on:

```bash
tools/flow.sh set <slug> plan_view=<the artifact URL>
```

> The plan for CAP-04 is drafted, and you can follow it here as it fills in: <link>

**Later, in the same session**: render to the same `--out` path and publish the same file path. It
keeps the URL.

**Later, in a new session** (the session-start notice shows `plan view: <url>` on the item): render,
`read` the artifact once (the Artifact tool refuses to publish to an artifact this conversation
hasn't read or published), then publish the file with `url` set to the item's `plan_view`. Never
publish a second page for the same item; if the link is lost, find it with the Artifact tool's
`list` action by the plan's name.

If the Artifact tool isn't available in the session, say so once and carry on. The plan file is the
record either way.

## Sharing

The page is private to the person who owns the Claude account. To show it to someone else, they
share it from the page's Share menu; the agent can't change who can open it.
