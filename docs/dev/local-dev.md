# Local Development: Stacks, Worktrees and the Traps Between Them

> Read this when changing `tools/run-dev.sh`, `tools/worktree.sh` or `tools/e2e-shard.py`, or
> anything that starts, stops or finds a stack, or when a stack misbehaves, or from the Windows side
> of WSL2.

## The Short Version

```bash
./tools/worktree.sh new my-change --start   # branch + worktree + its own stack
cd ../<repo>-my-change
./tools/worktree.sh verify --unit "ClassName~MyServiceTests"   # while building: only what changed
./tools/worktree.sh verify --e2e "ClassName~MyFeatureTests"     # the final run: gate, then E2E last
./tools/worktree.sh list                    # every worktree, its stack, and whether it's up
```

Every change gets its own git worktree (a sibling folder on its own branch) and its own complete
Aspire stack: the Aspire host and dashboard and its own web app process, on its own block of ports.
There are no containers: nothing is stored, and live sessions are held in the web app's memory
(CAP-03-DEC-09). The primary checkout stays on main with its own stack. No agent runs tests against
it.

`tools/run-dev.sh` starts a stack in the foreground; `tools/worktree.sh up` starts it detached and
waits for `/health/ready`. Agents always use `worktree.sh`.

## Slots: How Stacks Stay Apart

These ports are fixed per stack: the UI, the Aspire dashboard, the OTLP endpoint and the resource
service. (`DATA_PORT_BASE` is left from the template's SQL Server and Azurite containers; nothing
binds it, and a slot still counts as taken if something else holds those ports.) Everything else
Aspire allocates ephemerally. They come in blocks of 100 ("slots"): slot N
is `BASE + N * 100` for each base in `tools/project.conf`. Slots 0-9 are for worktrees and 10-39
for the E2E shard runner, so a full E2E run never takes a slot a worktree wants.

| What two stacks would fight over | What each gets instead | Named or held by |
| --- | --- | --- |
| Files and commits | a folder and a branch | `../<repo>-<name>` |
| Live sessions | its own web app process | the instance name |
| Ports | a slot | a `flock` on `/tmp/pickaname-slot-N.lock`, which the kernel frees if the holder dies |
| Where tests point | a record of its URLs | `.aspire-instance.json` in the checkout root |
| Stop and cleanup | its own processes only | matched by program and checkout path |
| Memory | about 1 GB per running stack | `worktree.sh new` refuses past `MAX_WORKTREES` |

- The instance name defaults to the **checkout folder name**, so a worktree needs no setup.
- `run-dev.sh` claims the first free slot and records it in **`.aspire-instance.json`**
  (gitignored). A restart prefers the recorded slot, so a stack's URLs are stable. `--slot N` pins
  one instead.
- **`--stop` deliberately keeps `.aspire-instance.json`.** It is the record of which slot this
  checkout owns, and **the E2E suite reads it to find its target. Without it the suite falls back to
  its configured default, slot 0: the primary checkout's own stack, whose live sessions the suite
  resets in its first `TestInitialize`.** A stale file fails loudly with a refused connection; a
  missing one fails silently against your stack.
- **A recorded slot is not proof the stack on it is yours.** A stopped worktree keeps its record, so
  two worktrees can both say slot 0 while only one runs there. `worktree.sh` asks who holds the slot's
  lock (the `run-dev.sh` that has it open in `/proc/PID/fdinfo`, placed by the checkout its script
  lives in) and treats the slot as this worktree's only when the holder is. When another worktree
  holds it, `up` and `verify --e2e` start a stack of their own on a free slot, and `list` shows
  "(down, slot taken)". `/proc/locks` is no good for this: it hides a lock whose owner's PID doesn't
  map into the reader's PID namespace. `tools/test-worktree.sh` covers it with fake worktrees and
  temp locks (`PICKANAME_SLOT_LOCK_DIR`), so it is safe to run while other stacks are up.
- **Any stop or restart ends every live session on that stack.** Sessions are held only in the web
  app's memory, exactly as in production (CAP-03-BR-10).
