# Background Worker (Azure Functions)

> Loaded when you work in this folder. Principles: PR-ARCH-12, PR-OPS-13, PR-INT-06, PR-INT-10 in
> [`docs/principles/`](../../docs/principles/).

Anything on a schedule or off a queue runs here, never in the web app. Locally it runs as the same
container image that deploys to Azure: the AppHost builds `Dockerfile` on every start and names the
container `templateapp-<instance>-functions`. There is no `func start`.

## The Functions host reads its settings before the worker starts

The host, not this worker, resolves `AzureWebJobsStorage`, every trigger's `Connection`, and every
`%Placeholder%` in a binding (schedules, queue names). Configuration added in `Program.cs` never
reaches them.

- Give every placeholder a default in the `Dockerfile`'s `ENV` block. An unresolved schedule means
  the timer never fires, and nothing says so.
- Give every queue trigger its own named connection (`WorkItemsStorage`), and pass it from the
  AppHost (`.WithEnvironment("WorkItemsStorage", queues)`) and from Bicep in Azure.
- Queue messages are Base64 on the wire: the trigger expects it. A sender uses
  `new QueueClient(..., new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 })`.

## Writing a function

- The function only calls a Core service. The work, and its tests, live in Core.
- Await everything; never fire and forget. A timer can fire twice or late, and a queue message is
  delivered at least once: make the work safe to repeat.
- After five failed attempts a message goes to the `-poison` queue (`host.json`).
- Secrets come from the same Key Vault as the web app, never a second copy in app settings.

## Checking it runs

```bash
docker logs templateapp-<instance>-functions 2>&1 | grep -E "Job host started|Found the following functions" -A3
```
