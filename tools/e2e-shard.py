#!/usr/bin/env python3
"""
Run the E2E suite across several Aspire instances at once.

Every E2E test resets its stack's live sessions in TestInitialize, so nothing inside one stack can run in
parallel, and the suite's time grows with every test (TurfHand's took 70-75 minutes on one
stack). The way to make it faster is more stacks: this script creates N git worktrees, starts
an isolated Aspire instance in each (own port block, own web app process), splits the
tests between them, and runs them concurrently. Six shards took TurfHand's 341 tests from 75 to 20 minutes.

Shard stacks take their port slots from SHARD_SLOTS in tools/project.conf (10-39 by default), so a
full run never takes a slot a worktree would want, and -n can't exceed the number of shard slots.

The default count follows the machine: three shards to every four cores, as many as there is memory and
slots for. No -n is needed:

    ./tools/e2e-shard.py                       # the whole suite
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
falling back to a flat estimate the first time. A data row is the unit of work: every test
resets its own stack, so a class, or one test's rows, can be split across shards. The longest single
row sets the floor on the whole run.

The tests are built once, here, and every shard runs a hard-linked copy of that build.

Agents: a full run outlives a tool call. Start it detached and watch the log for the summary line
("E2E shard run: ... passed"), never the process table (pgrep -f matches its own watcher):

    setsid nohup ./tools/e2e-shard.py > TestResults/e2e-shard.log 2>&1 < /dev/null & disown

Each shard is a whole stack: the Aspire host, its dashboard and the web app (no containers). Keep
an eye on what else is running.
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

E2E_PROJECT = Path("tests/PickAName.E2ETests")
PROJECT_CONF = Path("tools/project.conf")
TIMINGS_FILE = Path("tools/e2e-timings.json")
GB_PER_SHARD = 2                     # the stack, plus the browsers its tests open
DEFAULT_TEST_SECONDS = 12.0          # rough per-test cost before any timings exist
INSTANCE_START_TIMEOUT = 2100        # first start in a fresh worktree builds everything
START_STAGGER_SECONDS = 1            # keep N cold `dotnet build`s from starting in the same instant
TEST_RUN_TIMEOUT = 5400

SLOTS = "10-39"                      # overwritten from tools/project.conf in main()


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


def test_dll(worktree):
    return worktree / E2E_PROJECT / "bin/Debug/net10.0/PickAName.E2ETests.dll"


def discover_tests(repo, filter_expr):
    """Every test as (class, name), a data row being a test of its own: name is `Method` or
    `Method ("a",1)`. VSTest lists class names without rows and rows without class names, so ask
    for the classes first and then for each one's rows."""
    dll = test_dll(repo)
    if not dll.exists():
        sys.exit(f"Built test assembly not found at {dll}")
    out = repo / ".e2e-shard-tests.txt"
    user = [f"--TestCaseFilter:{filter_expr}"] if filter_expr else []
    run(["dotnet", "vstest", str(dll), "--ListFullyQualifiedTests", f"--ListTestsTargetPath:{out}"] + user, cwd=repo)
    methods = {l.strip() for l in out.read_text().splitlines() if l.strip()}
    out.unlink(missing_ok=True)

    def rows(cls):
        both = f"FullyQualifiedName~{cls}." + (f"&({filter_expr})" if filter_expr else "")
        listed = run(["dotnet", "vstest", str(dll), "--ListTests", f"--TestCaseFilter:{both}"], cwd=repo).stdout
        names = [l.strip() for l in listed.splitlines() if l.startswith("    ")]
        return [(cls, n) for n in names if f"{cls}.{n.split(' (', 1)[0]}" in methods]

    classes = sorted({m.rsplit(".", 1)[0] for m in methods})
    with ThreadPoolExecutor(max_workers=8) as ex:
        tests = [t for found in ex.map(rows, classes) for t in found]
    missing = methods - {f"{cls}.{name.split(' (', 1)[0]}" for cls, name in tests}
    if missing:
        sys.exit(f"Listed but not found by class: {', '.join(sorted(missing))}")
    return tests


# --------------------------------------------------------------------------- balancing

def load_timings(repo):
    path = repo / TIMINGS_FILE
    if not path.exists():
        return {}
    try:
        return json.loads(path.read_text())
    except (json.JSONDecodeError, OSError):
        return {}


def test_weights(tests, timings):
    """Seconds per test, as recorded last time. A new row weighs what its method's other rows took."""
    by_method = {}
    for name, seconds in timings.items():
        by_method.setdefault(name.split(" (", 1)[0], []).append(seconds)

    def weight(cls, name):
        known = by_method.get(f"{cls}.{name.split(' (', 1)[0]}")
        return timings.get(f"{cls}.{name}", max(known) if known else DEFAULT_TEST_SECONDS)

    return {t: weight(*t) for t in tests}


def partition(tests, weights, n):
    """Longest-processing-time-first greedy bin packing. Optimal enough at this scale, and it
    keeps the slowest test from landing on an already-loaded shard."""
    bins = [[] for _ in range(n)]
    loads = [0.0] * n
    for test in sorted(tests, key=lambda t: -weights[t]):
        i = loads.index(min(loads))
        bins[i].append(test)
        loads[i] += weights[test]
    return bins, loads


