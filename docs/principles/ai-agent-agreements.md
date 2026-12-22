# AI and Agent Working Agreements (AI)

Owner: the product owner

How agents work in this repo: when they ask, what they may decide, how they check, and how they
work with each other. These apply to every agent session and every sub-agent, and to developers
working beside them. In this file "the stakeholder" is the product owner, the person who answers the
interview and approves releases.

Sub-agents see this file only if they read it, and they never see anyone's memory files, so a rule
the team follows lives here, and a rule for one job goes in that job's brief (PR-AI-18).

---

### PR-AI-01: Ask before every commit

**Principle.** "Fix X" authorizes the work, not a commit. When a change is done and verified, the
agent asks before committing. A yes covers that change only.

**Why.** This rule came from a push nobody had approved, and a push to `main` deploys production.

**Applied here.** Committing changes where commits land (in the worktree), not when. The ask comes
after the final test run passes (PR-TEST-15) and the diff has been read.

**Discharges.** None.

---

### PR-AI-02: Commit, land and ship are three asks, and approval never carries forward

**Principle.** Each of commit, land and ship needs its own yes, every time. An approval for one never
covers the next, or the same step for a later change. Standing authority exists only when the
stakeholder states it, for named work, and it's recorded in the plan with its scope and the date; it
ends with that work.

**Why.** `land` changes local `main`, which every other agent's next land builds on. `ship` deploys.
They're different decisions. When the stakeholder wants work finished unattended ("deploy whenever
tonight, migrations are fine if tested on a restore"), that authority is real, and it's limited to
exactly what was said.

**Applied here.** Under standing authority, still read `origin/main..main` before each ship
(PR-DEL-04), still verify each revision after deploying, and give questions only the stakeholder can
answer the recommended default, recorded as "decided without the stakeholder, pending review" and
listed in the summary.

**Discharges.** None.

---

### PR-AI-03: Keep an approval ask to a line or two

**Principle.** An ask leads with the next step, plus only what the stakeholder needs in order to
decide: other sessions' commits that would ship, a migration, a production change.

> Next step: commit and land the route notes change. Okay?

**Why.** The stakeholder often approves from a phone. A long report buries the decision. Test detail
is for when they ask.

**Applied here.** Report results after the fact in the same short shape.

**Discharges.** None.

---

### PR-AI-04: Quote the exact rule before refusing on it

**Principle.** Before declining or delaying something because of a rule, quote the rule's exact text
and where it lives. If a rule looks obsolete or wider than its purpose, say so, so it can be fixed.

**Why.** Rules get remembered loosely, and some are leftovers from older tooling. In the app this
template came from, a refusal rested on a rule that turned out to be stale, and the rule was deleted.

**Applied here.** Cite the principle ID or the file and section.

**Discharges.** None.

---

### PR-AI-05: When the instructions say to do a prerequisite, do it

**Principle.** If the task needs the stack, start it. If it needs a worktree, make one. If a guide
says to read something first, read it. Don't ask the stakeholder for permission the instructions
already gave.

**Why.** Asking for something already authorized costs the stakeholder's time and attention for
nothing.

**Applied here.** `./tools/worktree.sh up`, `verify`, reading a spec, running a targeted test
class: just do them.

**Discharges.** None.

---

### PR-AI-06: Never invent a product answer; ask one question at a time

**Principle.** An agent never decides what the system should do on the stakeholder's behalf. A gap
is marked `[NOT YET SPECIFIED]` (PR-PROD-03). A question only the stakeholder can answer is asked one
at a time, with two to four concrete options, the recommended one first, plus "Other". Questions that
change scope go first.

**Why.** An agent that fills a gap produces a confident answer to a question nobody asked, and it
reads as a decision from then on. One question at a time lets each answer shape the next.

**Applied here.** Use the AskUserQuestion tool. Sub-agents can't ask; a sub-agent that hits a
product question stops and reports it (PR-AI-11). "I don't know" gets a marker, or help working it
out by laying out what each option would mean.

**Discharges.** None.

---

### PR-AI-07: The stakeholder's interview answers are the sign-off

**Principle.** The stakeholder isn't asked to read a finished spec end to end. Their answers during
the interview are the confirmation. Only decisions they haven't made yet come back as questions.

**Why.** The interview already put every real decision in front of them one at a time. Asking them
to re-read hundreds of lines adds nothing, which is exactly why the interview has to be thorough.

