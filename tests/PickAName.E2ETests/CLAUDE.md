# End-to-End Tests

> Loaded when you work in this folder. The full guide is [`docs/dev/e2e-tests.md`](../../docs/dev/e2e-tests.md).

**Every test wipes the database of the stack it runs against.** Run E2E only against your own
worktree's stack, never the primary checkout's (it holds the developer's data). The suite finds its
stack through `.aspire-instance.json` in the worktree root; `E2E_BASE_URL` overrides it.

**E2E runs last**: write these tests while building, run them in the final run after every unit
test passes, and after a fix rerun only the class that failed (PR-TEST-15).

```bash
./tools/worktree.sh up                                         # this worktree's stack
./tools/worktree.sh verify --e2e "ClassName~AuthenticationTests"            # the final run: the gate, then this
./tools/worktree.sh verify --no-unit --e2e "ClassName~AuthenticationTests"  # rerun after a fix
dotnet test --filter "ClassName~AuthenticationTests" --logger "console;verbosity=normal"
setsid nohup ./tools/e2e-shard.py -n 6 > <scratchpad>/e2e.log 2>&1 < /dev/null & disown   # the full suite
```

Launch anything longer than a few minutes detached, as above, and watch its log: the agent's shell
kills a command after ten minutes, and the stacks it started go with it.

## Writing a test

- Derive from `PlaywrightTestBase`. It resets the database and opens a fresh browser per test.
- Drive pages through page objects in `PageObjects/`, and find elements by `data-testid`.
  Give anything a test drives a `data-testid`.
- **Assert with `Expect(...)`**, which waits. Every change in Blazor Server is a round trip over the
  circuit's WebSocket that Playwright cannot see; reading a value and comparing it races that round
  trip, and the test fails in the suite but passes alone.
- Call `WaitForCircuitAsync()` after navigating to an interactive page, before typing: the page is
  prerendered, and keystrokes before the circuit attaches are lost.
- Sign in with `new LoginPage(Page).SignInAsAsync(TestUsers.AdminEmail)`. The seeded accounts are in
  `Fixtures/TestUsers.cs`.
- A test seeds what it needs on top of the reset; it never depends on another test's leftovers.
- Name it for the acceptance criterion it proves: `AC_02_06_AMemberIsRefusedTheUserDirectory`.

What E2E is for: the screen reaches the service, the value survives a reload, and the empty and
refused states render. The rules themselves belong in unit tests.
