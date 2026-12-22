# Deploys

> Read this before shipping, when a deploy looks green but the new code isn't running, or when a
> push never reached production at all. There is no database, so there are no migrations: a deploy
> swaps the one revision, and every live session ends with the old one (CAP-03-BR-10).

## Land Is Not Ship

```
new -> up -> edit and commit -> verify -> land -> ship
```

| Step | Goes to | Who sees it |
| --- | --- | --- |
| commit | this worktree's branch (never pushed) | this agent |
| `worktree.sh land` | local main: fetch, rebase onto whichever main is ahead, build + unit tests again, fast-forward, stop the stack, delete the worktree and branch. **Pushes nothing.** | every agent's next land and new worktree |
| `worktree.sh ship` | main on GitHub: lists every commit going out (whoever landed it), says whether any deploys, pushes, prints how to check the revision | customers |

**A push to main is a production deploy** (`.github/workflows/deploy-prod.yml`). Each step needs
its own yes from the product owner; approval for one never covers the next. Ship carries every
agent's landed work, so read the list it prints before saying yes.

## A Deploy Ends Every Live Session

Live sessions are held in the web app's memory (CAP-03-DEC-09), and production runs exactly one
replica (`infra/main.bicep`, `webMaxReplicas`, held to 1 by `SingleInstanceTests`). A new revision
starts empty, so hosts and entrants on the old one land on the "session has ended" message. Ship
outside event hours. Never raise the replica count to "fix" load: a second replica would hold half
of the sessions.

### What a Failed Startup Looks Like in Production

Something throws during startup, the web app dies, and **Container Apps keeps the previous revision
serving.** The site stays up and the only evidence is a revision stuck in `Activating` with a rising
restart count. The container often exits **139** (SIGSEGV out of the failed startup), so the
*system* log names a segfault while the real cause is in the *console* log above it. Read
`ContainerAppConsoleLogs_CL`, not `ContainerAppSystemLogs_CL`.

## A Green Deploy Does Not Mean the New Code Is Running

`az containerapp update` returns as soon as Azure accepts the request. A revision that crash-loops
leaves the previous one serving, so a broken deploy looks exactly like a good one: green workflow,
healthy site, the right image on the Container App, and the old code running.

So the workflow runs `tools/verify-revision.sh` after each update. It fails unless the **newest
revision by creation time** (never `revision list [0]`, whose order isn't newest-first: a healthy
*old* revision once passed that gate) is Provisioned, `Running*`, has at least one replica, has
**zero restarts** (a crash-looping revision reports Running whenever you happen to look), carries
this commit's image tag, and, for the web app, is active with 100% of traffic. `trafficWeight` is
checked last because it is aspirational: it reads 100 for a revision with no replica at all.

**A query failure is a retry, not a verdict.** The gate's first real run failed a healthy deploy: ARM
returned a 503 mid-poll and `set -e` made that a failed step. Transient reads are retried, and if the
state can't be read for the whole window, the error says the deploy is **UNVERIFIED** rather than
blaming the revision.

**Then the smoke test asks the running app what it is.** `/health/version` returns the commit the
image was built from (the `SOURCE_COMMIT` build arg, written to `/app/BUILD_SHA` in the Dockerfile's
final stage), and the job fails unless it is the commit being deployed. It's a **file in the image,
never an environment variable**: Container Apps sets env vars per revision, so an env-var SHA would
report the new commit while the old image ran, which is precisely the failure being checked for. An
image built without the build arg reports `unknown`, which fails the check.

By hand, after any ship:

```bash
. tools/project.conf
./tools/verify-revision.sh $AZURE_WEB_APP $AZURE_RESOURCE_GROUP $(git rev-parse main) --require-traffic
curl -s $PRODUCTION_URL/health/version
```

## The Deploy Guard: Never Deploy an Old Commit

`tools/require-current-commit.sh` is the deploy job's first step. It refuses unless the commit is on
main, no later commit on main touches the workflow's `on.push.paths`, and production's
`/health/version` isn't already serving a later commit. A re-run of an old workflow run keeps its old
commit; without this guard it would roll production back to older code, and the revision and smoke
checks would pass it (they check the run's own SHA). It rests on main's history, which a
ruleset protects, never on run history (runs can be deleted). `tools/test-require-current-commit.sh`
tests it, and CI runs that test before anything deploys.

The workflow's `paths` list is read by this guard and by `worktree.sh ship`, so it is the only copy.

## When a Push Never Deployed

- **Did it touch the path filter?** `ship` says. Docs-only pushes deploy nothing, by design.
- **The vulnerable-package gate.** The build job fails on any High or Critical advisory, and then the
  deploy is skipped. It queries the live advisory database, so a commit that passed yesterday can
  fail today (Patch Tuesday). The filter includes the AppHost and tests, which never ship. Find the
  chain with `dotnet nuget why <project> <package>`, pin the patched version, and run the same scan
  locally: `dotnet list PickAName.CI.slnf package --vulnerable --include-transitive`.
- **Jobs cancelled with an empty steps list**, started and completed ~15 minutes apart: GitHub never
  assigned a runner. Not a code problem. `gh run rerun <id> --failed`, then verify the revision.

## Health Endpoints

`/health/live` (the process is up), `/health/ready` (it can serve; there is no database to wait
for), `/health/version` (`{"sha": "..."}`). The Container App's readiness probe is `/health/ready`.

## Production Logs

Which table answers which question, and the queries that lie: [production-logs.md](production-logs.md).
