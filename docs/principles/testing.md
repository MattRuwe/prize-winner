# Testing (TEST)

Owner: the product owner

Which tier tests what, how a test proves anything, fixtures, evidence, and flake policy. The how-to,
with every trap, is in [`../dev/unit-tests.md`](../dev/unit-tests.md) and
[`../dev/e2e-tests.md`](../dev/e2e-tests.md).

| Tier | Tool | What it proves | When it runs |
|------|------|----------------|--------------|
| Unit | MSTest, `FakeTimeProvider` | Rules and calculations, with values worked by hand from the spec | Targeted while building; all of them in the final run, every `land`, every CI run |
| Web host | MSTest, `WebApplicationFactory<Program>` in process | Middleware, endpoints, cookies and startup, against the real app with no Docker | With the unit tests |
| Architecture (guard) | MSTest, reflection and source scans | Rules the build enforces (layering, escaping, one replica) | With the unit tests |
| End-to-end | Playwright against the worktree's Aspire stack | The screen reaches the service, the value persists, empty and refused states render | The feature's class before landing; the full suite sharded on request |

---

### PR-TEST-01: Tests come from the spec, not the code

**Principle.** A test's expected value comes from the spec or from plain arithmetic, written as a
literal with the arithmetic in a comment. It's never computed with the code's own formula or by
following the code's own steps.

**Why.** An agent that reads the code to work out the answer always agrees with the code. In the app
this template came from, an audit that made every assertion check a real value found 23 serious
product bugs behind a green suite, seven of them high severity: no lockout on failed passwords, and a
quote conversion that added two prices and billed the sum on every later job. One test expected a
next date 9 days out when the right answer was 12; its comment subtracted the elapsed days a second
time, exactly as the code did, so the test and the bug agreed for as long as the bug lived.

**Applied here.** Plans name each unit test by the acceptance criterion it proves. When a fix changes
a number, rework the arithmetic in every test that pinned the old one; don't just flip the literal.

**Discharges.** None directly; every requirement's acceptance criterion depends on it.

---

### PR-TEST-02: Assert every value the operation changes or returns, from a fresh read

**Principle.** A test asserts each field the operation changed, the fields that must not have
changed, and every value it returned (contents, count, and order where it promises one), reading
back through a fresh context. No test without an assertion, and no assertion that only says it ran.

**Why.** `Assert.IsTrue(result.Success)`, `IsNotNull`, `Count > 0` and a bare `StringAssert.Contains`
all pass when the code does the wrong thing. In a unit test the service and the test share one change
tracker, so reading through the same context proves nothing about what was saved.

**Applied here.** `context.ChangeTracker.Clear()` then `AsNoTracking()`, or a fresh-context factory,
before asserting. Run the operation twice where repeat calls are possible.

**Discharges.** NF-ERR-04.

---

### PR-TEST-03: A failure path asserts the exact reason, that nothing was saved, and that nothing was sent

**Principle.** A refusal test asserts the exact message (or exception type and `ParamName`), that no
row changed, and that any side effect that must not happen didn't: no provider call, no notification,
no audit row. Refusals that must look alike are asserted identical.

**Why.** `Success == false` passes when the code refuses for the wrong reason. A "suppressed send"
test that never checks the fake provider passes while the message goes out.

**Applied here.** Assert against what reached the Development provider, not the log. For sign-in,
assert the same message for unknown email, wrong password, deactivated and locked, and no session
cookie (NF-SEC-08).

**Discharges.** NF-SEC-08, NF-INT-04, NF-ERR-04.

---

### PR-TEST-04: Cover every edge the code has a branch for

**Principle.** Where the code branches, the tests cover: one below, at and one above each boundary;
null, empty, whitespace, padded and mixed-case strings, and the near miss that must not match; zero,
negative, half-cent and three-decimal money, and parts that sum to the total; month end, year
rollover, leap day, midnight, start equal to end, and the DST days; empty, one, many, a duplicate, a
repeat, an inactive row, and another owner's row.

**Why.** Nobody writes the daylight-saving test unless a checklist asks for it. A fixture already in
the canonical form never exercises the conversion: in the app this template came from, a
de-duplication test seeded a phone number already normalized, so it passed with normalization
missing, while every redelivered event texted the same person twice, under a test named
`NotifiesEachRecipientOnce`.

**Applied here.** Seed the messy form a person types. DST in America/Chicago: 2026-03-08 has 23 hours,
2026-11-01 has 25. Build time-based fixtures from a fixed instant through `TimeProvider`, never from
a real calendar date.

**Discharges.** NF-TZ-03, NF-DATA-04, NF-DATA-05.

---

### PR-TEST-05: Don't pin a bug

**Principle.** When the right answer is clear and the code disagrees, the test asserts the right
answer and fails. When it isn't clear, leave a `NOTE` saying what's unresolved and assert something
you're sure of. If today's behavior must be pinned while a decision is open, say so in a comment at
the assertion.

**Why.** A test that pins wrong behavior reads as the spec to the next agent, and the bug becomes a
requirement.

**Applied here.** A failing test for a real bug is a bug report; raise it, don't flip the literal.