- **Never hardcode a port in new code.** The AppHost reads `PICKANAME_UI_PORT` and hands every
  URL it derives downstream (`App__BaseUrl`, to the web app). Anything
  else that needs the app's address reads `.aspire-instance.json`.
- The AppHost is started with **`--no-launch-profile`**. A launch profile would hardcode one slot's
  ports; `run-dev.sh` exports `ASPNETCORE_URLS`, `DOTNET_DASHBOARD_OTLP_ENDPOINT_URL` and
  `DOTNET_RESOURCE_SERVICE_ENDPOINT_URL` for the resolved block instead. Adding a fixed port to a
  launch profile silently pins every instance back to one slot.
- With more than one AppHost up, the **Aspire MCP server sees them all.** Select this worktree's
  AppHost before listing resources or reading logs, or you will read another agent's stack.
- The dashboard login link is in the worktree's `.aspire-start.log` (`grep 'login?t='`).

## Bugs Only Many Agents Find

Running several agents and stacks on one machine turned up a class of bugs that never appear with
one developer and one terminal. Each fix is load-bearing; don't undo one.

| What happened | What changed |
| --- | --- |
| The original cleanup ran `pkill dotnet`: fine with one stack, not with six | Processes are matched by `/proc/PID/exe` and scoped to this checkout |
| Stopping the primary's stack killed shard 0 of a six-shard E2E run, because `app` is a string prefix of `app-e2e-0` | A path counts only when the checkout path is followed by `/` |
| Cleanup killed the shell that called it: `exit 144` for no visible reason. `pgrep -f` matched a shell whose command line merely *mentioned* `dotnet test` | Match the program a process runs, never words in its command line; never kill yourself or any ancestor |
| A caller that launched `setsid nohup ./tools/run-dev.sh ...` was killed, because it isn't an ancestor | The supervisor is identified by `argv` element basename `run-dev.sh` and its working directory |
| `--stop` killed the AppHost and left its `run-dev.sh` parent alive, holding the slot, which then started a *fresh* AppHost a minute later | The supervisor is killed too, matched by cwd (run-dev.sh `cd`s to its checkout root first thing) |
| The agent's 10-minute tool timeout took down all six E2E stacks | Long-lived things launch with `setsid nohup ... &`, fully detached; the agent watches the log |
| A `while pgrep -f e2e-shard.py` loop never ended: it matched itself | Watch the log for the summary line, never the process table |
| (Template, when it had containers) A second stack's SQL Server and Azurite ran with no network, and its web app quietly used the first stack's database. Aspire saves the ports it picks for persistent containers in user secrets, which every worktree shares | Those ports came from the slot (`DATA_PORT_BASE`). If a container is ever added, give it ports from the slot the same way |
| The port-slot lock leaked into MSBuild's node-reuse workers (which live ~15 minutes on purpose) and outlived the stack, so the next start drifted to another slot | `dotnet run ... {SLOT_LOCK_FD}>&-`: **any child started while the lock is held must close it** |

## Starting a Daemon Inside `$(...)` Never Returns

**A command substitution ends when the pipe reaches EOF, not when the function returns.** Every
process that inherited the write end holds it open, so capturing the output of anything that starts
a long-lived background process hangs until that process dies, which for a dev stack is never.

`verify --e2e` once did exactly this: `url="$(ensure_stack)"`, where `ensure_stack` starts the stack.
It printed `Stack ready: http://localhost:...` and then sat there forever without running a test. It
looks exactly like a slow E2E run: no error, the stack answers its health check. The tell is that
**no testhost process ever exists** and the log stops dead after "Stack ready".

- **Redirecting the daemon is not enough.** `setsid nohup ./tools/run-dev.sh >"$log" 2>&1 </dev/null &`
  still hangs: a background child inherits the *subshell's* descriptors, and the subshell was handed
  the pipe. The redirection has to be on the subshell, before the job is backgrounded:
  `( cd "$wt" && exec >"$log" 2>&1 </dev/null; setsid nohup ./tools/run-dev.sh & )`.
