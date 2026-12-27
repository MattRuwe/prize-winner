# E2E Tests: Running, Writing and Debugging

> Read this before writing, changing or running a test in `tests/PickAName.E2ETests/`. The rules
> are PR-TEST-09 to PR-TEST-11 and PR-TEST-14 in
> [`../principles/testing.md`](../principles/testing.md).

The E2E suite drives the real app with Playwright (MSTest) against a full Aspire stack: the web app
(there are no containers). Every test clears the stack's live sessions first.

## What E2E Is For

A feature with a user-facing surface ships with E2E tests that cover what unit tests structurally
can't see:

1. **The screen reaches the service.** Forty green unit tests look like a working feature until
   someone opens the page.
2. **It survives a reload.** Change something, reload, and assert the value came back, not that the
   control re-rendered.
3. **The empty and refused states render.** These are the states a happy-path test is least likely
   to produce, and where the wrong branch shows the wrong message.

The rules themselves belong in unit tests, which are cheaper and sharper. Write the E2E tests in the
same change as the feature: a test class under `Tests/`, a page object under `PageObjects/`.

Reasons not to, that count: the change has no surface (a background job, a calculation already
unit-tested); the surface is the mobile app; or the stakeholder says to skip it. "The unit
tests pass" isn't one.

## Running

**E2E runs last.** Write the tests while building, but run them in the final run, after the build
and every unit test pass (PR-TEST-15). When one fails there, fix it and rerun only that class with
`verify --no-unit --e2e "ClassName~..."` (or `--unit` with the tests for code the fix touched).

**Always from a feature worktree, against that worktree's stack.** The suite finds its target by
walking up from the test binary to the `.aspire-instance.json` that `run-dev.sh` writes. Never aim it
at the primary checkout's stack: the first `TestInitialize` ends the developer's live sessions.

```bash
./tools/worktree.sh verify --e2e "ClassName~WidgetTests"     # the gate, then E2E; restarts a stale stack
./tools/worktree.sh verify --no-unit --e2e "ClassName~WidgetTests"   # rerun after a fix: E2E only
cd tests/PickAName.E2ETests
dotnet test --filter "ClassName~WidgetTests" --logger "console;verbosity=normal"
```

**Always pass the per-test logger.** Without it, `dotnet test` prints nothing for a passing test, so
the output looks exactly like a hang. Don't use `--output Detailed`: on VSTest, `--output` is the
build output folder, and it builds a stray copy of the solution at the repo root.

**The full suite runs sharded and detached:**

```bash
setsid nohup ./tools/e2e-shard.py > <scratchpad>/e2e-run.log 2>&1 < /dev/null & disown
```

The agent's shell kills commands at ten minutes, background ones included, which takes every shard's
stack down with it. Watch the log for the summary line, not the process. Each shard gets its own
worktree and stack; budget about 1 GB of memory per shard. A shard that dies with no results fails the
run.

**Before you run, the stack must be healthy.** Check with the Aspire MCP (`select_apphost` first if
more than one is up, then `list_resources`): the web app `Running`. Then check the reset itself:

```bash
curl -s -X POST "$(jq -r .uiUrl .aspire-instance.json)/api/test/reset-sessions" -w "\nHTTP=%{http_code}\n"
```

A `500` there means every test will fail, whatever else is right.

**Nothing else may touch the stack while the suite runs.** Another E2E run against the same stack,
browsing the app yourself, a `rebuild` of the `ui` resource, or a `dotnet build` of the E2E project
will each corrupt the run. The symptom isn't a clean failure: a session that vanishes mid-test, or
one test seeing another's.

**A running stack serves the build it started with.** After changing a `.razor` or `.cs` file, the
stack still serves the old build until it restarts. `verify --e2e` restarts a stale stack;
`dotnet test` by hand doesn't.

## Flakiness Is a Missing Wait

A test that fails in the full suite and passes alone lost a race it was always running. Every state
change in Blazor Server is a round trip over one WebSocket: click, server handler, render diff, DOM
patch. Nothing in Playwright observes that cycle.