**Discharges.** None.

---

### PR-TEST-06: Prove a new test can fail

**Principle.** A test that guards a fix is run against the old code and goes red before it's
trusted. Touch the restored file afterward.

**Why.** A test that can't fail proves nothing. MSBuild decides what to rebuild by file time, so
restoring an older file can leave the old DLL in place, and tests then fail "for no reason".

**Applied here.** `git stash push -- <file>`, run the test, `git stash pop && touch <file>`. When the
old code won't compile, simulate the defect instead (load through a second context, drop a filter).

**Discharges.** None.

---

### PR-TEST-07: Name tests and cite IDs, so a red test says which promise broke

**Principle.** Unit test methods are named for what they prove and cite the acceptance criterion or
business rule ID in a comment (`// AC-12-03`). Code that implements a rule cites it the same way
(`/// CAP-12-BR-04`).

**Why.** A failing test named for `AC-12-03` tells you which promise the code broke without reading
it. In the app this template came from, about half the criteria were cited in a test, and nothing
checked the citations; that's the next thing to automate.

**Applied here.** The plan's checklist names each test and the IDs it covers. Reviews check that new
rules are cited.

**Discharges.** None.

---

### PR-TEST-08: Test anything that depends on SQL Server against SQL Server (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-TEST-09: A feature with a screen ships E2E tests in the same change

**Principle.** A change that adds or changes a user-facing surface ships E2E tests that prove three
things: the screen reaches the service, the value persists across a reload, and the empty and refused
states render. Rules belong in unit tests; E2E isn't a full matrix.

**Why.** Forty green unit tests look identical to a working feature until someone opens the page. In
the app this template came from, a capability shipped with 22 green unit tests and two screen bugs
that only appeared against real data: 144 of 148 records said "Assign a crew" when they had one.

**Applied here.** A test class under `tests/PickAName.E2ETests/Tests/`, a page object under
`PageObjects/`, and `./tools/worktree.sh verify --e2e "ClassName~YourTests"` in the final run
(PR-TEST-15).
Reasons that count for skipping: the change has no surface (a job, a calculation already
unit-tested), it is only static content (PR-TEST-17), the surface is the mobile app, or the stakeholder says to skip it. "The unit tests pass"
isn't one.

**Discharges.** NF-ERR-04.

---

### PR-TEST-10: A flaky test is a missing wait

**Principle.** E2E tests wait for the thing they expect, with Playwright `Expect` assertions that
retry. They never assert on a read taken right after an action, never sleep, and never swallow a
timeout. A page-object action confirms its own effect before returning.

**Why.** Every change in Blazor Server is a round trip over one WebSocket that Playwright can't see,
so `NetworkIdle` goes quiet while the circuit is still working, and a read right after a click
usually gets the previous render. In the app this template came from, twelve tests failed in a
sharded run and ten passed alone; fixing them uncovered about 280 more with the same shape. None was
bad luck.

**Applied here.** `Assertions.Expect(locator).ToHaveTextAsync(...)` and friends; `Expect*Async` beside
every `Get*Async` on a page object; `ActAndAwaitChangeAsync` for actions; locate by role, label or
`data-testid`, never by an HTML `value` attribute; a 15-second default expect timeout, raised per call
only where the work is longer, with a comment. Before calling a failure flaky, re-run it alone: a pass
means a missing wait, a fail means a real defect.

**Discharges.** None.

---

### PR-TEST-11: Seed your own precondition; never scan and skip

**Principle.** An E2E test creates the data it needs through a test-only seed endpoint. It never
looks for suitable data and calls `Assert.Inconclusive` when there's none.

**Why.** A test that skips reports green on exactly the runs where it checked nothing. In the app
this template came from, one did that for months, depending on which classes happened to share its
shard.

**Applied here.** Add a `POST /api/test/seed-<thing>` endpoint to `Endpoints/TestEndpoints.cs`
(Development only, checked again inside the handler) and a helper method in the E2E fixtures, and call
it in the test.

**Discharges.** None.

---

### PR-TEST-12: A guard test proves it looked and that it can catch something

**Principle.** Every architecture test asserts a floor on how much it scanned, runs its detection
over a planted violation that it must report and a clean sample it must not, fails with a message
naming the file, the rule and the fix, and pins its exemption list exactly (no silent additions, no
stale entries).

**Why.** A wrong path or a renamed folder makes a scan find nothing, and "no violations in zero files"
passes. In the app this template came from, two guards were blind for a long time: one matched only
single-line method signatures, and one couldn't see the context factory in controllers.

**Applied here.** `tests/PickAName.Tests/Architecture/`. Each guard points its failure message at
the principle ID and the guide section that explains it.

**Discharges.** None.

---

### PR-TEST-13: Turn a rule an agent might skip into a guard test

**Principle.** A principle that matters most, and that can be checked mechanically, is also a test
that fails the build.

**Why.** Prose rules are good, and an agent under time pressure still misses one. A guard can't be
missed.

**Applied here.** These run in `tests/PickAName.Tests/Architecture/`:

