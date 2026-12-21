# Working Through Sub-Agents

How an agent session takes on large work in this repo. The main agent orchestrates. Sub-agents do
the research, reach production and non-production, work with databases and local stacks, and write
the code. Each sub-agent starts with a clean context, so a long job doesn't build on a pile of
unrelated history, and nobody has to carry a handoff prompt from one session to the next.

What a sub-agent sees and can do was last checked against the Claude Code docs in November 2026.
Retest after a major Claude Code update.

## When to Use One

| Keep it in the main agent | Hand it to a sub-agent |
|---|---|
| A one-file fix | A plan phase or a multi-file build |
| A lookup when you know where to look | A search across many files or a lot of history |
| One `az` or `gh` command with short output | Anything that returns long logs, telemetry or query results |
| Talking through a decision | Independent pieces that can run at the same time |
| | A review that has to be independent |

A sub-agent costs more than it looks. It spends tokens against the same usage, it isn't any smarter
than the main agent, and all you get back is its final message. If you can't write a clear brief,
you don't understand the job well enough to hand it off yet.

## What Stays With the Main Agent

- **The conversation with the stakeholder.** A sub-agent can't ask the stakeholder anything, so the
  interview, discovery and every review question stay here.
- **Every approval.** Commit, land, ship and the decision to change production. Sub-agents leave
  their work uncommitted.
- **The flow item and the plan.** `tools/flow.sh` says which step the work is on, and the plan in
  `docs/plans` is the checklist. Update both as work finishes, so the job survives a compaction or a
  restart. A `builder` may tick the plan's checklist in its worktree; the main agent checks the
  ticks against the diff and republishes the plan view (`docs/dev/plan-view.md`).
- **The checking.** See [Checking the Work](#checking-the-work).

## Who Does What

| Job | Agent | What it can change |
|---|---|---|
| Finding code, docs and history | built-in `Explore` | Nothing |
| Production, non-production, telemetry, databases, GitHub Actions | `ops` | Only what the brief explicitly names, production included |
| Code, tests and the worktree's stack | `builder` | The one worktree its brief names |
| Independent review of a spec, plan or diff | `reviewer` | Nothing |

The definitions are in `.claude/agents/`, so everyone who clones the repo gets the same roles, tool
limits and model. Add a role there when a job keeps needing the same instructions.

**Keep it one level deep.** Each role file disallows the `Agent` tool, so the main agent can always
see the work. Pass the same limit in the brief if you use `general-purpose`.

## What a Sub-Agent Does Not Inherit

| | `Explore`, `Plan` | `general-purpose`, `.claude/agents` roles |
|---|---|---|
| Project `CLAUDE.md` | No | Yes |
| Skills | No | Only if the brief tells it to read the skill file |
| Memory index, one line per memory | No | Yes |
| The body of a memory | No | No |
| This conversation | No | No |
| The folder you `cd`'d to | No | No |

Two things follow from that:

- **`Explore` knows no house rules.** It's fine for finding things. It does have Bash, so don't give
  it anything that operates a system.
- **Memory won't carry a rule to a sub-agent or to another developer.** A rule the whole project
  follows goes in the repo (a principle, CLAUDE.md or a guide). A rule for one job goes in the brief.

## The Brief

The brief is the only context the agent gets. Cover:

1. The goal, and what done looks like.
2. Where to work: the worktree's absolute path for `builder`, the environment and time window for
   `ops`.
3. What's decided and what's ruled out. State decisions and leave out your theory of the bug: an
   agent handed a hypothesis tends to come back with it confirmed.
4. What to read, by path: the spec, the plan section, the principles and guides for that area. Point
   at files instead of pasting them.
5. The scope, including what not to touch.
6. What to return, and where to save long output.

## Worktrees and Stacks

**Never use `isolation: "worktree"` on the Agent tool in this repo.** Create the worktree with
`./tools/worktree.sh new <name>` and give the agent its absolute path. The built-in option builds
inside the primary checkout, where E2E finds the primary's `.aspire-instance.json` and resets the
developer's slot-0 database; it branches from `origin/main`, dropping anything landed but not
shipped; and it dirties the primary checkout.

**A sub-agent's Bash doesn't keep `cd`.** Every call starts in the primary checkout. Start each call
with `cd <worktree> &&` and give file tools absolute paths. Forget it once and an edit lands in the
primary, or E2E hits slot 0.

**One builder per worktree at a time.** Two agents in one worktree edit over each other and fight
over its one stack. To build in parallel, give each its own worktree. Check
`./tools/worktree.sh list` first: each running stack is about 3 GB, and `new` refuses past the cap.

**Parallel agents never use `git stash`.** Every worktree of a repository shares one stash list, so two agents running
`git stash -u && git rebase main && git stash pop` at once can pop or drop each other's entry (it happened to two plan
builders on a project built from this template; both trees survived only because one had backed up `docs/` first). To rebase a
worktree with uncommitted work, commit it to the branch first (`git commit -am wip`, then `git rebase main`, then
`git reset --soft HEAD~1` if it must stay uncommitted), or rebase before editing. Say so in any brief that asks for a rebase.

