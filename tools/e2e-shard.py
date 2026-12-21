#!/usr/bin/env python3
"""
Run the E2E suite across several Aspire instances at once.

Every E2E test resets the database in TestInitialize, so nothing inside one stack can run in
parallel, and the suite's time grows with every test (TurfHand's took 70-75 minutes on one
stack). The way to make it faster is more stacks: this script creates N git worktrees, starts
an isolated Aspire instance in each (own port block, own SQL Server, own Azurite), splits the
test classes between them, and runs them concurrently. Six shards took TurfHand's 341 tests from 75 to 20 minutes.

Shard stacks take their port slots from SHARD_SLOTS in tools/project.conf (10-15 by default), so a
full run never takes a slot a worktree would want, and -n can't exceed the number of shard slots.

Six shards is the standard full-suite run and the default, so no -n is needed:

    ./tools/e2e-shard.py                       # 6 hosts, the whole suite
    ./tools/e2e-shard.py -n 4                  # fewer, when the box is busy
    ./tools/e2e-shard.py --filter "TestCategory=Critical"
    ./tools/e2e-shard.py --dry-run             # just show the split
    ./tools/e2e-shard.py --keep                # leave the instances up afterwards
    ./tools/e2e-shard.py --clean               # delete the shard worktrees when done

Shard worktrees are reused between runs — that is what keeps the second run from paying for a
full rebuild — at roughly 900 MB of build output each. --clean removes them.

Uncommitted work is carried into each worktree (tracked changes as a patch, untracked
non-ignored files by copy), so you are testing what is in your tree, not what is at HEAD.

Balancing uses per-test durations recorded from the previous run (tools/e2e-timings.json),
falling back to a flat estimate the first time. Classes are the unit of work — a class cannot
be split across shards, so the longest class sets the floor on the whole run. At 6 shards over
~50 classes each host carries about eight, and going wider buys progressively less.

Agents: a full run outlives a tool call. Start it detached and watch the log for the summary line
("E2E shard run: ... passed"), never the process table (pgrep -f matches its own watcher):

    setsid nohup ./tools/e2e-shard.py > TestResults/e2e-shard.log 2>&1 < /dev/null & disown

Each shard is a whole stack: SQL Server, Azurite, the UI and the Functions container. Budget
roughly 3 GB of RAM per shard — 6 shards is ~18 GB — and keep an eye on what else is running.
"""

import argparse
import json
import os
import re
import shutil
import signal
import subprocess
import sys
import time
import urllib.error
import urllib.request
import xml.etree.ElementTree as ET
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

E2E_PROJECT = Path("tests/TemplateApp.E2ETests")
PROJECT_CONF = Path("tools/project.conf")
TIMINGS_FILE = Path("tools/e2e-timings.json")
DEFAULT_TEST_SECONDS = 12.0          # rough per-test cost before any timings exist
INSTANCE_START_TIMEOUT = 2100        # first start in a fresh worktree builds everything
START_STAGGER_SECONDS = 20           # keep N cold `dotnet build`s from thrashing the box at once
TEST_RUN_TIMEOUT = 5400

SLOTS = "10-15"                      # overwritten from tools/project.conf in main()


def read_conf(repo, key, default):
    try:
        for line in (repo / PROJECT_CONF).read_text().splitlines():
            m = re.match(rf'^{key}="?([^"#]*?)"?\s*(#.*)?$', line.strip())
            if m:
                return m.group(1).strip()
    except OSError:
        pass
    return default


C_DIM, C_BOLD, C_RED, C_GREEN, C_YELLOW, C_CYAN, C_OFF = (
    "\033[90m", "\033[1m", "\033[31m", "\033[32m", "\033[33m", "\033[36m", "\033[0m")


def log(msg, color=""):
    print(f"{color}{msg}{C_OFF}", flush=True)


def run(cmd, cwd=None, env=None, check=True, capture=True):
    return subprocess.run(cmd, cwd=cwd, env=env, check=check,
                          capture_output=capture, text=True)


# --------------------------------------------------------------------------- discovery

def build_e2e(repo):
    log("[1/6] Building the E2E project to enumerate tests...", C_CYAN)
    run(["dotnet", "build", str(E2E_PROJECT), "-v", "q", "--nologo"], cwd=repo)