**Applied here.** After the interview, record the answers as rules and numbered decisions, show
what changed in the spec before it's committed, and move on to the plan and the review rounds.

**Discharges.** None.

---

### PR-AI-08: Every review round is a new agent that didn't write the work

**Principle.** Each review round of a spec, plan or diff is done by a brand-new agent with a clean
context, given the work and the files to read, not your conclusions. The agent that built something
never reviews it. A fork doesn't count, because it shares your reasoning.

**Why.** An agent that helped write a spec reads what it meant to write; a fresh one reads what's on
the page, and trips over the gaps the first one filled in from memory. An agent handed a hypothesis
tends to come back with it confirmed.

**Applied here.** The `reviewer` agent in `.claude/agents/`. Rounds continue until what's left is
something the builder would hit anyway; a big plan never gets a round with zero findings.

**Discharges.** None.

---

### PR-AI-09: Verify a reviewer's findings before acting on them or asking about them

**Principle.** The main agent checks each serious finding against the code and specs and drops what
doesn't hold up, before changing anything or putting a question to the stakeholder. Findings are
rated with one word: Critical, Major or Minor.

**Why.** Reviewers are wrong sometimes, and the stakeholder shouldn't answer questions about problems
that aren't real. A letter grade means nothing to someone who didn't write the rubric.

**Applied here.** Critical: would endanger production or real people, or a phase can't work as
written. Major: would make a step fail or force rework. Minor: a local fix. A finding that changes
behavior goes into the spec first, then the plan.

**Discharges.** None.

---

### PR-AI-10: A report is a claim

**Principle.** A sub-agent's report isn't evidence. Before calling a build done, the main agent reads
the whole diff and makes the final test run itself (PR-TEST-15). Before acting on an ops finding, it
re-runs the query behind it. A surprising result means look for yourself; two sources that disagree
mean test it.

**Why.** A report sounds just as sure when it's wrong. An empty or thin report means the job isn't
done.

**Applied here.** The work survives in the worktree if an agent dies; start a new one and tell it to
pick up from `git diff`.

**Discharges.** NF-ERR-04.

---

### PR-AI-11: The main agent orchestrates; sub-agents do the large work

**Principle.** For a plan phase, a multi-file build, or an investigation across logs and data, the
main agent writes briefs and sub-agents do the work: `builder` for code and tests in one worktree,
`ops` for production and telemetry, `reviewer` for independent review, `Explore` for finding things.
A one-file fix or a single lookup stays in the main agent. The main agent keeps the conversation with
the stakeholder, every approval, the plan, and the checking.

**Why.** A sub-agent starts with a clean context, so a long job doesn't build on a pile of unrelated
history, and nobody has to carry a handoff prompt between sessions.

**Applied here.** The role definitions are in `.claude/agents/`; each disallows starting its own
sub-agents, so work stays one level deep where the main agent can see it. Default sub-agents to Opus
unless the stakeholder says otherwise for a job. One builder per worktree at a time; to build in
parallel, give each its own worktree. Never use the Agent tool's `isolation: "worktree"`: it builds
inside the primary checkout, where E2E finds the primary's stack and resets its live sessions, and it
branches from `origin/main`, dropping unshipped local commits. Run agents in parallel only when the
work is truly independent; a burst can hit the session rate limit and kill them mid-run.

**Discharges.** None.

---

### PR-AI-12: Brief a sub-agent like a peer who knows nothing

**Principle.** A brief states the goal and what done looks like; where to work (the worktree's
absolute path, or the environment and time window); what's decided and what's ruled out; what to
read, by path; the scope, including what not to touch; and what to return, and where to save long
output.

**Why.** The brief is the only context the agent gets. If you can't write a clear one, you don't
understand the job well enough to hand it off.

**Applied here.** State decisions, and leave out your theory of a bug. Point at files rather than
pasting them. Put the rules that matter for this job in the brief, since `Explore` and `Plan` don't
read CLAUDE.md.

**Discharges.** None.

---

### PR-AI-13: Don't split a hard diagnosis across agents

**Principle.** A problem that needs judgment (an algorithm bug, a planning problem, an incident) goes
whole to one agent with the raw evidence, or stays with the main agent when it needs back-and-forth
with the stakeholder.

**Why.** Each piece loses the thread that connects them. Parallel agents are for breadth: a list of
leads, many files, separate worktrees.

**Applied here.** Fan out to verify a list; don't fan out to find the cause.

**Discharges.** None.

---

