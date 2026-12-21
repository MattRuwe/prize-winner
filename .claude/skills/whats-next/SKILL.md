---
name: whats-next
description: Answers "what should we work on next?" and "where are we?" - reads the open work items, the work queue and the capability dependencies, and recommends the next step or capability. Use when the stakeholder asks what's next, what's in progress, or where things stand, and when a work item finishes.
---

# What's Next

## Where are we?

`tools/flow.sh status` lists the open items with their stage and next step. Answer in a few lines:
each item, its stage in plain words ("CAP-04 is in its second review round"), and what it is waiting
on, with its plan view link when it has one. If anything is waiting on the stakeholder, lead with
that.

## What should we build next?

1. Unfinished work comes first. Recommend finishing an open item before starting a new one, unless
   something new is more urgent (a live bug always is).
2. Read both `docs/INDEX.md` ("What to Work On Next") and the Capabilities Overview table and
   dependency graph in `docs/specs/00-specification-overview.md`.
3. Recommend the highest-priority capability that isn't started and whose dependencies are all
   implemented. Give its ID, name, spec link, dependency status, and a one-line summary.
4. Ask the stakeholder to confirm or pick another (`AskUserQuestion`, the recommendation first).
5. Open the item and start:

```bash
tools/flow.sh new <slug> --type feature --title "CAP-NN <name>" --cap CAP-NN --next "Start the interview"
```

Then load the `interview` skill. If the capability already has a complete spec and plan, start at
the right stage instead (`--stage build`, with `phase` set).
