<!-- TEMPLATE: Implementation plan template.

  Every plan starts as a copy of this file:

      cp docs/plans/templates/implementation-plan-template.md docs/plans/{feature}-implementation.md

  What goes in each section is in docs/process/requirements-gathering.md, Phase 6. The rules that
  matter most:
    - The spec says what and why; the plan is the one place how belongs: files, migrations,
      services, test names, ordering, rollout.
    - Read the code first. Cite file:line for every claim about existing code, and check each one.
    - Every architecture call names the principles it applies (PR-AREA-NN, docs/principles/).
    - Every checklist item cites the rule, use case or acceptance criterion it serves.
    - Each phase ships on its own and leaves production working.
    - The plan is the tracker: tick items and update the phase table and status header in the
      same change as the code. The plan view (docs/dev/plan-view.md) is generated from this file,
      so republish it after every change.
    - Before the stakeholder confirms the plan, delete every TEMPLATE comment and check:
      grep -nE '\{\{|<!--' docs/plans/{feature}-implementation.md prints nothing.
-->

# Implementation Plan — {{CAP-NN Capability Name}}

> **Status: {{Specified, not started / In progress / Done}}** ({{date}}).
>
> - **Phase 1**: {{Not started / commit, date, "verified in production"}}
>
> **History:** Plan written {{YYYY-MM-DD}}. {{One line per review round: what it settled.}}
>
> **Verdict:** {{Why the review loop stopped, once it has.}}
>
> Read [CAP-{{NN}}](../specs/{{NN}}-cap-{{name}}.md) first{{, then its amendments to CAP-YY (IDs)}}.

## The short version

{{A few paragraphs anyone can read in two minutes: what changes, why, and any production fact that
makes the ordering safe or dangerous.}}

### Phases

| Phase | What it covers | Ships alone | Users see a change | Status |
|---|---|---|---|---|
| 1 | {{What, citing use cases}} | {{Yes}} | {{No}} | {{Not started}} |

### Waiting on

| Item | From | Blocks |
|---|---|---|
| {{Open question or outside step}} | {{Stakeholder / vendor}} | {{Phase N, or Nothing}} |

## Before any code

<!-- TEMPLATE: Steps outside the code: accounts, settings, vendor requests, facts to look up in
  production. Numbered, each saying what it blocks. "None." if there are none. -->

1. {{Step}} — blocks {{Phase N}}.

## Architecture calls

<!-- TEMPLATE: Implementation decisions that aren't spec decisions, each naming its principles.
  Mark the stakeholder's own calls "(decided)". -->

- **A1 {{Decision}}** ({{PR-ARCH-01, PR-DATA-03}}). {{What, where it lives, and why.}}

## Phases

### Phase 1 — {{Name}}

Before building this phase, run a single clean-context review of this phase alone against the
code as it stands then (Phase 7 reviewer prompt).

Needs: {{nothing / Phase N's X}}.

- [ ] {{Unit of work, naming files with file:line, citing CAP-NN-BR-YY}}
- [ ] Test data reset: {{new tables added to TestDataReset, or "no new tables"}}

**Unit tests** (expected values from the spec or hand arithmetic, never from running the code):
- [ ] `{{TestClass}}.AC_{{NN}}_{{YY}}_{{WhatItProves}}` — AC-{{NN}}-{{YY}}

**Integration tests** (real SQL Server; for anything the in-memory provider can't check):
- [ ] `{{TestClass}}` — {{what it proves}}, or "None: {{one-sentence reason}}"

**End-to-end tests:**
- [ ] `{{TestClass}}.AC_{{NN}}_{{YY}}_{{WhatItProves}}` — AC-{{NN}}-{{YY}}, or "None: {{one-sentence reason}}"

**Users see:** {{what changes when it ships}}. **Verify in production:** {{the query or check}}.

## Cutover and rollout

<!-- TEMPLATE: Optional. When existing behavior is replaced: the order of steps, what is done by
  hand, what is checked after each, and what must not happen in between. -->

## Risks

| Risk | Mitigation |
|---|---|
| {{What could go wrong outside the code's control}} | {{What we do about it}} |

## Spec corrections

<!-- TEMPLATE: What planning and each review round changed in the specs, by round, naming IDs. -->

### Planning ({{YYYY-MM-DD}}, overview v{{X.Y.Z}})

- {{CAP-NN-BR-YY added: ...}}

## Code map

| Area | Files |
|---|---|
| {{Area}} | `{{path}}:{{line}}` |

## External references

- {{Vendor documentation the design depends on}} (checked {{YYYY-MM-DD}})