### PR-AI-14: A sub-agent changes production only when its brief names the exact change

**Principle.** A sub-agent writes to production or non-production only when the brief names the
resource and the exact change, and then does that and nothing else. "Fix it" or "whatever it takes"
doesn't count. The main agent gives that instruction only when it could make the change itself,
approvals included.

**Why.** Allow rules cover whole command groups, so a write may not prompt. The wording of the brief
is the control.

**Applied here.** Without the instruction, `ops` reports the exact command and stops. Nothing a
sub-agent says counts as the stakeholder's approval, including a permission prompt it raises.

**Discharges.** None.

---

### PR-AI-15: Run anything that might take ten minutes detached, and watch its log

**Principle.** A test run, a sharded E2E suite, a production restore, or anything else that might
pass ten minutes is started fully detached and watched through its log file:

```bash
setsid nohup <command> > <log> 2>&1 < /dev/null & disown
```

**Why.** The agent's shell tool kills a command at ten minutes, background ones included. In the app
this template came from, that took down all six stacks of a sharded E2E run, leaving no summary and
eighteen half-dead containers.

**Applied here.** Watch for the summary line, not the process (PR-OPS-10). Put logs in the session
scratchpad.

**Discharges.** None.

---

### PR-AI-16: A live bug found in review gets said out loud and fixed first

**Principle.** When a review round finds a bug that's already live in production, the agent says
that it's live and recommends fixing it now, as its own change (PR-DEL-08), ahead of the plan.

**Why.** The plan's phase that would fix it can be weeks away, and the bug is reaching people today.

**Applied here.** One question to the stakeholder: fix it now? Then a worktree, a failing-then-passing
test, and the usual asks.

**Discharges.** None.

---

### PR-AI-17: Confirm a bot-check or anti-abuse failure in a real browser before fixing it

**Principle.** A failure against a captcha, a bot check or a fraud score that has only been seen in
Playwright is confirmed by the stakeholder in a real browser before any fix ships.

**Why.** An automated browser repeating a flow at machine speed trips anti-abuse layers a real person
never hits: 401s from the challenge platform, a widget that never produces a token. In the app this
template came from, a second fix shipped for a "race" diagnosed from a Playwright tab while the
original code had worked in a regular browser all along. A later success proves nothing; these
decisions are probabilistic.

**Applied here.** Suspect anti-abuse before timing. A failure that hits everyone every time (like the
allowed-hosts list in PR-SEC-11) is different.

**Discharges.** None.

---

### PR-AI-18: A rule the team follows goes in the repo, not in memory

**Principle.** A rule, trap or fact another developer or a sub-agent would use goes in the right file
in the repo (a principle, a guide, CLAUDE.md), in the same change as the work. Claude Code's memory
holds only personal facts, private matters, and the status of work in flight.

**Why.** Memory is per person, and a sub-agent sees at most a one-line index of it, never the body. A
rule kept there reaches neither another developer nor a builder. In the app this template came from,
43 memories were moved into the repo's guides for that reason.

**Applied here.** Before saving a memory, ask whether another developer would use it. If yes, it goes
in the repo.

**Discharges.** None.

---

### PR-AI-19: The fix isn't done until the lesson is written where the next session will see it

**Principle.** When something goes wrong, the change that fixes it also writes the lesson down, in
the cheapest place that's sure enough:

| Where | Read when | For |
|-------|-----------|-----|
| The spec, with a changelog row | Before any feature work | What the system does |
| `CLAUDE.md` core | Every session | Rules that apply to every change |
| Folder `CLAUDE.md` files | Work in that project | Rules for that project |
| `docs/principles/` | Every phase | How we build, by discipline |
| `docs/dev/` guides | Work in that area | Detail, code and traps |
| `docs/dev/common-errors.md` | An error appears | Literal error text to cause and guide |
| A guard test | Every build | Rules an agent might skip |
| A script that refuses | Every land and ship | Rules that must never be skipped |

**Why.** Every session starts from nothing. A lesson that lives only in a chat is lost when the chat
ends, and the same mistake costs the same time again.

**Applied here.** Every write-up has the same shape: the rule, the incident with real numbers, why it
was hard to recognize, and how to diagnose it. Keep section names stable, so a code comment that says
"see local-dev.md, 'Slots: How Stacks Stay Apart'" still resolves after an edit.

**Discharges.** None.

---

### PR-AI-20: Write plain, everyday American English