- `HtmlEscapingGuardTests` (PR-SEC-08)
- `ProjectReferenceTests` (PR-ARCH-01, PR-ARCH-09)
- `SingleInstanceTests` (PR-OPS-11; CAP-03 plan A2): the web app never runs more than one replica,
  because live sessions are in one process's memory
- `LookStylesGuardTests` (CAP-07-BR-01; session-looks plan A2): every look has a label, a picture and
  a full set of styles

Add these as the codebase grows, each the first time its rule has something to check:

- `InterfaceLayeringTests` (PR-ARCH-02): components call services, never the session store
- A CI filter coverage test (PR-DEL-10): every project is in `PickAName.CI.slnf`

The template's database and permission guards (`DbContextPerOperationTests`, `DecimalPrecisionTests`,
`RouteAuthorizationSnapshotTests`, `E2EResetCoverageTests`) were removed with the database (CAP-03
plan A20). Add one whenever a review finds the same mistake twice.

**Discharges.** None.

---

### PR-TEST-14: E2E owns its stack and resets it before every test

**Principle.** E2E runs only against the worktree's own stack, never the primary checkout's. Every
test resets the stack first, and the reset clears everything the app keeps between requests.

**Why.** Aimed at the primary checkout, the reset ends the developer's live sessions. A piece of
in-memory state the reset doesn't clear lets one test see another's leftovers, which fails in the
suite and passes alone, and looks like a missing wait.

**Applied here.** The E2E suite finds its target in `.aspire-instance.json`. The reset is
`POST /api/test/reset-sessions` (`Endpoints/TestEndpoints.cs`, Development only), called from
`Fixtures/StackReset.cs` before every test; from CAP-03 Phase 2 it clears the session store. Anything
new a feature keeps in memory is cleared there too. `curl` the reset endpoint first when every test
fails at once.

**Discharges.** None.

---

### PR-TEST-15: Targeted runs while building; one final run at the end, E2E last

**Principle.** While building, run only the tests that cover what you just changed: their unit test
classes with `verify --unit`. No
full unit run and no E2E while iterating; write the E2E tests, but leave them for the end. When the
work is built and the diff is read, the main agent makes **one final run**, cheapest first: the
build, every unit test (the gate), then the change's E2E classes last.
When the final run fails, fix it and rerun only what failed, plus the unit tests for any code the
fix touched. `land` runs the full unit gate again only when its rebase changed the code (PR-DEL-02);
when `main` hasn't moved, the final run already covered it. The full E2E suite runs sharded,
detached, and only on request.

**Why.** Test time adds up fast. A full unit run after every edit, and E2E (a stack restart, then a
reset per test) run by the builder and again by the main agent, multiplied the time a phase
took without catching anything the one final run doesn't. Running the cheap tests first means an E2E
run never waits on a failure a unit test would have found in seconds.

**Applied here.**

```bash
./tools/worktree.sh verify --unit "ClassName~InvoiceServiceTests|ClassName~InvoiceRulesTests"    # while building
./tools/worktree.sh verify --e2e "ClassName~InvoiceTests"                                        # the final run
./tools/worktree.sh verify --no-unit --e2e "ClassName~InvoiceTests"                              # rerun what failed
```

The `builder` agent is held to the targeted runs by a PreToolUse hook in its definition
(`tools/builder-test-guard.py`) refuses a bare `verify`, any `--e2e`, `e2e-shard.py` and a
`dotnet test` with no filter or on the E2E project. It reads only the builder's commands; the main
agent's final run is untouched. Claude Code skips a project agent's hooks until the folder's
workspace trust is accepted. A final run that may take more than ten minutes runs detached and is
watched through its log (PR-AI-15). Full suite: `setsid nohup ./tools/e2e-shard.py > <log> 2>&1 < /dev/null & disown`.

**Discharges.** None.

---

### PR-TEST-16: A fake proves the call site; test the real emitter once

**Principle.** Tests that use a fake telemetry, notification or provider service prove only that the
call was made. One test per emitter exercises the real implementation and asserts what actually
reached the log or the provider.

**Why.** In the app this template came from, every activity event's property bag reached the logs
as the literal text `System.Collections.Generic.Dictionary` for the whole life of the feature,
because every per-feature test asserted against a fake.

**Applied here.** The emission test captures the real logging scope. A test exercising the real
emitter starts an `Activity`, because the emitter refuses to write without a correlation id.

**Discharges.** NF-INT-03, NF-ACT-01.

---

### PR-TEST-17: Don't test static content

**Principle.** Static content (PR-PROD-13) gets no tests of any kind: no unit, integration or E2E test checks a page's fixed words,
headings, lists, pictures or their order.

**Why.** A test that repeats the copy fails every time the copy is meant to change and catches nothing a look at the page
wouldn't. On a project built from this template, moving one section of a page broke tests in two classes with nothing wrong on
the page (2026-12-16).

**Applied here.** Test what the page does: who can open it, which version a visitor gets, where a link leads, what shows only in some
states. Find elements by `data-testid` and assert the version or the address, not the sentence. After a static change, build,
then look at the page at desktop and phone widths. PR-TEST-09 doesn't apply to a change that is only static content.

**Discharges.** None.
