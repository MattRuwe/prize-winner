# Load test: a full session (CAP-04 plan A18)

`PickAName.LoadTest` fills one session with N phones (500 by default, CAP-03-CFG-02) and times how
long each entry takes to reach the names on the host's screen (the name board). It runs everything in one process on one
machine, so every time it reports is on one clock:

1. One Chromium browser holds the host: it opens `/new`, picks the look (`--look`), creates a session
   that keeps disconnected entrants, and keeps the host screen open. It shrinks the QR
   code first, so the name board is showing. The host page reports each name the first time it appears in
   `nameboard.currentNames()`, through an exposed function.
2. Phones are pages spread over a few more Chromium browsers (`--browsers`, 4 by default), each
   limited to a few renderer processes (`--renderers`). Every phone browser has one context for all
   its pages; after each page's circuit has started the tool clears that context's cookies, so the
   next page is issued a fresh cookie and is a new device. Images, fonts and other hosts are blocked.
3. Each phone enters `load-1` ... `load-500` as soon as its form shows, and holds its circuit open.

It reports the 50th and 95th percentile and the maximum time from **Join Session** to the name on the
host, entries that never arrived, console errors from any phone (a failed render batch, a dropped
circuit), phones whose connection is down at the end, and this machine's memory. It stops adding
phones before this machine runs short (`--min-free-mb`) and says how many it reached.

**Pass** (plan A18): all N phones entered, every entry on the host, the 95th percentile within
2,000 ms, no console errors, no phone disconnected, and, read by hand from the Azure portal for the
run's window, the container's CPU under 80% and memory under 75% of 1 GiB. With `--draw`, also: the
draw lands within 5,000 ms of the press (the 3-second reveal plus the 2 seconds CAP-05-BR-07 allows)
and the look's names highlight the winner shown, among all N. The exit code is 0 only when this
machine's side passed.

## Running it

From the repository root, once per machine, download the Chromium build Playwright drives (no
PowerShell needed; it is the same as `playwright.ps1 install chromium`):

```bash
dotnet run --project tools/load/PickAName.LoadTest -- install
```

On a fresh Linux machine, `install --with-deps` also installs the system libraries Chromium needs
(it runs `apt` as root).

Then, against the Azure address (or a local stack, `.aspire-instance.json`'s `uiUrl`):

```bash
dotnet run --project tools/load/PickAName.LoadTest -- --url https://<azure address> --phones 500 --draw
```

| Option | Default | |
|---|---|---|
| `--phones <n>` | 500 | Phones to enter |
| `--look <look>` | `warp-speed` | The session's look, as in `data-look`: `name-stickers`, `game-show` and so on (CAP-07) |
| `--min-free-mb <n>` | 2048 | Stop adding phones when this machine has less free memory (Linux and WSL; elsewhere it can't tell) |
| `--browsers <n>` | 4 | Chromium browsers the phones are spread over |
| `--renderers <n>` | 4 | Renderer processes per phone browser |
| `--hold-seconds <n>` | 60 | Keep every page open this long after the entries, for the server's metrics |
| `--headed` | off | Show the browser windows |
| `--draw` | off | After the entries, press **Show Winner** and time the press to the winner on the host's screen (CAP-05 plan Phase 4) |

The last line gives the run's window in UTC for the portal.

## The machine it needs

Measured on the first run (2026-12-22, a 32-core Linux workstation, against a local Development
stack): 500 phones took about 6.5 GB of this machine's memory (about 13 MB a phone) and 27 seconds;
entry to host was p50 221 ms, p95 360 ms, max 446 ms. So a machine with 16 GB of memory and 8 cores
should reach 500. The plan's earlier estimate (about 32 GB) assumed a browser context per phone.

Measured per look on 2026-12-26 (the same kind of run, a local Development stack, 500 phones, `--draw`).
Classic was the look Warp speed replaced, which drew every name on a canvas on every frame; its rows are kept as
history. All 500 entries arrived in every run. "Draw" is the press to the winner, with a limit of 5,000 ms:

| Look | Entry p50 | p95 | Max | Draw | Memory a phone |
|---|---|---|---|---|---|
| Classic, run 1 | 289 ms | 607 ms | 703 ms | 5,112 ms (over) | about 15 MB |
| Classic, run 2 | 297 ms | 565 ms | 727 ms | 5,502 ms (over) | about 18 MB |
| Classic, run 3 | 290 ms | 565 ms | 709 ms | 4,960 ms | about 15 MB |
| Game show, run 1 | 924 ms | 1,659 ms | 2,000 ms | 3,886 ms | about 30 MB |
| Game show, run 2 | 941 ms | 1,571 ms | 2,065 ms | 3,893 ms | about 28 MB |

A phone in Game show takes about 30 MB, so allow about 15 GB for 500. Warp speed hasn't been measured here yet.

The host must have a browser to itself: on an earlier run with the host and the phones in one
browser, the host's old canvas (500 names on every frame) and some phones shared a renderer process,
it ran at 100% of a core, and entries stalled after about 100 phones.

If the operator's machine can't reach 500, the fallback is `.github/workflows/load-test.yml`, run by
hand on one GitHub-hosted larger runner (a few dollars a run, billed per minute). The repository owner
has to create that runner first (Settings, Actions, Runners, a Linux larger runner with 16 cores) and
pass its label as the `runner` input.

## Reading the server's side

The tool doesn't sign in to Azure. For the run's window (the last line of its output):

1. In the Azure portal, open the resource group, then the web container app.
2. **Monitoring, Metrics**: add `CPU Usage` and `Memory Working Set Bytes`, aggregation Max, and set the
   time range to the run's window (UTC). The replica has 0.5 vCPU and 1 GiB
   (`infra/modules/web-app.bicep`), so pass means CPU under 0.4 cores and memory under 768 MiB.
3. Or, in Application Insights, **Performance counters** for the same window.

If it fails, the fix is a size change in `infra/modules/web-app.bicep`, with its cost put to the
stakeholder first (PR-BIZ-04).

## Why it stays out of the solution and CI

It drives a running site, usually production's Azure address, and nothing in CI should start that.
It references no project in this repository, so no change under `src/` can break its build. It is not
in `PickAName.slnx` or `PickAName.CI.slnf`, `tools/**` isn't in the deploy workflow's paths, and
`./tools/worktree.sh verify` doesn't build it.

It is built by hand instead, which `dotnet run` above does. Adding it to `verify` would add its
build to every verify to guard against the one change that can break it, a change to the Playwright
pin in `Directory.Packages.props` (it shares the central package versions and
`Directory.Build.props`, so warnings are errors here too). Whoever changes that pin builds this tool:

```bash
dotnet build tools/load/PickAName.LoadTest
```