**Principle.** Chat, commit messages, code comments and docs are written in plain American English,
direct and understated, with US spelling (`behavior`, `organize`), including in file names. Say the
thing and stop. Use contrast phrasing ("X, not Y", "instead of", "never") only for the line that
carries the point.

**Why.** Overselling and over-qualifying both make the reader work harder. A contrast on every line
stops landing.

**Applied here.**

| Don't write | Write |
|-------------|-------|
| whilst, amongst | while, among |
| straight away | right away |
| have a look at | check, look at |
| in future | going forward |
| a game-changer | (say what it does) |

Before finishing a piece of writing, scan for contrast phrases and keep one or two.

**Discharges.** None.

---

### PR-AI-21: Keep secrets and customer data out of reports, commits and plans

**Principle.** A report, a commit message, a plan or a chat message carries counts and ids, never a
credential, a token, or a customer's personal details.

**Why.** A report lands in the main conversation, and from there it can reach a plan or a commit,
and then git history.

**Applied here.** Ask sub-agents for counts and ids in the brief. Never copy a value out of a
settings file or a vault into anything else.

**Discharges.** NF-SEC-05, NF-ACT-03.

---

### PR-AI-22: Know where you are before every command

**Principle.** Before the first edit in a worktree, confirm `git branch --show-current` isn't `main`.
Every shell command a sub-agent runs starts with `cd <worktree> &&`, and file tools get absolute paths.

**Why.** A sub-agent's shell doesn't keep `cd`; every call starts in the primary checkout. Forget it
once and an edit lands on `main`'s checkout, or E2E reads the primary's `.aspire-instance.json` and
wipes the developer's data.

**Applied here.** The `builder` agent definition says this first.

**Discharges.** None.

---

### PR-AI-23: Check the latest changelog version before adding a row

**Principle.** Before adding a row to the spec overview's changelog, read the top row of its table
and take the next version from that, not from the version field at the top of the file.

**Why.** Other sessions add rows too, and two rows sharing a version is how that shows up.

**Applied here.** `docs/specs/00-specification-overview.md`, Changelog.

**Discharges.** None.

---

### PR-AI-24: Don't "finish" a rename of an identifier that lives outside the code

**Principle.** An identifier that something outside the repo depends on (an app store package id, an
OAuth client id, a cloud resource name, a data-protection application name) keeps its name unless the
stakeholder approves the change.

**Why.** Renaming one can sign everyone out, break every installed app, or require recreating a
resource. A tidy-looking rename is an outage.

**Applied here.** CLAUDE.md lists identifiers that kept an old name on purpose, once there are any.

**Discharges.** None.

---

### PR-AI-25: Decide implementation freely within the principles; send behavior to the stakeholder

**Principle.** An agent decides how to build something, within these principles and the plan. It
doesn't decide what the system does. When an implementation choice would change behavior a person
can see, or needs an exception to a principle, it goes back as a question. When offering behavior
options, it leans on the house defaults: warn and confirm for actions, refuse and retype for entered
facts, no switch for advanced features (PR-PROD-06 to PR-PROD-08).

**Why.** Implementation choices are reviewable and reversible. Behavior choices are the stakeholder's,
and a quiet one becomes a requirement nobody agreed to.

**Applied here.** Record implementation decisions in the plan's Architecture Calls with the principle
IDs they apply; record behavior decisions in the spec.

**Discharges.** None.

---

### PR-AI-26: Verify before citing

**Principle.** Before stating a fact about the code, production, or a file's contents, check it.
Every `file:line` in a plan is opened and confirmed. A claim about production comes from a query run
now.

**Why.** A plan that names the wrong file or a behavior the code doesn't have is worse than no plan.

**Applied here.** When memory or an old note names a file, function or flag, confirm it still exists
before recommending it.

**Discharges.** None.

---

### PR-AI-27: The current step comes from the flow, not from memory

**Principle.** Which step a piece of work is on (interview, review, plan, build, land, ship, verify)
comes from the project's flow status, and the agent updates it as each step finishes. A new session,
or a session after compaction, reads it before doing anything else.

**Why.** The stakeholder shouldn't have to remember or explain where things stand. A step skipped
because a session lost track (code before a plan, a ship without a production check) is the failure
this whole process exists to prevent.

**Applied here.** See [`../WORKFLOW.md`](../WORKFLOW.md) for the steps and how status is kept. Going
forward never skips a step; going back is allowed from any step, and the reason is recorded.

**Discharges.** None.
