# Reading Production

> Read this before querying production telemetry, when a user reports a problem, or when a count
> looks wrong.

Reading production is always allowed: list, show, query, read logs. Changing it is not, unless the
brief names the change. The agent reads it from the terminal with `az` and KQL against Log Analytics
and Application Insights. Nothing fancy, but which table answers which question isn't obvious.

## Which Table Answers Which Question

| Question | Where to look |
| --- | --- |
| Did the container die, and why? | `ContainerAppSystemLogs_CL`: exit codes, probe failures, revision events |
| What did startup print? | `ContainerAppConsoleLogs_CL`: stdout, one row per line |
| Who did what, and when? | `AppTraces` where `Message startswith 'UserActivity'` (see below) |
| What happened in this request? | `AppTraces` by `correlationId` (the OTel trace id) |
| Requests, failures, durations | `AppRequests`, `AppExceptions`, `AppDependencies` |
| CPU, memory, replicas, restarts | `az monitor metrics list` on the container app (free; not billed as ingestion) |

The IDs the CLI wants:

```bash
. tools/project.conf
# -w for: az monitor log-analytics query
WS=$(az monitor log-analytics workspace list -g $AZURE_RESOURCE_GROUP --query '[0].customerId' -o tsv | tr -d '\r')
az monitor log-analytics query -w $WS --analytics-query "ContainerAppConsoleLogs_CL | take 20" -o table
# --app for: az monitor app-insights query
APPID=$(az monitor app-insights component show -g $AZURE_RESOURCE_GROUP --query '[0].appId' -o tsv | tr -d '\r')
az monitor app-insights query --app $APPID --offset 48h --analytics-query "requests | take 20"
```

## Traps

- **Startup lines never reach App Insights.** The Azure Monitor exporter attaches when the host
  starts, so everything logged before `app.Run()` (a startup exception, say) is in
  `ContainerAppConsoleLogs_CL` only. A startup check somebody must see belongs after the host has
  started.
- **A startup failure's system log lies about the cause.** Exit code 139 (SIGSEGV) in
  `ContainerAppSystemLogs_CL`; the managed exception that caused it is in the console log above it.
- **`az monitor app-insights query` searches only the last hour** unless you pass `--offset`
  (`--offset 48h`). A `where timestamp > ...` inside the query doesn't widen it, so a two-day
  question comes back with an hour's rows and looks like an answer.
- **Ask which host logged the failure.** In TurfHand every background text failed for a month while
  the timer reported success 8,645 times: the background host held its own copy of a credential with
  an invisible `\r` in it, and the web app's copy was fine. A query over the web app's logs found
  nothing wrong.
- **Some failures never reach the logs at all.** A sign-up widget that blocked the new domain meant
  the form never posted: zero sign-ups for eight days, and empty logs. Absence of errors is not
  evidence. That one was found in the browser console.

## User Identity Is in the Activity Events, Not the Built-In Columns

**`AppRequests.UserId`, `.SessionId` and `.ClientIP` are always empty.** Nothing in the
OpenTelemetry setup populates them, and they arrive as empty *strings*, not nulls, so the obvious
query silently lies:

```kql
AppRequests | summarize Users = dcount(UserId)   // always 1, at any traffic level
```

That produced one confidently wrong answer to "how many people used the system today": it said one;
the real number was three.

**Identity is on the app's own activity events,** as custom properties on `AppTraces`. Pick-a-Name
has no accounts, so `actorUserId` is empty on its events; CAP-03's events carry `sessionId` instead
(count distinct `sessionId` for sessions). The query shape is the same:

```kql
AppTraces
| where TimeGenerated > startofday(now())
| where Message startswith 'UserActivity'
| extend uid  = tostring(Properties['actorUserId']),
         role = tostring(Properties['actorRole']),
         tid  = tostring(Properties['tenantId'])
| summarize Events = count(), FirstSeen = min(TimeGenerated), LastSeen = max(TimeGenerated) by uid, role, tid
| order by Events desc
```

**Count distinct `actorUserId`. Nothing else.** Grouping by role or tenant splits one person across
rows (role switching and impersonation do it), an email as typed at sign-in varies in case, and
`tenantId` isn't always populated. Use those to narrow, never to count.

**`correlationId` is the OTel trace id,** which turns "this user hit a problem" into the whole
request:

```kql
AppTraces | where Properties['correlationId'] == '<traceId>' | order by TimeGenerated asc
```

## From Bug Report to Verified Fix

1. The error page shows a reference ID: the request's trace ID.
2. Query `AppTraces` by that ID, and the user's activity events just before it.
3. Reproduce locally. Nothing is stored, so there is no production data to copy.
4. Check the spec: is the code wrong, the spec wrong, or the spec silent? If only the product owner
   can answer, ask.
5. Fix in a worktree. A bug that's live in production ships on its own, ahead of any plan.
6. Ship; CI checks the revision and the SHA.
7. Prove it in production with a query, not with "the deploy is green".
8. Write it down: in the spec if behavior changed, and the lesson where the next session will see it.

## Cold Starts and Lost Webhooks

Production never scales to zero: live sessions are in memory, and a replica that sleeps ends them
(CAP-03 plan A3). An ephemeral environment can (`webMinReplicas = 0` in `infra/main.bicep`); then the first
request wakes it, and a cold start takes ~30 s. Webhook senders that give up after ~15 s (Twilio's
do) lose whatever arrives meanwhile, with no `AppRequests` row at all. To check whether a missing
request fell into a cold start:

```kql
ContainerAppSystemLogs_CL
| where Reason_s in ('KEDAScaleTargetDeactivated', 'AssigningReplica', 'ContainerStarted')
| project TimeGenerated, ContainerAppName_s, Reason_s, Log_s
| order by TimeGenerated desc
```
