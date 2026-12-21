---
name: interview
description: Interviews the product owner to write or change a capability spec, checking every answer against the existing specs for gaps, ambiguities and contradictions. Use when a flow item is at stage "interview" - any new feature or change to what the system does starts here, before any plan or code.
---

# The Interview (Layer 1: the spec)

Phases 2–5 of [`docs/process/requirements-gathering.md`](../../../docs/process/requirements-gathering.md).
Read its Capability Files format, Phase 2 (including "Enhancing an Existing Capability"), Phases 3–5,
Output Quality Standards and the Iteration Protocol before asking anything. Also read
`docs/specs/00-specification-overview.md` and `docs/principles/product.md`.

## Set up

```bash
tools/flow.sh show <slug>                  # what's already known
./tools/worktree.sh new <slug>-spec        # if the item has no worktree yet; docs only, no stack
tools/flow.sh set <slug> worktree=<absolute path>
```

Every Bash call starts with `cd <worktree> &&`.

- **A new capability:** take the next CAP number from the overview. Create the file by copying
  `docs/specs/templates/capability-spec-template.md` to `docs/specs/NN-cap-<name>.md`. Never start
  from a blank file or another spec.
- **An enhancement:** find every spec it touches and do the impact analysis first: list each rule,
  criterion and decision the change affects, and show the stakeholder that scope before the first
  question.

## Ask

- One question at a time with `AskUserQuestion`: 2–4 concrete options, the recommended one first,
  plus "Other". Scope-changing questions first.
- After each answer, check it against the spec and the other specs for three things: **questions**
  the spec doesn't answer yet, **ambiguities** (vague words like "fast", undefined scope like "all
  users", "if applicable"), and **contradictions** with another capability or an earlier answer.
  Each one becomes the next question, or a fix you show.
- An answer can raise a new question. Re-rank your list after every answer.
- "I don't know" is a fine answer: mark `[NOT YET SPECIFIED: ...]`, or help the stakeholder work it
  out by laying out what each option would mean. Never invent the answer.
- **The spec stays technology-agnostic.** No frameworks, tables, endpoints or protocols. A how-we-build
  decision goes in a principle; a how-to-build-this one goes in the plan.
- **A requirement that a principle forbids** goes back to the stakeholder as a question, naming the
  principle ID.
- Every rule is IF/THEN/MUST precise enough to test. Run the exception checklist every time:
  daylight saving, Feb 29, rounding, an outside service down, another organization's data.
- Key Decisions record the options turned down, so a later session doesn't re-argue them.

Write the spec as you go and log on the item every few answers
(`tools/flow.sh log <slug> "settled BR-04: ..."`), so a restart loses nothing.

## The stakeholder's answers are the sign-off

The stakeholder won't read the finished spec end to end. Their answers are the confirmation, so the
questions have to be good. At the end, give a short summary of what the spec now says and the
decisions made, not the whole file.

## Done when

The spec meets the readiness bar in Phase 4 (every checklist item, no `[NOT YET SPECIFIED]` or
`[AMBIGUITY]` left, every rule and flow traced to an acceptance criterion), and the overview is
updated (capability row, dependencies, information model, interaction map, glossary, version and
changelog row).

```bash
tools/flow.sh advance <slug> --next "Write the implementation plan"
```

Then load `write-plan` and keep going. Commits come at the end of the review loop.
