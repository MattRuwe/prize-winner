# Writing Unit Tests That Can Fail

> Read this before writing or changing a test in `tests/PickAName.Tests/`. The rules are PR-TEST-01
> to PR-TEST-08 and PR-TEST-12 in [`../principles/testing.md`](../principles/testing.md).

A green test only tells you something if it would have gone red when the code was wrong. Most weak
tests aren't wrong. They were written to run the code and confirm it didn't throw. Then the code
broke, and they stayed green.

In the app this template came from, an audit that made every assertion check a real value found 23
serious product bugs behind a green suite, seven of them high severity.

## Running Them

While building, run only the classes that cover what you changed. The full unit run (the gate)
happens once, in the final run, ahead of E2E (PR-TEST-15).

```bash
./tools/worktree.sh verify --unit "ClassName~WidgetServiceTests"    # while building: build + these only
dotnet test tests/PickAName.Tests --no-build --filter "ClassName~WidgetServiceTests"   # the same, already built
./tools/worktree.sh verify                                          # build + every unit test: the gate
```

There is no database, so there are no integration tests and nothing here needs Docker. CI runs every
test in the CI solution except `E2ETests`, which need a running stack. A plain `dotnet test` with no
filter at the repo root would run E2E too, so always pass a filter.

## Assert the Value, Not That It Ran

Ask of every test: *if the code did the wrong thing here, would this fail?*

| Weak | Why it passes when the code is wrong | Assert this instead |
|------|--------------------------------------|---------------------|
| `Assert.IsTrue(result.Success)` | Says nothing about what was done | The state read back through the service, field by field |
| `Assert.IsNotNull(x)` | Any object passes | The contents of `x` |
| `Assert.IsTrue(list.Count > 0)` | One wrong row passes | The exact ids, and the order if the service promises one |
| `StringAssert.Contains(msg, "past")` | Any message with that word passes | The full message |
| `Assert.IsTrue(x >= 66 && x <= 67)` | Hides which value came back | `Assert.AreEqual(66.7m, x)` |
| A test body with no assertion | Passes as long as nothing throws | The observable outcome |

What "every value" means:

- **Every field the operation changes**, and then the fields that must *not* have changed.
- **Every value it returns**: contents, count, and order where the code sorts.
- **Read back before you assert.** Assert on a fresh snapshot from the service, not on the object
  you passed in: a snapshot you already hold proves nothing about what the store kept.
- **A repeat call.** Run the operation twice. State that's already right must stay right.

## Failure Paths

A refusal test that only checks `Success == false` passes when the code refuses for the wrong reason.
Assert three things:

1. The exact message (or exception type and `ParamName`).
2. **Nothing changed.** Read the state back and compare.
3. Any side effect that must not happen didn't: no email or message sent, no provider call, no audit
   row.

For anything that sends, assert what reached the Development provider, not what the log says.

Security refusals get one more check: refusals that must look the same *are* the same.

## Money, Dates and Boundaries

**Work the expected value by hand and write it as a literal**, with the arithmetic in a comment:

```csharp
// 3 days after a 3.5 in reading at 0.10 in/day the level is 3.8 in. The 5.0 in trigger is 1.2 in
// away, so 1.2 / 0.10 = 12 more days. The 7-day minimum has 7 - 3 = 4 left; the later one governs.
Assert.AreEqual(12, result.DaysUntilNext);
```

Never build the expected value with the service's formula, and don't work it out by following the
code's steps either; then the test agrees with the code by construction. In the app this template came
from, a test expected 9 days for a case that was really 12, because its comment subtracted the elapsed
days a second time, exactly as the code did. Start from the spec or plain arithmetic.

Cover the edges the code has a branch for:

- **Boundaries, both sides.** One below, exactly at, one above, for every threshold, window, limit
  and tier.
- **Money.** Zero, negative, half-cent (`MidpointRounding.AwayFromZero` versus the default to-even),
  three or more decimals, and the parts sum to the total.
- **Strings.** `null`, empty, whitespace only, padded, mixed case, and the near miss that must *not*
  match.
- **Dates.** Month end, year rollover, leap day (2028-02-29), midnight, start equal to end, UTC versus
  local `DateTimeKind`, and DST in America/Chicago (2026-03-08 has 23 hours, 2026-11-01 has 25).
