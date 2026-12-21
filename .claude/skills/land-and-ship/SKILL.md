---
name: land-and-ship
description: Lands a committed worktree onto local main, ships main to production, and proves the change is running in production. Use when a flow item is at stage "land", "ship" or "verify".
---

# Land, Ship, Verify (Layer 5: deployment)

Read `docs/principles/delivery-change.md` and `docs/dev/deploy-and-migrations.md`. Landing is not
shipping: `land` changes local `main`; `ship` deploys. Each needs its own yes.

## Stage: land

Ask: "Land <slug> phase <n> onto main?" On a yes, from inside the worktree:

```bash
cd <worktree> && ./tools/worktree.sh land
```

It rebases onto main, builds and runs the unit tests again on top of everything already landed
(skipped when the rebase changed nothing since the final run passed), fast-forwards local `main`, and deletes the worktree, branch and containers. It pushes nothing. If
it stops (a conflict, a failed build, overlap with uncommitted files in the primary), fix the cause
in the worktree; nothing was changed.

```bash
tools/flow.sh set <slug> worktree=
tools/flow.sh advance <slug> --next "Ship"
```

## Stage: ship

1. Run `git log --oneline origin/main..main` on its own and read it. Several sessions land on the
   same `main`, so ship releases every landed commit, whoever made it.
2. Note whether any of them deploy (the workflow's path filter; `ship` says too) and whether any add
   a migration.
3. A new migration ships only with `--migration-verified`, which means it was applied to a copy of
   production's rows (see build-phase step 4). If it wasn't, do that first.
4. Ask, naming what goes out: "Ship to production? It carries <n> commits: <this work>, plus <other
   commits, if any>. <Migration: verified on a production copy.>"
5. On a yes: `./tools/worktree.sh ship` (plus `--migration-verified` when it applies). Never chain
   it after `land` in one command.

```bash
tools/flow.sh advance <slug> --next "Verify in production"
```

## Stage: verify

A green deploy proves nothing on its own.

1. Watch the deploy: `gh run watch --exit-status` on the run for the shipped commit (`gh run list --commit <sha>`, as `ship`
   prints it), never the newest run listed, which right after a push can still be the previous one. If it ends refusing a
   stale deploy, a later push carries the commit: watch that run.
2. Check the revision with `./tools/verify-revision.sh` and that `/health/version` reports the
   shipped SHA.
3. Prove the change itself: hit the screen, or have an `ops` agent run the query that shows it
   working in production (`docs/dev/production-logs.md`).
4. Update the plan's phase table: "Done <date>, verified in production", with the commit. That edit
   goes in the next phase's commit. After the last phase, also mark the capability Implemented in
   the overview and `docs/INDEX.md`, and ask once: "Mark <name> implemented: commit, land and ship
   the docs update? (nothing deploys)".
5. Republish the plan view (`docs/dev/plan-view.md`) so it shows the phase done, and give the link
   with the result.

If Azure isn't set up yet (the `azure-setup` item is still open), verify means the workflow's build
and tests passed; say production verification waits on Azure.

```bash
tools/flow.sh advance <slug> --next "<the next phase, or done>"
```

`advance` loops back to `build` for the next phase on its own. When the item reaches `done`, close
it (`tools/flow.sh done <slug>`) and offer what's next (the `whats-next` skill).
