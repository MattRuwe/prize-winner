# Delivery and Change Management (DEL)

Owner: the product owner

How a change moves from a worktree to production: branches, landing, shipping, migrations, rollout
and rollback. The commands are in [`../WORKFLOW.md`](../WORKFLOW.md) and
[`../dev/local-dev.md`](../dev/local-dev.md); the deploy checks are in
[`../dev/deploy-and-migrations.md`](../dev/deploy-and-migrations.md). Who must approve each step is
in [ai-agent-agreements.md](ai-agent-agreements.md).

```bash
./tools/worktree.sh new <name>     # branch + worktree off main, with its own stack slot
cd ../<repo>-<name>
./tools/worktree.sh up             # start this worktree's stack
./tools/worktree.sh verify         # build + unit tests: the gate
./tools/worktree.sh land           # rebase, verify again, fast-forward local main, clean up
./tools/worktree.sh ship           # push main to origin: THIS DEPLOYS
```

---

### PR-DEL-01: Every change gets its own branch, worktree and stack

**Principle.** Work happens in a worktree made by `./tools/worktree.sh new`, never in the primary
checkout. The primary stays on `main`, clean.

**Why.** Several agents work the repo at once. In one shared checkout they'd edit the same files and
share one database that every E2E test wipes. The primary is also the only place `land` can
fast-forward into.

**Applied here.** An agent that started editing the primary runs
`./tools/worktree.sh new <name> --adopt`, which moves the edits to a new worktree and stashes the
primary clean; nothing is lost. Scratch files and screenshots go in the session scratchpad.

**Discharges.** None.

---

### PR-DEL-02: Landing is not shipping

**Principle.** `land` rebases the branch onto local `main`, runs build and unit tests again on top of
it, fast-forwards local `main`, and deletes the worktree, branch and containers. It pushes nothing.
`ship` is the separate, deliberate push. Never chain them in one command.

**Why.** A push to `main` is a production release. In the app this template came from, `land` once
pushed by default, and a migration went from "tests pass" to crash-looping in production in one
command; the split happened 50 minutes later. Separately, an agent ran land and ship chained: the
land hit a conflict and stopped, and the ship went ahead and tried to push another agent's finished
work, migration and all. Only the migration check stopped it.

**Applied here.** `land` rebases onto whichever of local `main` and `origin/main` contains the other,
and refuses if they've diverged, because rebasing onto `origin/main` while local `main` has unshipped
commits drops them. It checks the primary for uncommitted edits to the same files first, so it fails
in seconds instead of after a build. It skips its build and unit run when the rebased commit is
exactly the code the worktree's last full gate passed (`verify` records it), because the rebase
brought in nothing to test; any other commit gets the full run.

**Discharges.** NF-DR-01.

---

### PR-DEL-03: Only `main` is pushed

**Principle.** Feature branches never leave the machine. `main` is the only branch on origin that
changes.

**Why.** With one developer and several agents, a branch on origin is a second source of truth
nobody reviews. Everything that ships went through `land`.

**Applied here.** `worktree.sh` has no command that pushes a feature branch.

**Discharges.** None.

---

### PR-DEL-04: Read what's going out before you ship

**Principle.** Before `ship`, run `git log --oneline origin/main..main` on its own and read it.
`ship` carries every commit any agent landed since the last ship.

**Why.** `ship` prints the list too, but pushes right after, so by then it's too late to read it.

**Applied here.** The order is: land, read the unpushed list, ask about anything that isn't from this
work, then ship.

**Discharges.** None.

---

### PR-DEL-05: A migration ships only after it has run against pre-migration rows

**Principle.** A push that adds an EF migration needs `ship --migration-verified`, which means the
migration was applied to a database holding the rows from before it: a restored copy of production,
or a hand-built table carrying both sides of every rename.

