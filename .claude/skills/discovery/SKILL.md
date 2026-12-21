---
name: discovery
description: Product discovery for a new project - interviews the product owner to find the capabilities, personas, scope exclusions and priorities, and fills in the specification overview. Use when the flow item is at stage "discovery", or the stakeholder wants to rethink the product's overall scope.
---

# Product Discovery

Phase 1 of [`docs/process/requirements-gathering.md`](../../../docs/process/requirements-gathering.md),
for the whole product. Read that file's Agent Role Definition, Output Specification Format (the
overview section) and Phase 1 in full before the first question. It is long; read it in pieces.

## Where to work

Spec files are edited in a worktree, never in the primary checkout:

```bash
./tools/worktree.sh new discovery          # docs only; no stack needed
tools/flow.sh set project-setup worktree=<absolute path it printed>
```

Every Bash call starts with `cd <worktree> &&`, and file tools get absolute paths.

## What already exists

The template ships the foundation's own specs: CAP-01 (sign-in) and CAP-02 (permissions), plus
CAP-03 (tenant isolation) if multitenancy was picked. They are implemented. Fit the product's
capabilities around them; renumber nothing.

## The interview

- One question at a time with `AskUserQuestion`, 2–4 options, the recommended one first, plus
  "Other". In discovery, prefer open questions with example prompts so you don't anchor the answer.
- Scope-changing questions first, then the ones that unblock others, then detail.
- Use the Phase 1 discovery techniques to suggest capabilities the stakeholder didn't mention:
  CRUD completeness, entity lifecycle, a persona's day, supporting capabilities.
- "I don't know" is a fine answer. Write `[NOT YET SPECIFIED: ...]`, never an invented answer.
- Raise a contradiction with an earlier answer right away.
- Write the overview as you go: Product Context, Personas, Scope Exclusions (with the reason and the
  date), Capabilities Overview with dependencies and priority, the dependency graph, Glossary.
- Ask the business-strategy questions too (who the customers are, what's bought vs built, which
  vendors must stay replaceable) and record the answers as principles in
  `docs/principles/business-strategy.md`.

Log progress on the item (`tools/flow.sh log project-setup "..."`) after every few answers.

## Finishing

Discovery is done when the overview's Capabilities Overview lists every capability with its
dependencies and a priority, every persona is described, and the stakeholder has nothing to add.

1. Bump the overview version and add a changelog row.
2. Put the ranked list in `docs/INDEX.md` under "What to Work On Next".
3. Ask: "Discovery is written down: N capabilities, M personas. Commit and land it? (docs only,
   nothing deploys)". Commit and `./tools/worktree.sh land` only on a yes.
4. Recommend the first capability to build: the highest priority whose dependencies are done. Ask
   the stakeholder to confirm or pick another.
5. Close setup and open the first feature:

```bash
tools/flow.sh advance project-setup && tools/flow.sh done project-setup
tools/flow.sh new <slug> --type feature --title "CAP-NN <name>" --cap CAP-NN --next "Start the interview"
```

Then load the `interview` skill and keep going.
