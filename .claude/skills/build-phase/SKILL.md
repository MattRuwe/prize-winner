---
name: build-phase
description: Builds one plan phase, or one bug fix, in its own git worktree and Aspire stack - code that cites the spec, tests written from the spec, verified and read before asking to commit. Use when a flow item is at stage "build".
---

# Build (Layers 3 and 4: code and tests)

Read `docs/principles/software-architecture.md`, `data-architecture.md` and `testing.md`, the guides
`docs/dev/unit-tests.md` and `docs/dev/e2e-tests.md`, and `docs/dev/agent-orchestration.md` before
you orchestrate.

## 1. Before any code

```bash
tools/flow.sh show <slug>          # the plan, the phase (n/m) and what's next
```

- Read the phase in the plan, and the spec rules and criteria it cites.
- If the phase says "Before building, run one clean-context review", run one round of the
  `review-loop` skill over this phase against today's code first, and apply what it finds.
- A bug item builds the fix the `fix-bug` triage settled; it has no phases.

## 2. A worktree and a stack of its own

```bash
./tools/worktree.sh new <slug>-p<n> --start     # bug or change: <slug>
tools/flow.sh set <slug> worktree=<absolute path it printed>
```

Never edit the primary checkout. Never run tests against the primary's slot-0 stack. Never use the
Agent tool's `isolation: "worktree"`. Every Bash call starts with `cd <worktree> &&`.

## 3. Build it

For a multi-file phase, you orchestrate and a `builder` agent writes the code, with a brief that
follows "The Brief" in `docs/dev/agent-orchestration.md`. A one-file fix you can do yourself.

- **Code cites the spec**: a comment names the rule or calculation it implements (`// CAP-04-BR-07`).
- **Tests come from the spec, not the code.** Unit tests are named for the acceptance criterion they
  prove, and their expected values come from the spec or hand arithmetic, never from running the
  code. Assert the exact value.
- **Prove a new test can fail**: put the old code back (or break the new code), watch it go red,
  restore.
- Anything that depends on real SQL Server (unique keys, cascades, query translation, a migration)
  gets an integration test class, run by name.
- Every user-facing surface gets E2E tests: the screen reaches the service, the value persists
  after a reload, the empty and refused states render.
- A new rule the agent might skip under pressure becomes a guard test.
- **While building, run only the tests for what changed** (PR-TEST-15):
  `./tools/worktree.sh verify --unit "ClassName~<TheTests>|ClassName~<OtherTests>"`, and an
  integration class only when you changed what it covers. No full unit run and no E2E yet: write
  the E2E tests, and leave running them for step 4.
- Tick the plan's checklist as items finish, and set the phase's status to In progress. A builder
  ticks the items it finished in the worktree's copy of the plan; check each tick against the diff.
- **Republish the plan view** each time items are ticked: at least after each builder report, and
  always before asking to commit (`docs/dev/plan-view.md`). The stakeholder follows the build there.

If the work hits a case the spec missed or a rule too vague to test, stop and send it back:
`tools/flow.sh back <slug> interview --reason "..."` (or fix the spec directly if no decision is
needed, and say so).

## 4. Check it yourself

A builder's report is a claim. Read the whole `git diff`, then make **the final run**, once. It
runs cheapest first and stops at the first failure: the build, every unit test (the gate), the
phase's integration classes, then its E2E classes last.

```bash
./tools/worktree.sh verify --integration "ClassName~<TheSqlTests>" --e2e "ClassName~<TheE2ETests>"
```

Leave out `--integration` or `--e2e` when the phase has none. If the run may take more than ten
minutes, launch it detached and watch the log: the agent's shell kills jobs after ten minutes.

**When it fails**, fix it (or send it back to the builder) and rerun only what failed, plus the unit
tests for any code the fix touched. Don't repeat the whole run:

```bash
./tools/worktree.sh verify --unit "ClassName~<TheTests>"                           # a unit failure
./tools/worktree.sh verify --unit "ClassName~<TheTests>" --e2e "ClassName~<TheE2ETests>"   # an E2E failure the fix touched code for
./tools/worktree.sh verify --no-unit --e2e "ClassName~<TheE2ETests>"               # an E2E failure fixed in markup or the test
```

If the fix reached shared code (a base class, the DbContext, a fixture), run the gate again
(`./tools/worktree.sh verify`). `land` reruns the whole unit gate after its rebase whenever the
rebase brought in new commits; if nothing changed, the final run's pass stands.

If the phase adds a migration that touches existing rows, prove it on a copy of production before
ship: `./tools/backup-prod.sh` in this worktree, then start the stack on it with `--skip-seed`
(`docs/dev/deploy-and-migrations.md`). Also check a fresh seed. Note the result on the item.

## 5. Write the lesson down now

Anything this phase taught that the next session needs (a trap, an error message, a rule) goes in
this same commit. The `record-lesson` skill says where.

## Done when

The final run passed (or its failures were fixed and rerun), the diff is read, and the plan and
spec status are current in the diff. Ask in a line or two:

> Phase 2 of CAP-04 is built and verified (812 unit, 9 E2E, 3 integration pass). Plan view: <link>.
> Commit it?

Commit only on a yes, one commit for the phase: code, tests, migration, spec and plan updates
together (`feat: CAP-04 Phase 2, <plain summary>`; a bug is `fix: <what users saw, now fixed>`).

```bash
tools/flow.sh advance <slug> --next "Land phase <n>"
```

Then load `land-and-ship`.