def discover_tests(repo, filter_expr):
    """Fully qualified test names. `dotnet test --list-tests` prints method names only, which
    cannot be mapped back to a class, so go through vstest's --ListFullyQualifiedTests."""
    dll = repo / E2E_PROJECT / "bin/Debug/net10.0/TemplateApp.E2ETests.dll"
    if not dll.exists():
        sys.exit(f"Built test assembly not found at {dll}")
    out = repo / ".e2e-shard-tests.txt"
    cmd = ["dotnet", "vstest", str(dll), "--ListFullyQualifiedTests",
           f"--ListTestsTargetPath:{out}"]
    if filter_expr:
        cmd.append(f"--TestCaseFilter:{filter_expr}")
    run(cmd, cwd=repo)
    names = [l.strip() for l in out.read_text().splitlines() if l.strip()]
    out.unlink(missing_ok=True)
    return names


def group_by_class(fqns):
    classes = {}
    for fqn in fqns:
        cls = fqn.rsplit(".", 1)[0]
        classes.setdefault(cls, []).append(fqn)
    return classes


# --------------------------------------------------------------------------- balancing

def load_timings(repo):
    path = repo / TIMINGS_FILE
    if not path.exists():
        return {}
    try:
        return json.loads(path.read_text())
    except (json.JSONDecodeError, OSError):
        return {}


def class_weights(classes, timings):
    weights = {}
    for cls, tests in classes.items():
        weights[cls] = sum(timings.get(t, DEFAULT_TEST_SECONDS) for t in tests)
    return weights


def partition(classes, weights, n):
    """Longest-processing-time-first greedy bin packing. Optimal enough at this scale, and it
    keeps the slowest class from landing on an already-loaded shard."""
    bins = [[] for _ in range(n)]
    loads = [0.0] * n
    for cls in sorted(classes, key=lambda c: -weights[c]):
        i = loads.index(min(loads))
        bins[i].append(cls)
        loads[i] += weights[cls]
    return bins, loads


def shard_filter(class_names, user_filter):
    # `~` is "contains", so append the dot that separates class from method — without it
    # FooTests would also select FooTestsExtended.
    expr = "|".join(f"FullyQualifiedName~{c}." for c in class_names)
    if not user_filter:
        return expr
    # Sharding is class-level, but the caller's filter may select only some tests within a
    # class. AND them together or the shard quietly runs the tests the filter excluded.
    return f"({expr})&({user_filter})"


# --------------------------------------------------------------------------- worktrees

def prepare_worktree(repo, path, head_sha, fresh):
    """Create (or reuse) a worktree and make it match the working tree, uncommitted work
    included — otherwise a shard silently tests HEAD while you are debugging a local change."""
    if fresh and path.exists():
        subprocess.run(["git", "worktree", "remove", "--force", str(path)],
                       cwd=repo, capture_output=True, text=True)
    if not path.exists():
        run(["git", "worktree", "add", "--detach", str(path), head_sha], cwd=repo)
    else:
        # reset tracked files; `clean -fd` leaves ignored paths alone, so bin/obj survive and
        # the shard does not pay for a full rebuild every run.
        run(["git", "reset", "--hard", head_sha], cwd=path)
        run(["git", "clean", "-fd"], cwd=path)

    patch = run(["git", "diff", "--binary", "HEAD"], cwd=repo).stdout
    if patch.strip():
        subprocess.run(["git", "apply", "--binary", "-"], cwd=path, input=patch,
                       text=True, check=True)

    untracked = run(["git", "ls-files", "--others", "--exclude-standard"], cwd=repo).stdout
    for rel in (l for l in untracked.splitlines() if l.strip()):
        src, dst = repo / rel, path / rel
        if src.is_file():
            dst.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(src, dst)
    return path


# --------------------------------------------------------------------------- instances

def read_instance_url(worktree):
    f = worktree / ".aspire-instance.json"
    try:
        return json.loads(f.read_text()).get("uiUrl")
    except (OSError, json.JSONDecodeError):
        return None