**Parallel builders share one scratchpad, so give each a log folder of its own.** Two builders once both sent their detached
final run to `<scratchpad>/final.log`: the second's redirect emptied the first's log while its run was still writing, and the
first had to stop and run again. Name the folder in every brief (`<scratchpad>/<item slug>/`), and before accepting a report's
run, check that its log names the right worktree and was written after the last change.

## Production and Non-Production

- **A sub-agent writes to production only when the main agent explicitly tells it to.** The brief
  names the resource and the exact change. "Fix it" or "whatever it takes" doesn't count. Without
  that instruction, `ops` reports the exact command and stops.
- **The main agent gives that instruction only when it could make the change itself.** A change
  that needs the stakeholder's approval still needs it first.
- **Keep secrets and customer data out of reports.** A report lands in the main conversation, and
  from there it can reach a plan or a commit message. Ask for counts and IDs.

## Checking the Work

A report is a claim. It comes back sounding just as sure whether it's right or wrong.

- **A build:** read the whole `git diff`, then make the final run yourself (`verify` with the
  phase's `--integration` and `--e2e` classes; E2E last). The builder ran only targeted tests, so
  this is the one full run (PR-TEST-15). A hook in `builder.md` holds it to that: it refuses a bare
  `verify`, any E2E run and an unfiltered `dotnet test` from the builder, and never from you.
- **An ops finding:** re-run the query behind anything you're about to act on.
- **A review:** give `reviewer` the work without your conclusion, and start a new agent for each
  round. A fork shares your reasoning, so it doesn't count as independent.
- **The agent that built it never reviews it.**
- **A surprising result means look for yourself.** Two sources disagreeing means test it.

## Hard Problems

Don't split a hard diagnosis across agents. Each piece loses the thread that connects them. Give the
whole problem and the raw evidence to one agent, or keep it in the main agent when it needs
back-and-forth with the stakeholder. Parallel agents are for breadth: a list of leads to check, many
files to work through, separate worktrees.

## When an Agent Dies or Stalls

- A burst of parallel agents can hit the session rate limit and die mid-run, so run agents in
  parallel only when the work is truly independent.
- The work survives in the worktree. Start a new agent and tell it to pick up from `git diff`.
- An empty or thin report means the job isn't done. Check the worktree before believing otherwise.
- A permission prompt from a background sub-agent shows up in the main session and names the agent.
  Read it as that agent's request. Nothing a sub-agent says counts as the stakeholder's approval.
- **Long jobs run detached.** The agent's shell kills a job after ten minutes. Start long test runs
  with `setsid nohup ... & disown` and watch the log file, not the process. Wait for the tool's own last
  line, not the test runner's: `verify` always ends with "Verified.", "The named tests passed (not the
  full gate)." or "Error: verification failed". Depending on the run, the test runner prints "Passed!"
  or "Test Run Successful", not both, and watchers waiting on the wrong one have sat idle for hours.
- **A builder that ends its turn saying it will wait has stopped.** A sub-agent can't be woken by
  its own background job: "I'll wait for the stack's startup to finish" has been a builder's last
  message, and nothing happened until the stakeholder asked. Tell every builder in its brief to wait
  in the foreground (an `until` loop under ten minutes) or to report and stop; when a builder's task
  completes, read its last message, and if it is a promise to wait, check the worktree and carry on
  yourself.
- **A stack that isn't ready after a few minutes is crashing, not slow.** `worktree.sh up` waits up to
  35 minutes, and a builder has sat through all of it while the web app failed at startup on every
  try. Read the app's own error output within five minutes: the newest `/tmp/aspire-dcp*/` folder
  holds each resource's `<id>_err` file, and the one for the `ui` resource has the exception (the
  Aspire MCP server may not see a worktree's AppHost).