def shard_filter(tests):
    # Exact matches on both: a name alone can be in two classes, and "contains" would let one method's
    # name also select a longer one. The caller's filter was already applied when the tests were listed.
    def escaped(name):
        return re.sub(r"([\\()&|=!~])", r"\\\1", name)

    return "|".join(f"(FullyQualifiedName={cls}.{name.split(' (', 1)[0]}&Name={escaped(name)})" for cls, name in tests)


def share_test_build(repo, worktree):
    """The shard's tests are this tree's, so it needs no build of its own. Hard links, since the
    Playwright driver makes the folder large."""
    source, target = test_dll(repo).parent, test_dll(worktree).parent
    shutil.rmtree(target, ignore_errors=True)
    target.parent.mkdir(parents=True, exist_ok=True)
    run(["cp", "-al", str(source), str(target)])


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
    # vstest and not `dotnet test`, which passes the filter through MSBuild, where a row's quotes and
    # parentheses don't survive.
    cmd = ["dotnet", "vstest", os.path.relpath(test_dll(worktree), cwd),
           f"--TestCaseFilter:{filter_expr}",
           "--logger:console;verbosity=normal",
           f"--logger:trx;LogFileName={trx}",
           f"--ResultsDirectory:{os.path.relpath(results_dir, cwd)}"]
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
    ap.add_argument("-n", "--shards", type=int, default=0, help="number of parallel shards (default: what the machine has room for)")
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

    if not args.shards:
        room = int(os.sysconf("SC_AVPHYS_PAGES") * os.sysconf("SC_PAGE_SIZE") / 2**30)
        try:
            room = int(re.search(r"MemAvailable:\s+(\d+)", Path("/proc/meminfo").read_text()).group(1)) // 2**20
        except (OSError, AttributeError):
            pass
        args.shards = max(1, min(max_shards, (os.cpu_count() or 4) * 3 // 4, room // GB_PER_SHARD))
    if args.shards < 1:
        sys.exit("--shards must be at least 1")
    if args.shards > max_shards:
        sys.exit(f"--shards {args.shards} is more than the {max_shards} shard slots "
                 f"(SHARD_SLOTS={SLOTS} in tools/project.conf)")
    if args.shards > 4:
        log(f"[WARN] {args.shards} shards means {args.shards} full stacks — roughly "
            f"{args.shards * GB_PER_SHARD} GB of RAM. Ctrl+C now if that is more than this box has.", C_YELLOW)

    build_e2e(repo)
    log("[2/6] Enumerating tests...", C_CYAN)
    tests = discover_tests(repo, args.filter)
    log(f"       {len(tests)} tests across {len({cls for cls, _ in tests})} classes")
    if not tests:
        sys.exit("No tests match.")
    # A shard with nothing to run would get an empty filter, which runs everything.
    args.shards = min(args.shards, len(tests))

    timings = load_timings(repo)
    weights = test_weights(tests, timings)
    source = "recorded durations" if timings else f"a flat {DEFAULT_TEST_SECONDS:.0f}s/test estimate"
    bins, loads = partition(tests, weights, args.shards)

    log(f"[3/6] Split across {args.shards} shards (balanced on {source}):", C_CYAN)
    for i, (b, load) in enumerate(zip(bins, loads)):
        log(f"       shard {i}: {len(b):>3} tests, ~{load/60:.1f} min")
    if not timings:
        log("       (first run — the split evens out once tools/e2e-timings.json exists)", C_DIM)
    if args.dry_run:
        for i, b in enumerate(bins):
            log(f"\nshard {i}:")
            for t in sorted(b):
                log(f"  {t[0].rsplit('.', 1)[-1]}.{t[1]} (~{weights[t]:.0f}s)", C_DIM)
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
            share_test_build(repo, wt)
            worktrees.append(wt)

        def bring_up(i):
            # Cold restores and builds starting in the same instant just queue behind each other on disk.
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
                                 shard_filter(bins[i]), results_dir, test_logs[i], i)
                       for i in range(args.shards)]
            reported = time.time()
            while not all(f.done() for f in futures):
                time.sleep(1)
                if time.time() - reported < 30:
                    continue
                reported = time.time()
                parts = []
                for i, p in enumerate(test_logs):
                    done, failed = count_progress(p)
                    mark = f" {C_RED}({failed} failed){C_OFF}" if failed else ""
                    parts.append(f"s{i} {done}/{len(bins[i])}{mark}")
                log(f"       [{int(time.time() - started_at) // 60:>3}m] " + "  ".join(parts), C_DIM)
            outcomes = [f.result() for f in futures]

        elapsed = time.time() - started_at
    finally:
        teardown()

    # A shard whose test process died (killed, out of memory) writes no .trx at all, so counting
    # only what the .trx files hold called that run green with nothing tested. So a shard is
    # incomplete when it left no .trx, exited nonzero with no failure to show, or recorded fewer
    # or more results than the tests it was given.
    all_results, all_durations, incomplete = [], {}, []
    for i, (code, trx) in enumerate(outcomes):
        r, d = parse_trx(trx)
        all_results.extend(r)
        all_durations.update(d)
        shard_failed = any(o == "Failed" for _, o, _ in r)
        if not trx.exists() or (code != 0 and not shard_failed) or len(r) != len(bins[i]):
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
        f"in {int(elapsed) // 60}m {int(elapsed) % 60:02d}s{C_OFF}")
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