def http_ok(url, timeout=8):
    try:
        with urllib.request.urlopen(url, timeout=timeout) as r:
            return r.status == 200
    except (urllib.error.URLError, OSError, TimeoutError):
        return False


def start_instance(worktree, log_path):
    """Start the stack detached and wait until it serves /health/ready."""
    marker = worktree / ".aspire-instance.json"
    before = marker.stat().st_mtime if marker.exists() else 0

    handle = open(log_path, "w")
    proc = subprocess.Popen(["./tools/run-dev.sh", "--slots", SLOTS], cwd=worktree, stdout=handle,
                            stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL,
                            start_new_session=True)

    deadline = time.time() + INSTANCE_START_TIMEOUT
    url = None
    while time.time() < deadline:
        if proc.poll() is not None:
            raise RuntimeError(f"run-dev.sh exited early (code {proc.returncode}); see {log_path}")
        if url is None:
            if marker.exists() and marker.stat().st_mtime > before:
                url = read_instance_url(worktree)
        elif http_ok(f"{url}/health/ready"):
            return proc, url
        time.sleep(5)
    raise RuntimeError(f"instance at {worktree.name} was not ready in "
                       f"{INSTANCE_START_TIMEOUT}s; see {log_path}")


def stop_instance(worktree):
    subprocess.run(["./tools/run-dev.sh", "--stop"], cwd=worktree, capture_output=True, text=True)


# --------------------------------------------------------------------------- test runs

# Skipped has to be counted too. Without it a shard holding a skipped test plateaus one short
# of its total and sits there until the others finish — which reads exactly like a hang.
PROGRESS_RE = re.compile(r"^\s+(Passed|Failed|Skipped)\s")


def count_progress(log_path):
    done = failed = 0
    try:
        with open(log_path, errors="replace") as f:
            for line in f:
                m = PROGRESS_RE.match(line)
                if m:
                    done += 1
                    if m.group(1) == "Failed":
                        failed += 1
    except OSError:
        pass
    return done, failed


def run_shard(worktree, base_url, filter_expr, results_dir, log_path, index):
    env = dict(os.environ, E2E_BASE_URL=base_url)
    trx = f"shard-{index}.trx"
    cwd = worktree / E2E_PROJECT
    # Relative, not absolute. The results live in the launching worktree, and run-dev.sh --stop
    # there treats any dotnet process whose command line holds that worktree's absolute path as
    # its own. With the absolute path here, stopping the launching worktree's stack killed this
    # shard's test run partway through.
    cmd = ["dotnet", "test", "--filter", filter_expr,
           "--logger", "console;verbosity=normal",
           "--logger", f"trx;LogFileName={trx}",
           "--results-directory", os.path.relpath(results_dir, cwd)]
    with open(log_path, "w") as out:
        proc = subprocess.run(cmd, cwd=cwd, env=env,
                              stdout=out, stderr=subprocess.STDOUT,
                              text=True, timeout=TEST_RUN_TIMEOUT)
    return proc.returncode, results_dir / trx


def parse_trx(path):
    """Returns (results, durations). results is a list of (name, outcome, message)."""
    ns = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
    results, durations = [], {}
    if not path.exists():
        return results, durations
    root = ET.parse(path).getroot()

    # className is on TestMethod, not on the result, so build the id -> class map first. The
    # class is what makes a name comparable to the FQNs used for sharding and timings.
    class_of = {}
    for d in root.findall(".//t:TestDefinitions/t:UnitTest", ns):
        m = d.find("t:TestMethod", ns)
        if m is not None:
            class_of[d.get("id")] = m.get("className", "")
    for r in root.findall(".//t:Results/t:UnitTestResult", ns):
        name = r.get("testName", "")
        outcome = r.get("outcome", "")
        cls = class_of.get(r.get("testId"), "")
        fqn = f"{cls}.{name}" if cls else name
        message = r.findtext("t:Output/t:ErrorInfo/t:Message", default="", namespaces=ns)
        results.append((fqn, outcome, (message or "").strip().splitlines()[:1]))
        d = r.get("duration")
        if d:
            try:
                h, m_, s = d.split(":")
                durations[fqn] = int(h) * 3600 + int(m_) * 60 + float(s)
            except ValueError:
                pass
    return results, durations