**Why.** The unit suite uses an in-memory provider that ignores DDL, so an index SQL Server rejects
passes thousands of tests and fails first in production. And a fresh seed never has the rows a data
migration rewrites, so every `UPDATE` matches nothing and the migration proves only that it parses.
In the app this template came from, a filtered index with `OR` (which SQL Server doesn't allow)
passed 2,828 tests, and a key rename passed locally and hit `Msg 2601 duplicate key` in production.

**Applied here.** `./tools/backup-prod.sh` restores production into this worktree's own SQL container,
scrubbed (PR-SEC-13); then `./tools/run-dev.sh --skip-seed`. A health check of 200 means every
migration applied. Check a fresh seed too (PR-DATA-11).

**Discharges.** NF-DR-01.

---

### PR-DEL-06: A green deploy proves nothing until the new revision is serving

**Principle.** After a deploy, CI checks the newest revision (by creation time, never list order) is
provisioned, running, has at least one replica and zero restarts, carries this commit's image tag,
and takes the traffic. Then a smoke test asks the live site which commit it's running, and fails
unless it's this one.

**Why.** Azure accepts an update and keeps serving the old revision when the new one crash-loops.
In the app this template came from, a deploy was green the whole time the new revision was failing:
the workflow read the first revision in a list, which was the healthy old one. Traffic weight reads
100 for a revision with zero replicas, and a crash-looping revision can read "Running" at any given
moment; climbing restarts give it away.

**Applied here.** `tools/verify-revision.sh` in the deploy workflow. `/health/version` returns the
commit from a file baked into the image in the Dockerfile's final stage, never an environment
variable, because Container Apps sets environment variables per revision and would report the new
commit while the old image runs. An image built without the commit reports `unknown`, which fails.

**Discharges.** NF-DR-01, NF-DR-02.

---

### PR-DEL-07: Each phase of a plan ships on its own and leaves production working

**Principle.** A plan is cut into phases that can each be released alone, with production working
after each. The plan's phase table says, for each, whether users see a change.

**Why.** A phase that only works once the next one lands blocks every release behind it, and a
problem found in production can't be rolled back to a working state.

**Applied here.** Foundations can ship dark: the tables and services exist and nothing reaches them
yet. The phase table's status column gets the commit hash and "verified in production" as phases
ship.

**Discharges.** NF-DR-01.

---

### PR-DEL-08: A live bug ships ahead of any plan

**Principle.** A bug found already live in production is its own small change: its own worktree, a
test that fails and then passes, land, ship, and a check in production. It isn't folded into the
phase that would fix it.

**Why.** That phase can be weeks away, and the bug is reaching real people today. In the app this
template came from, the first review of a messaging plan found that a customer who had replied STOP
still got payment texts; it shipped that day as its own fix.

**Applied here.** Record it in the plan as F1, F2 and so on, with the commit hash, and rebase the plan
branch onto `main` afterward.

**Discharges.** None.

---

### PR-DEL-09: One commit per feature

**Principle.** A feature's code, tests, review fixes, migrations, and spec and doc updates go in one
commit, so it lands, ships and reverts as one thing. Split only when a piece could really ship on its
own or belongs to another area.

**Why.** A spec change in one commit and the code in another can be shipped apart. With one owner and
no separate reviewers, split commits are overhead.

**Applied here.** Don't ask "one commit or several?" as a routine question.

**Discharges.** None.

---

### PR-DEL-10: Every project is in the solution and the CI filter

**Principle.** A new project is added to `TemplateApp.slnx` and to `TemplateApp.CI.slnf`, unless it's
mobile-only.

**Why.** CI builds the filter. A project missing from it still builds locally and is silently dropped
from CI: not compiled, tests not run, nothing reported. The mobile project is left out because
GitHub's runners have no MAUI workload and the deploy has no use for the app.

**Applied here.** Worth a guard test (to add; PR-TEST-13): every `.csproj` under `src/` and `tests/` is
in the filter, except the mobile project.

**Discharges.** None.

---

### PR-DEL-11: A known-vulnerable package blocks the deploy

**Principle.** CI fails on any High or Critical advisory anywhere in the CI filter, including
projects that never ship. The fix is to pin the patched version as a direct reference.

**Why.** It queries the live advisory database, so a commit that passed yesterday can fail today with
no change, often on the second Tuesday of the month. A push that looks merged then never reaches
production; check this step first when a deploy didn't happen.

**Applied here.** `dotnet list TemplateApp.CI.slnf package --vulnerable --include-transitive`; find
the chain with `dotnet nuget why <project> <package>`.

**Discharges.** None.

---

### PR-DEL-12: Prefer shipping dark by absence over flags; a flag has an end date

**Principle.** New behavior ships dark by having no entry point yet, or no data (PR-PROD-08). A
feature flag is used only when behavior must change for everyone at a chosen moment, and the plan
names when it comes out.

**Why.** A flag is a second code path, and a flag nobody removes becomes a permanent fork that no test
covers both sides of.

**Applied here.** Flags are configuration values read through options, not database toggles,
unless a customer must control them.

**Discharges.** None.

---

### PR-DEL-13: The plan is the tracker

**Principle.** The plan file in `docs/plans/` holds the phase table, the checklists and the status,
and is updated in the same change as the work.

**Why.** The job has to survive a compaction, a restart, or a different agent picking it up. The
conversation doesn't.

**Applied here.** Tick checklist items as they're done; put the commit hash and the production check
in the status column.

**Discharges.** None.

---

### PR-DEL-14: Production steps done by hand are written into the plan's rollout

**Principle.** Any step the deploy doesn't do (a new setting, a queue, a secret, a vendor dashboard
change, a DNS record) is a numbered step in the plan's Cutover and Rollout section, done around the
ship, and checked after.

**Why.** The deploy swaps images; it doesn't create a queue or set an app setting. A missing setting
often fails only one function while the host looks healthy.

**Applied here.** Prefer declaring the resource in `infra/` so the step isn't by hand at all
(PR-OPS-11).

**Discharges.** NF-DR-01.

---

### PR-DEL-15: Cleanup is part of the work

**Principle.** `land` and `abandon` delete the worktree, its branch and its containers. Stop a
worktree's stack before removing the worktree.

**Why.** The stop script lives inside the worktree and is the only thing that knows the container
names and holds the port slot. Remove the folder first and the containers, the AppHost and the slot
are orphaned.

**Applied here.** Recovery: `docker rm -f templateapp-<name>-sql templateapp-<name>-storage` plus a
targeted kill of that worktree's processes.

**Discharges.** None.

---

### PR-DEL-16: Rolling back is reactivating the previous revision

**Principle.** A bad release is rolled back by sending traffic to the previous revision. That works
because migrations only add (PR-DATA-09), so the old code runs against the new schema.

**Why.** A rollback that needs a down-migration under pressure is a second risky release.

**Applied here.** `az containerapp revision activate` and `ingress traffic set` on the previous
revision; then fix forward in a new worktree.

**Discharges.** NF-DR-01.