- **`NetworkIdle` can't see this app.** It counts HTTP requests; SignalR messages on an open socket
  are invisible to it, so it goes quiet while the circuit is still working.
- **Playwright waits on actions and on `Expect` assertions, never on reads.** `TextContentAsync`,
  `IsVisibleAsync`, `InputValueAsync`, `CountAsync` and `Page.Url` sample whatever is there right
  now, which after an action is usually the previous render.
- **The URL changes before the page does.** Blazor updates the address bar, then renders the new
  page a beat later. After a URL wait, also wait for content only the destination renders.

In the app this template came from, a sharded run failed 12 tests and ten passed alone; fixing them
uncovered about 280 more of the same shape. None of them was bad luck.

**Before calling anything flaky, re-run the failing test alone.** A pass means a missing wait; find
it. A failure means a real defect.

## Writing a Test That Won't Race

**1. Never assert on a read taken right after an action.**

```csharp
// Races: samples the old status under load
await _page.ClickCompleteAsync();
var status = await _page.GetStatusAsync();
Assert.AreEqual("Completed", status);

// Retries until true, or fails with the real state
await _page.ClickCompleteAsync();
await _page.ExpectStatusAsync("Completed");     // Assertions.Expect(locator).ToHaveTextAsync(...)
```

Use `Assertions.Expect(locator)` (`ToHaveTextAsync`, `ToBeVisibleAsync`, `ToHaveCountAsync`,
`ToHaveValueAsync`, `ToBeEnabledAsync`, `Not…`) or a page-object `Expect*Async` built on it. When you
add a `Get*Async` to a page object, add the matching `Expect*Async` beside it. A `Get*Async` is for a
value that has already settled.

**2. A page-object action confirms its own effect before it returns.** Wrap it so it captures an
observed element, runs the action, and returns only once that element changed. That repairs every
caller at once. **No action ends in `Task.Delay`.** Keep the "expecting a refusal" variant of an
action separate from the happy path, because an action that waits for a change correctly times out
when the change is refused.

**3. Locators must survive the interactive re-render.** Blazor prerenders static HTML, then the
circuit attaches and re-renders. `input[value='…']` matches the HTML attribute, which only the
prerendered markup carries; after the swap it stops matching at any timeout. Locate by role, label or
`data-testid`, and assert values with `ToHaveValueAsync`. Give anything a test drives a
`data-testid`.

**4. A generic locator can match the page you just left.** `.mud-table-row`, `.mud-dialog` and
`.mud-popover-open` match whatever is on screen. Wait for something only the destination renders
before addressing a shared class.

**5. Budgets are for the work, and the default is 15 seconds.** The base test class sets
`Assertions.SetDefaultExpectTimeout(15000)`, because Playwright's 5 seconds is sized for a page that
re-renders in the browser. Raise it per call only where the work is genuinely longer, with a comment
saying what the work is. **If a budget has been raised twice and the test still times out, it isn't a
budget problem**; reproduce on one idle stack.

**6. Never swallow a timeout.** `try { await WaitFor…(); } catch (TimeoutException) { }` moves a
failure; the test dies later somewhere unrelated.

**7. Seed your own precondition.** Never scan for suitable data and call `Assert.Inconclusive`: that
reports green on exactly the runs where it checked nothing. Add a `POST /api/test/seed-<thing>`
endpoint to `Endpoints/TestEndpoints.cs` (Development only) and call it.

**8. Prove it under load.** A test passing alone proves it works on an idle box, which the sharded run
never provides. Run its class beside the classes it will share a shard with.

## Shared Components Break Label-Based Locators

`GetByLabel("…")` fails with `strict mode violation: … resolved to 2 elements` as soon as a component
added to a page reuses a label already on it. The failure names the locator, not the component, and
the test that breaks is usually one nobody touched. When adding a shared component to a form, check
the host page for every label it introduces; if any collide, give the host's fields a `data-testid`
and use it. Don't rename what people read to suit a test.

## A Click That Reaches Nothing

You click and nothing happens, with no server trace. First, establish whether the circuit is dead:

