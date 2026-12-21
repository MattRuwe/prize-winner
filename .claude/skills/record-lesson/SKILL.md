---
name: record-lesson
description: Writes a lesson down where the next agent session will find it - in the spec, a principle, CLAUDE.md, a topic guide, the common errors table, a guard test or a refusing script. Use when a flow item is at stage "record", after any incident or surprising failure, and whenever the stakeholder corrects how you work.
---

# Record the Lesson

A fix isn't done until the lesson is written where the next session will see it. Every session
starts from nothing; what isn't written down is gone.

## Where it goes

First question: is it about **what the system does**, or **how we build it**?

| Where | Read when | Put here |
|-------|-----------|----------|
| The spec, plus a changelog row | Before any feature work | What the system does. A behavior change from a bug goes here. |
| `docs/principles/<domain>.md` | Every phase, by domain | A how-we-build rule that holds across capabilities, in the five-part format |
| `CLAUDE.md` | Every session | Only rules that apply to every change. Keep it short. |
| A folder's `CLAUDE.md` | Work in that folder | Rules for one project (E2E tests, Functions, mobile) |
| `docs/dev/<topic>.md` | Work in that area | Area detail: traps, diagnosis, how-tos |
| `docs/dev/common-errors.md` | When an error appears | The literal error text → cause → where to read. Indexed by the exact text so a search lands. |
| A guard test | Every build | A rule an agent might skip under pressure. It needs a scan floor and a planted violation it must catch. |
| A script that refuses | Every land and ship | A step that must never be skipped |
| Memory | Every session, for this person only | Nothing the team needs. A rule the team follows goes in the repo. |

The more it costs when the rule is missed, the further down this table it belongs.

## The shape of a write-up

Every write-up has the same four parts:

1. **The rule**, stated plainly.
2. **The incident**, with real numbers: what happened, what it cost.
3. **Why it's hard to recognize**: what it looked like at the time (usually success).
4. **How to diagnose it** next time.

The why is what lets an agent apply the rule to a case nobody wrote down.

## When

Prefer writing it in the fix's own commit, during `build-phase`. At this stage, check it's there,
and add anything that proving the fix in production taught. A separate docs commit needs the
stakeholder's yes, like any commit.

When the stakeholder corrects how you work, the rule goes in
`docs/principles/ai-agent-agreements.md` (with the reason), so every agent and every future
session gets it.

## Done when

```bash
tools/flow.sh advance <slug> && tools/flow.sh done <slug>
```
