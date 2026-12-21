---
name: review-loop
description: Runs rounds of independent review over a spec and its plan, each by a brand-new reviewer agent, verifying findings and asking the product owner only what they must decide, until the rounds converge. Use when a flow item is at stage "review", or before building a plan phase that was marked for a pre-build review.
---

# The Review Loop

Phase 7 of [`docs/process/requirements-gathering.md`](../../../docs/process/requirements-gathering.md).
Read "Phase 7: Independent Review Loop" in full: each round, the reviewer prompt (copy it, fill the
braces, keep every other line), and convergence detection.

An agent that helped write the spec reads what it meant to write. A fresh one reads what is actually
on the page and in the code, so it trips over the gaps the first one filled in from memory.

## Each round

1. **Start a new `reviewer` agent** (the Agent tool with `subagent_type: "reviewer"`) with the filled
   prompt. Never a fork, never the previous round's agent, never yourself: none of those is
   independent. Give it the work and no verdict.
2. **Wait for the report.** Don't guess at one you haven't received.
3. **Verify the serious findings yourself** against the code and the specs. Drop what doesn't hold
   up and say what you dropped.
4. **Sort** every finding: Critical, Major, Needs the stakeholder, Minor, Dropped. Then mark each
   meaningful one structural or local.
5. **Relay** the round in plain language: the counts for every round so far, which findings are
   structural, and your recommendation to continue or stop.
6. **Ask** the "Needs the stakeholder" questions one at a time with `AskUserQuestion`, 2–4 options,
   recommended first. Ask follow-ups before moving on.
7. **Apply everything** in the spec worktree: answers and verified fixes into the specs (rules,
   criteria, decisions, traceability), the overview (version bump, a changelog row naming the round),
   and the plan (its Spec corrections section and the affected phases). Search the changed files for
   phrases the change made stale.
8. **Log the round** in the plan's status header and on the item:
   `tools/flow.sh log <slug> "round 3: 0 critical, 2 major, 1 stakeholder, 4 minor, 2 dropped"`.
9. **Republish the plan view** (`docs/dev/plan-view.md`) and include its link when you relay the
   next round or ask to commit.

A finding that is a live bug in production right now is its own small change: say so, and with the
stakeholder's yes open a `bug` item for it and ship it ahead of the plan.

## When to stop

Stop when the round found nothing the build wouldn't have found anyway: zero meaningful findings
with every area covered, only local findings, only echoes of earlier rounds, or the stakeholder says
stop. A big plan never gets a round with zero findings, so a short list isn't the test. Recommend;
the stakeholder decides.

## Done when

1. The final round log is in the plan's status header. Each phase that hasn't started gets a line at
   its top: "Before building, run one clean-context review of this phase against the code as it
   stands then."
2. Ask: "The spec and plan for <name> converged after N rounds. Commit and land them? (docs only,
   nothing deploys)". Commit (`docs: CAP-NN <name> spec, plan and review`) and run
   `./tools/worktree.sh land` only on a yes.
3. Move on:

```bash
tools/flow.sh set <slug> worktree=
tools/flow.sh advance <slug> --next "Pre-build review of phase 1, then build it"
```

Then load `build-phase` and keep going.