- **Shape.** Empty, one, many, a duplicate, a re-entry into the state it's already in, an inactive or
  removed row, and another owner's row (another tenant's, with tenancy).

Fix time with a fake `TimeProvider` at a stated instant. A test tied to a real calendar date goes
stale, and a test that adds minutes to "now" fails in the last minutes of a business day.

## Fixtures That Make a Test Lie

Check these before you write the assertion.

| Trap | What happens | Do this |
|------|--------------|---------|
| Guessed configuration key | The service reads a different key and falls back to a default | Copy the exact key from the service |
| A fixture value already in canonical form | The conversion is never exercised. In the app this template came from, a phone number seeded already normalized let a de-duplication test pass with normalization missing, while every redelivered event texted the same person twice | Seed the messy form a person types, and assert the stored canonical value |
| `HttpContextAccessor` built early | Its context is a static `AsyncLocal`, so every accessor reads the last one built | Build each accessor right before the call it serves |
| An `HttpClient` fake keeps the request | The content is disposed after the send, so reading it later throws `ObjectDisposedException` | Copy the body bytes inside the handler |
| A lone `new() { … }` passed to `params T[]` | The type can't be inferred | Write `new TypeName { … }` |
| A name that collides with MSTest (`DelayBackoffType` and others) | Ambiguous reference | Fully qualify it |
| `Uri.ToString()` | Unescapes `%20` | Compare `AbsoluteUri` |
| `{x:C}` in an expected string | Depends on the machine's culture | Assert the digits, or pin the culture |

## The Web Host In Process

Tests that need the real app (its middleware, endpoints, cookies) start it in process with
`WebApplicationFactory<Program>`, one per test class (`[ClassInitialize]`), and put the class in
`Web/`. Nothing they start needs Docker, so they run with the unit tests in the gate and in CI.
`HealthEndpointTests` is the example. Set any configuration the app validates at startup in the
factory's configuration, never in a file the app also reads. `TestWebApp.Create()` does that, and pins the season day
to March 15 unless a test names another (CAP-07-BR-14).

## Guard Tests Can Pass on Nothing

Architecture tests in `tests/PickAName.Tests/Architecture/` scan source files or reflect over
assemblies. A wrong path, a renamed folder or a moved namespace makes the scan find nothing, and "no
violations in zero files" passes. Every guard needs:

1. **A floor.** Assert it scanned something, well below the real count.
2. **A planted violation.** Factor the detection into a method, run it over a small sample that has
   the violation, and assert it's reported. A clean sample must not be.
3. **An actionable message.** Name the file or type, the rule, the fix, and the principle ID.
4. **A pinned exemption list.** Assert its exact contents, so a silent addition fails, and that every
   entry still exists, so a stale one fails.

In the app this template came from, two guards were blind for a long time: one matched only
single-line method signatures, and one couldn't see a forbidden type used in controllers. Write
detection that parses enough to be right (reflection where possible, not a regex over one line).

## Don't Pin a Bug

If the right answer is clear and the code disagrees, the test asserts the right answer and fails;
that's the bug report. If you can't tell which side is right, don't guess: leave a `NOTE` saying
what's unresolved and cover something you're sure of. If you must pin today's behavior while a
decision is open, say so at the assertion: `// pinned pending a decision on X; not intended behavior`.

When a fix changes a number, find the tests that pinned the old one and rework the arithmetic from
scratch. Don't just flip the literal.

## Prove the Test Can Fail

For a new test that guards a fix, put the old code back and run it. It must go red.

```bash
git stash push -- src/path/To/TheFix.cs
dotnet test tests/PickAName.Tests --filter "FullyQualifiedName~TheTests"   # expect a failure
git stash pop && touch src/path/To/TheFix.cs
```

`touch` matters. Restoring a file older than the build output makes MSBuild skip the rebuild and
keep the old DLL, which shows up as tests failing "for no reason".

When the old code won't compile, simulate the defect (skip a check, drop a filter)
and confirm the test catches it. The same trick checks an existing suite: break one line on purpose
(a rounding mode, a `>=` to `>`) and see whether anything goes red.

## Comparing Tuples

`Assert.AreEqual((1, 1, 0), f.StoreCounts())` still compiles after the method starts returning four values, and only fails
when it runs. After changing what `SessionFixture.StoreCounts` returns, search the tests for every use of it; the build
won't point them out.