- **So a function that starts the stack must not return its value on stdout.** `ensure_stack` sets
  `STACK_URL`, and callers read the global. Capturing a pure reader like `instance_url` is fine.

## A Running Stack Serves the Build It Started With

A stack builds the web app (and Functions) when it starts, and nothing rebuilds them while it runs.
Change a `.razor` or `.cs` file after `up`, and the browser and E2E still see the old build. In
TurfHand a one-character markup fix "failed" two E2E runs in a row: neither fix was in what the
stack served. The rendered HTML (`outerHTML` through Playwright) showed the old markup.

`worktree.sh` checks. When a file under `src/` (not `bin`, `obj` or a dot-folder) is newer than
`.aspire-instance.json` (written at each start):

- `verify --e2e` stops the stack and starts a fresh one first, and says which file changed.
- `up` warns that the stack is serving an older build and leaves it running.

By hand: `./tools/worktree.sh down && ./tools/worktree.sh up` (this ends the stack's live sessions).

## Running the Whole E2E Suite

Every E2E test resets the stack's live sessions, so one stack runs one test at a time. `tools/e2e-shard.py`
starts as many stacks as the machine has room for (24 on 32 cores), each in its own shard worktree
(kept between runs, so the second run doesn't rebuild everything), splits the tests across them by last
run's timings, and merges the results. Every data row can go to a different shard, so the longest single
row sets the floor. The tests are built once and shared. A
shard with no results fails the run rather than counting as green.

```bash
setsid nohup ./tools/e2e-shard.py > TestResults/e2e-shard.log 2>&1 < /dev/null & disown
tail -f TestResults/e2e-shard.log        # done when it prints "E2E shard run: ..."
./tools/e2e-shard.py --dry-run           # just the split
./tools/e2e-shard.py --clean             # remove the shard worktrees (~900 MB each)
```

## Watching a Process: Read Its Output, Not the Process Table

- **`pgrep -f` matches itself.** It scans every full command line, including the shell running your
  loop. The bracket guard (`pgrep -f "e2e-[s]hard"`) works only until the plain string appears
  anywhere else in the same command.
- **`pgrep <name>` without `-f` sees only the program name, which for .NET is always `dotnet`.**
  `pgrep testhost` returns nothing while tests are visibly running.

To know whether a *run* is finished, read what it prints when it's done: `E2E shard run: ...`,
`Test Run Successful.` / `Test Run Failed.`, or `/health/ready` answering.

## Build Output That Globs Itself

**`Directory.Build.targets` at the repo root exists to prevent this. Do not remove it.** The
StaticWebAssets SDK globs `**\*.json` before `DefaultItemExcludes` has its `bin`/`obj` entries, so
each build copies the previous build's JSON files one directory deeper:
`bin/Debug/net10.0/bin/Debug/net10.0/...`, forever, until a path exceeds the OS limit and the whole
solution fails with `MSB3021`, naming an innocent file. CI is immune (clean checkouts), so only local
builds see it. The fix must be a `Remove` in `Directory.Build.targets`; an `Exclude` (or
`DefaultItemExcludes` in `Directory.Build.props`) evaluates too early. If it reappears:
`rm -rf src/*/bin/Debug/*/bin tests/*/bin/Debug/*/bin`.

## WSL2 Traps

- **"Connection reset" on the UI port from the Windows browser** is usually a stale Windows
  `netsh portproxy` rule pointing at an old WSL IP. In an admin Windows terminal:
  `netsh interface portproxy delete v4tov4 listenport=<port> listenaddress=0.0.0.0`, then restart.
- **Restarting the `ui` resource in Aspire doesn't rebind the Windows-side port.** Only a full stack
  restart does.
- **The Windows `az` CLI adds `\r` to `-o tsv` output.** Strip it (`tr -d '\r'`) before passing a
  value to another command, or the next call fails with a misleading "not found". The scripts in
  `tools/` do this; a command you type by hand doesn't.
