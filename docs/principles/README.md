# Engineering Principles

How we build anything in this repo, written once per discipline.

Three layers hold the decisions behind every change. Keep them apart, because each one changes for a
different reason:

| Layer | Answers | Written | Changes when | Lives in |
|-------|---------|---------|--------------|----------|
| The spec | What the system does, and why | Once per capability | The business changes | `docs/specs/` |
| The principles | How we build, and how well | Once per discipline | Our engineering judgment changes | `docs/principles/` (here) |
| The plan | How to build this one feature, in order | Once per piece of work | The work ships | `docs/plans/` |

A spec never names a framework, table, endpoint or protocol (see
[`../process/requirements-gathering.md`](../process/requirements-gathering.md), "Technology
Independence"). Those decisions are real, and when they hold across every capability, they go here.
If the specs named technologies, adopting a new testing pattern would mean editing every capability
file. With the spec alone, an agent builds the right behavior the wrong way. With principles alone,
it builds the wrong thing well.

## The Format

Every principle has an ID and the same five parts:

```markdown
### PR-AREA-NN: A one-line imperative title

**Principle.** The rule, stated so that a piece of work could break it.

**Why.** The failure it prevents. Where we paid for it, the incident, with real numbers, why it was
hard to recognize, and how to diagnose it.

**Applied here.** What it means in this codebase: the class, folder, script or guard test.

**Discharges.** The cross-cutting requirement IDs it helps meet (`NF-SEC-01`, ...), or "None".
```

- **IDs are permanent.** `PR-` + the area code below + a two-digit number. A retired principle keeps
  its heading with "Retired" and the reason. Never reuse a number. Code comments, plans and reviews
  cite these IDs.
- **The Why matters most.** The reason is what lets an agent apply the rule to a case nobody wrote
  down. A principle without a Why gets followed to the letter and broken in spirit.
- **Discharges links the two layers.** "Card data is handled only by the payment processor" is a
  requirement (`NF-SEC-*` in [`../specs/cross-cutting-concerns.md`](../specs/cross-cutting-concerns.md)).
  Capturing cards with the processor's own script is the principle that meets it. Each points at the
  other.

## The Falsifiability Test

**If you can't describe work that breaks it, it doesn't belong.** "Write good code" fails the test.
"A service opens its own database context per public operation" passes: a service that holds a
context across two operations breaks it, and a reviewer can point at the line.

A principle that fails the test is either a value (put it in the README of the domain, briefly) or a
wish (delete it).

## How the Principles Are Used

- **Every agent reads the domains that apply, in every phase.** The interview reads Product and
  Business Strategy. The plan reads all of them, and every architecture call in a plan names the
  principle IDs it applies. The builder reads the domains its phase touches. Reviewers check the work
  against them.
- **A spec that contradicts a principle goes back to the interview as a question.** The agent doesn't
  quietly pick one. Either the spec changes, or the principle has an exception the stakeholder
  approves, recorded in the plan as "(decided)" with the principle ID.
- **A principle is enforced as hard as it needs to be.** The cheapest enforcement is the text here. A
  rule an agent might skip under pressure also becomes a guard test that fails the build
  (`tests/TemplateApp.Tests/Architecture/`), or a script that refuses (`tools/worktree.sh`). Each
  principle's Applied here names its enforcement.

## Adding or Changing a Principle

1. A lesson comes in: a review finding, a production incident, a correction from the stakeholder.
   Decide whether it's about **what the system does** (a spec change, with a changelog row) or
   **how we build** (here).
2. Find the domain. If it touches two, put it in the one whose owner would decide it, and link it
   from the other.
3. Write it in the five-part format, with the next free number. Keep the incident's real numbers.
4. If it can be checked mechanically, add or extend a guard test in the same change.
5. Changing an existing principle's rule is a decision for that domain's owner. Say what changed and
   why in the commit message.

A rule only one piece of work needs goes in that plan, not here. A personal preference that isn't a
team rule goes in nobody's file.

## Domains

| Domain | Area code | File | Nested |
|--------|-----------|------|--------|
| Software architecture | ARCH | [software-architecture.md](software-architecture.md) | |
| Data architecture | DATA | [data-architecture.md](data-architecture.md) | |
| UI and UX | UI | [ui-ux.md](ui-ux.md) | Accessibility |
| Testing | TEST | [testing.md](testing.md) | |
| Infrastructure and operations | OPS | [infrastructure-operations.md](infrastructure-operations.md) | Performance |
| Product | PROD | [product.md](product.md) | |
| Business strategy | BIZ | [business-strategy.md](business-strategy.md) | |
| Security | SEC | [security.md](security.md) | Privacy |
| Integration and interoperability | INT | [integration.md](integration.md) | |
| Delivery and change management | DEL | [delivery-change.md](delivery-change.md) | |
| AI and agent working agreements | AI | [ai-agent-agreements.md](ai-agent-agreements.md) | |

Past about a dozen domains nobody keeps the map in their head, so add a nested area to an existing
domain before adding a twelfth.

The detail behind many principles, with code examples and the traps around them, is in the topic
guides under [`../dev/`](../dev/). A principle states the rule; its guide shows how.