# --------------------------------------------------------------------------- main

def main():
    ap = argparse.ArgumentParser(description="Run the E2E suite across several Aspire instances.")
    ap.add_argument("-n", "--shards", type=int, default=6, help="number of parallel shards (default 6)")
    ap.add_argument("--filter", default="", help="VSTest filter applied before sharding, e.g. TestCategory=Critical")
    ap.add_argument("--worktree-root", default="", help="where shard worktrees live (default: alongside the repo)")
    ap.add_argument("--keep", action="store_true", help="leave the instances running afterwards")
    ap.add_argument("--fresh", action="store_true", help="recreate the shard worktrees from scratch")
    ap.add_argument("--dry-run", action="store_true", help="show the split and exit")
    ap.add_argument("--clean", action="store_true",
                    help="stop and delete the shard worktrees (~900 MB each), then exit")
    args = ap.parse_args()

    repo = Path(run(["git", "rev-parse", "--show-toplevel"]).stdout.strip())
    os.chdir(repo)
    global SLOTS
    SLOTS = read_conf(repo, "SHARD_SLOTS", SLOTS)
    first, last = (int(x) for x in SLOTS.split("-"))
    max_shards = last - first + 1
    prefix = f"{repo.name}-e2e-"
    head_sha = run(["git", "rev-parse", "HEAD"], cwd=repo).stdout.strip()
    root = Path(args.worktree_root).resolve() if args.worktree_root else repo.parent

    if args.clean:
        removed = 0
        for path in sorted(root.glob(f"{prefix}*")):
            if not path.is_dir():
                continue
            log(f"Stopping and removing {path.name}...", C_CYAN)
            stop_instance(path)
            subprocess.run(["git", "worktree", "remove", "--force", str(path)],
                           cwd=repo, capture_output=True, text=True)
            removed += 1
        log(f"Removed {removed} shard worktree(s)." if removed else "No shard worktrees found.",
            C_GREEN)
        return 0

    if args.shards < 1:
        sys.exit("--shards must be at least 1")
    if args.shards > max_shards:
        sys.exit(f"--shards {args.shards} is more than the {max_shards} shard slots "
                 f"(SHARD_SLOTS={SLOTS} in tools/project.conf)")
    if args.shards > 4:
        log(f"[WARN] {args.shards} shards means {args.shards} full stacks — roughly "
            f"{args.shards * 3} GB of RAM. Ctrl+C now if that is more than this box has.", C_YELLOW)

    build_e2e(repo)
    log("[2/6] Enumerating tests...", C_CYAN)
    tests = discover_tests(repo, args.filter)
    classes = group_by_class(tests)
    log(f"       {len(tests)} tests across {len(classes)} classes")

    timings = load_timings(repo)
    weights = class_weights(classes, timings)
    source = "recorded durations" if timings else f"a flat {DEFAULT_TEST_SECONDS:.0f}s/test estimate"
    bins, loads = partition(classes, weights, args.shards)

    log(f"[3/6] Split across {args.shards} shards (balanced on {source}):", C_CYAN)
    for i, (b, load) in enumerate(zip(bins, loads)):
        count = sum(len(classes[c]) for c in b)
        log(f"       shard {i}: {len(b):>2} classes, {count:>3} tests, ~{load/60:.0f} min")
    if not timings:
        log("       (first run — the split evens out once tools/e2e-timings.json exists)", C_DIM)
    if args.dry_run:
        for i, b in enumerate(bins):
            log(f"\nshard {i}:")
            for c in sorted(b):
                log(f"  {c.rsplit('.', 1)[-1]} ({len(classes[c])})", C_DIM)
        return 0

    results_dir = repo / "TestResults" / "shards"
    results_dir.mkdir(parents=True, exist_ok=True)
    worktrees, procs = [], []

    def teardown():
        if args.keep:
            log("\n[KEEP] Instances left running:", C_YELLOW)
            for wt in worktrees:
                log(f"       {wt.name}: {read_instance_url(wt)}")
            return
        log("\n[6/6] Stopping shard instances...", C_CYAN)
        with ThreadPoolExecutor(max_workers=len(worktrees) or 1) as ex:
            list(ex.map(stop_instance, worktrees))

    def on_sigint(_sig, _frm):
        log("\nInterrupted — stopping shard instances.", C_YELLOW)
        for wt in worktrees:
            stop_instance(wt)
        sys.exit(130)
    signal.signal(signal.SIGINT, on_sigint)

    try:
        log(f"[4/6] Preparing {args.shards} worktrees and starting their stacks...", C_CYAN)
        for i in range(args.shards):
            wt = prepare_worktree(repo, root / f"{prefix}{i}", head_sha, args.fresh)
            worktrees.append(wt)

        def bring_up(i):
            # Four cold restores plus four Docker builds starting in the same instant just
            # queue behind each other on disk. Staggering costs nothing and steadies startup.
            time.sleep(i * START_STAGGER_SECONDS)
            path = results_dir / f"instance-{i}.log"
            proc, url = start_instance(worktrees[i], path)
            log(f"       shard {i}: {url}  ({worktrees[i].name})", C_GREEN)
            return proc, url

        with ThreadPoolExecutor(max_workers=args.shards) as ex:
            started = list(ex.map(bring_up, range(args.shards)))
        procs = [p for p, _ in started]
        urls = [u for _, u in started]

        log(f"[5/6] Running {len(tests)} tests across {args.shards} shards...", C_CYAN)
        started_at = time.time()
        test_logs = [results_dir / f"shard-{i}.log" for i in range(args.shards)]

        with ThreadPoolExecutor(max_workers=args.shards) as ex:
            futures = [ex.submit(run_shard, worktrees[i], urls[i],
                                 shard_filter(bins[i], args.filter), results_dir, test_logs[i], i)
                       for i in range(args.shards)]
            while not all(f.done() for f in futures):
                time.sleep(30)
                parts = []
                for i, p in enumerate(test_logs):
                    done, failed = count_progress(p)
                    total = sum(len(classes[c]) for c in bins[i])
                    mark = f" {C_RED}({failed} failed){C_OFF}" if failed else ""
                    parts.append(f"s{i} {done}/{total}{mark}")
                log(f"       [{int(time.time() - started_at) // 60:>3}m] " + "  ".join(parts), C_DIM)
            outcomes = [f.result() for f in futures]

        elapsed = time.time() - started_at
    finally:
        teardown()

    # A shard whose test process died (killed, out of memory) writes no .trx at all, so counting
    # only what the .trx files hold called that run green with nothing tested. A result count is
    # no check either: the enumeration above includes Integration tests the run then filters out.
    # So a shard is incomplete when it left no .trx, or exited nonzero with no failure to show.
    all_results, all_durations, incomplete = [], {}, []
    for i, (code, trx) in enumerate(outcomes):
        r, d = parse_trx(trx)
        all_results.extend(r)
        all_durations.update(d)
        shard_failed = any(o == "Failed" for _, o, _ in r)
        if not trx.exists() or (code != 0 and not shard_failed):
            incomplete.append(f"shard {i}: exit code {code}, {len(r)} results recorded; see {test_logs[i]}")

    if all_durations:
        merged = dict(load_timings(repo))
        merged.update(all_durations)
        (repo / TIMINGS_FILE).write_text(json.dumps(merged, indent=1, sort_keys=True))

    passed = sum(1 for _, o, _ in all_results if o == "Passed")
    failed = [(n, m) for n, o, m in all_results if o == "Failed"]
    skipped = sum(1 for _, o, _ in all_results if o not in ("Passed", "Failed"))

    log("\n" + "=" * 72)
    log(f"{C_BOLD}E2E shard run: {passed} passed, {len(failed)} failed, {skipped} skipped "
        f"in {elapsed/60:.0f}m{C_OFF}")
    log(f"Logs and .trx files: {results_dir}")
    if failed:
        log(f"\n{C_RED}Failures:{C_OFF}")
        for name, message in failed:
            log(f"  {name}")
            if message:
                log(f"      {message[0][:160]}", C_DIM)
        return 1
    if incomplete:
        log(f"\n{C_RED}Incomplete — these shards did not finish:{C_OFF}")
        for line in incomplete:
            log(f"  {line}")
        return 1
    log(f"{C_GREEN}All green.{C_OFF}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
