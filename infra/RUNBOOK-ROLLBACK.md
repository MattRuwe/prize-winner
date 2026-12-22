# Rollback Runbook

> Read this when production is running a bad build, or a deploy failed and you need to know what
> users are getting.

**Prerequisites:** `az login`, and the names from `tools/project.conf` (`AZURE_WEB_APP`,
`AZURE_RESOURCE_GROUP`). The commands below use `$APP` and `$RG`:

```bash
. tools/project.conf; APP=$AZURE_WEB_APP; RG=$AZURE_RESOURCE_GROUP
```

## A Deploy That Failed Needs No Rollback

The apps run in **single revision mode**. A new revision takes traffic only once it is provisioned
and running; until then the previous revision keeps serving. So when a new revision crash-loops (a
startup exception, a setting is missing), users keep getting the old build, the workflow fails at
`tools/verify-revision.sh`, and nothing is down.

What to do: read why it failed, fix forward, ship again.

```bash
# The newest revision, by creation time (never index [0] off the list: its order isn't newest-first)
az containerapp revision list -n $APP -g $RG \
  --query 'sort_by([],&properties.createdTime)[-1].{rev:name,state:properties.runningState,replicas:properties.replicas}'

# Why it died: the console log, not the system log (exit 139 there is the symptom, not the cause)
az containerapp logs show -n $APP -g $RG --revision <rev> --type console --tail 200
```

## Rolling Back a Build That Is Serving

When the new build is running and wrong, run the previous image. The registry keeps the last five
images of each app (and everything from the last 14 days):

```bash
# The images available, newest first
. tools/project.conf
ACR=$(az acr list -g $RG --query '[0].name' -o tsv)
az acr repository show-tags -n $ACR --repository $AZURE_NAME_PREFIX-web --orderby time_desc --top 6 -o tsv

# Run the previous one (the tag is its commit SHA)
az containerapp update -n $APP -g $RG --image $ACR.azurecr.io/$AZURE_NAME_PREFIX-web:<previous-sha>

# Then prove it, exactly as the workflow does
./tools/verify-revision.sh $APP $RG <previous-sha> --require-traffic
```

Then fix forward on main. The deploy workflow never redeploys an old commit itself
(`tools/require-current-commit.sh` refuses: a re-run of an old run would silently roll production
back), so a rollback is always this deliberate, by-hand step.

**A rollback ends every live session**, like any deploy: sessions are held in the one replica's
memory (CAP-03-DEC-09). There is no database, so nothing else needs rolling back.

## After Any Rollback, Verify

```bash
./tools/verify-revision.sh $APP $RG <sha> --require-traffic
FQDN=$(az containerapp show -n $APP -g $RG --query properties.configuration.ingress.fqdn -o tsv)
curl -s https://$FQDN/health/version     # the SHA you meant to run
curl -sf https://$FQDN/health/ready && echo ready
```

A green status is not proof; the SHA from `/health/version` is.
