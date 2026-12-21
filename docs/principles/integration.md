# Integration and Interoperability (INT)

Owner: the product owner

Outside services, idempotency, retries, webhooks, queues and contracts.

---

### PR-INT-01: Every outside service has a Development mode, and unconfigured is a working state

**Principle.** Each outside service is chosen by a `Mode` setting (PR-ARCH-11). Development is the
default everywhere that isn't production, and an optional service with no configuration is inert:
the feature it powers stays hidden and nothing errors.

**Why.** The E2E suite, every worktree and every non-production environment must spend nothing and
send nothing. A feature that needs a paid key to start would make every stack depend on that key.

**Applied here.** The Development implementations log what they would have sent and keep it where a
test can read it. The AppHost sets each mode explicitly for each host.

**Discharges.** NF-INT-05, NF-ERR-01.

---

### PR-INT-02: Anything that moves money or sends a message happens at most once

**Principle.** A request that charges, refunds or sends carries an idempotency key the provider
honors. A handler for a redelivered event de-duplicates on a stable key built from the event, not
from when it was processed.

**Why.** Timeouts are retried, queues deliver at least once, and webhooks are resent. Without a key,
each retry is a second charge or a second text.

**Applied here.** Generate the key once per logical operation and store it with the operation's
record, so a retry reuses it. A queue handler that sends records what it sent before it acks.

**Discharges.** NF-INT-01.

---

### PR-INT-03: Verify an inbound webhook before acting on it, and answer fast

**Principle.** A webhook endpoint verifies the sender's signature before reading the payload, records
the event, and returns quickly. Work that takes longer happens after the response, or on a queue.

**Why.** An unverified webhook is an open door to fake payments and fake opt-ins. A slow one times
out at the sender and gets resent (PR-INT-02).

**Applied here.** Webhook endpoints compare signatures in constant time and log refusals with the
correlation id.

**Discharges.** NF-INT-02.

---

### PR-INT-04: Retry transient failures, and treat a failed read as "unknown", not "failed"

**Principle.** Outbound HTTP uses the standard resilience handler (retry with backoff, timeout,
circuit breaker). Code that reads state to make a decision treats a read that failed as unknown and
retries or says so, rather than concluding the state is bad.

**Why.** In the app this template came from, the first run of the deploy check failed a healthy
deploy: Azure's API returned a 503 mid-poll, and the script read that as a failed revision. Those need
different responses, and conflating them sends people hunting for an outage that doesn't exist.

**Applied here.** `AddStandardResilienceHandler()` on typed clients (ServiceDefaults). Scripts that
poll retry transient errors and report UNVERIFIED rather than FAILED when they can't read.

**Discharges.** NF-ERR-01.

---

### PR-INT-05: An outside failure never costs the primary operation its data

**Principle.** When an operation saves something and then calls an outside service, the save
stands whether or not the call works. The business service returns a result naming the outside
failure, and it's recorded for retry or follow-up.

**Why.** A customer's saved work shouldn't disappear because a text didn't send.

**Applied here.** Save first, then call; or enqueue the call and let a worker retry. The person is
told what didn't happen ("Saved. The confirmation text didn't send; we'll try again.").

**Discharges.** NF-ERR-01, NF-ERR-05.

---

### PR-INT-06: Background code awaits; it never fires and forgets

**Principle.** Code that sends a notification or calls an outside service awaits it. Nothing is
started with `_ = SomethingAsync()` or `Task.Run` and left.

**Why.** A fire-and-forget task loses its exceptions, outlives its scope (and its database context),
and is killed mid-send when the host shuts down.

**Applied here.** Long work goes on a queue instead, where it's retried and visible.

**Discharges.** NF-ERR-01.

---

### PR-INT-07: A webhook must be answered within the sender's timeout, including a cold start

**Principle.** If the web app can scale to zero, its cold start is measured against every inbound
webhook's timeout, and the plan says what happens to events that arrive while it sleeps.

**Why.** In the app this template came from, the web app slept at night to save cost, and a cold
start took about 28 seconds against a messaging provider's 15-second webhook timeout. An inbound
message that arrived while it slept was dropped and never logged, including opt-outs.

**Applied here.** Keep a minimum replica during hours when webhooks matter, or receive webhooks on
something that's always up and queue them. To check whether a missing request hit a cold start, look
for scale events in `ContainerAppSystemLogs_CL`.

**Discharges.** NF-INT-02, NF-INT-04.

---

### PR-INT-08: Honor every opt-out before every send

**Principle.** Before any message is sent, the recipient's opt-out state for that channel is checked
at the moment of sending. No administrator override exists.

**Why.** Sending to someone who said stop is a legal problem, not just a bad experience. Preference
toggles can be wrong; the opt-out record is the authority.

**Applied here.** Services that send messages go through one notification service that checks opt-out,
never the provider interface directly.

**Discharges.** NF-INT-04.

---

### PR-INT-09: Scripts that call a vendor's API send their own User-Agent

**Principle.** A script or tool that calls an outside API sets a descriptive `User-Agent`.

**Why.** Some providers sit behind bot protection that rejects requests with no user agent. In the
app this template came from, a script calling a payment provider got Cloudflare error 1010 until it
named itself.

**Applied here.** Use a generic client name for the project, never a person's contact details.

**Discharges.** None.

<!-- [opt:functions] -->
---

### PR-INT-10: Queues: their own connection, Base64 on both ends, and matching retry budgets

**Principle.** A queue trigger binds to its own named connection, not `AzureWebJobsStorage`. Every
sender writes Base64-encoded messages. The host's `maxDequeueCount` matches the handler's own attempt
budget.

**Why.** Aspire's storage emulator hands out one connection string per service, so a queue trigger
bound to the blob connection resolves the queue against the wrong host and silently never fires. A
raw-JSON message can't be decoded by the trigger, so the worker never runs and there's no
application log at all, only a growing `-poison` queue. If the host gives up before the handler, a
record is abandoned still marked in progress.

**Applied here.** In the AppHost, `.WithEnvironment("<Name>Storage", queues)` and
`Connection = "<Name>Storage"` on the trigger. Senders use
`new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 }`.

**Discharges.** NF-ERR-01.
<!-- [/opt:functions] -->

<!-- [opt:mcp] -->
---

### PR-INT-11: MCP tools are a contract: small, permissioned, and honest about what they return

**Principle.** Each MCP tool does one thing, checks the permission its screen would, returns ids and
counts with only the fields the question needs, and says when a result is capped. Tools that change
data are separate from tools that read.

**Why.** An agent trusts what a tool returns. A tool that silently caps a list at 50 produces a
confident wrong total, and one that returns whole records puts customer data in a chat transcript.

**Applied here.** Tools live in the web app's MCP folder and call Core services. Each tool's query has
a Testcontainers test (PR-DATA-05).

**Discharges.** NF-SEC-02, NF-PERF-03.
<!-- [/opt:mcp] -->