1. The browser console shows `WebSocket connected to ws://…/_blazor?id=…` and no disconnect.
2. The element carries a `_bl_<guid>` attribute, Blazor's event marker.
3. Another control on the same page responds.

If all three hold, the click never became one. Two known causes:

- **The click landed before the circuit attached.** Prerendered markup is visible and clickable while
  the page is still inert, and a click in that window is swallowed with no error. `DOMContentLoaded`
  fires during prerender. Wait for the circuit before the first interaction, and for a click whose
  only job is to open something, click again if it didn't open, a bounded number of times.
- **Playwright's synthesized click didn't reach a MudButton.** Seen through the Playwright MCP: the
  button wasn't disabled, `elementFromPoint` resolved inside it, it had its `_bl_` marker, and the
  click produced no request. A native `element.click()` through `browser_evaluate` worked at once.
  Watch the circuit's traffic to tell "the click never fired" from "the call failed", and confirm
  outcomes through a test endpoint rather than the DOM.

## Cutting the Circuit Off

To test what a page does when the server can't be reached (CAP-03-WARN-05), the circuit's WebSocket
has to close and every reconnect has to fail. `Fixtures/CircuitConnection.cs` does it, and lets the
page back with `RestoreAsync()`: an init script keeps a handle to each `/_blazor` WebSocket the page opens, the test closes it
from inside the page with code 4000 (SignalR treats any code but 1000 as a lost connection), and
`Page.RouteAsync` aborts every `/_blazor` HTTP request, which stops the negotiate step that starts
every reconnect and the long-polling fallback. Install both before `GotoAsync`.

Two things that look right and don't work:

- `Page.RouteWebSocketAsync` with `ConnectToServer`: in Playwright for .NET 1.51, when a routed socket
  closes, the client throws `KeyNotFoundException` in `WebSocketRoute.OnMessage` and the whole
  Playwright connection dies. Browsers also refuse close code 1011 from script (only 1000 and
  3000-4999).
- `Context.SetOfflineAsync(true)`: Chromium's offline mode leaves an open WebSocket alone, so the
  circuit never notices.

The reconnect dialog opens with `showModal()`, so the page behind it is inert: assert the warning is
visible, click with `Force` to try anyway, then confirm through a test endpoint that nothing reached
the server.

Restore promptly. Blazor 10 retries 10 times at once, then every 5 seconds for 10 more, then every 30
seconds; restored within about 50 seconds of the drop, the page reconnects within about 5.

A circuit that has reconnected can't then be paused and resumed: `Blazor.resumeCircuit()` fails with
"Invocation canceled due to the underlying connection being closed", on any page (checked 2026-12-22,
.NET 10.0.16). A test that needs both pauses and resumes first, then drops and restores.

## A Failure Only Playwright Sees May Be Anti-Abuse Throttling

An automated browser repeating a flow at machine speed trips bot checks, captchas and fraud scoring
that a real person never hits: 401s from the challenge platform, a widget that never produces a token,
a placeholder with no iframe. Before shipping a fix based only on a Playwright failure against one of
these, have a person try it in a real browser (PR-AI-17). A later success proves nothing.

## The Reset Clears the Session Store

`POST /api/test/reset-sessions` (Development only, `Endpoints/TestEndpoints.cs`) puts the stack back
to its starting state; `Fixtures/StackReset.cs` calls it before every test (PR-TEST-14). Nothing is
stored, so the reset is the in-memory session store and nothing else: from CAP-03 Phase 2 it clears
every live session, and with them the wrong-code counts (CAP-04-BR-16), so a test that uses them up
doesn't make the next one wait. It also clears the pinned season day; the base class then pins March 15, a
spring day with no holiday, so Spring is the default look, and a test that needs another day calls `TestApi.SetSeasonDayAsync` (CAP-07-BR-14). Anything new a feature keeps in memory between requests gets cleared here
too, or one test sees another's leftovers.

## Checking a UI Change by Hand

After a UI change, use the Playwright MCP against your worktree's stack: navigate, interact, take a
screenshot, and `browser_resize` to 375 and 768 wide. There is no sign-in. Don't browse a stack while
its suite is running.
