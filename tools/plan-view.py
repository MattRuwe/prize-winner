#!/usr/bin/env python3
"""The plan view: a page that shows the stakeholder a plan and how far along it is.

The plan in docs/plans/ is the record and the tracker. This script renders it, with its flow item,
into one HTML page that the agent publishes as an Artifact, so the stakeholder can read the whole
plan and watch its checklist fill in without opening the repo. The page is generated, never edited:
change the plan, then render and publish again. docs/dev/plan-view.md says when and how.

Usage:
    tools/plan-view.py <slug> --out <file.html>     the item's plan, found in the item's worktree
                                                    (or the primary checkout when it has none)
    tools/plan-view.py --plan <path> --out <file>   any plan file, with no flow item

It prints the checklist counts, which the agent can pass on in a line ("12 of 30 done").
Standard library only.
"""

import argparse
import datetime
import html
import json
import os
import re
import subprocess
import sys

TOOLS = os.path.dirname(os.path.abspath(__file__))
CHECK = re.compile(r"^\s*[-*+] \[([ xX])\]\s+(.*)$")
HEADING = re.compile(r"^(#{1,6})\s+(.+?)\s*#*\s*$")
ACTIVITY_LINES = 8
UP_NEXT_LINES = 8


def die(msg):
    print(f"plan-view: {msg}", file=sys.stderr)
    sys.exit(1)


def git(*args, cwd=None):
    r = subprocess.run(["git", *args], cwd=cwd, capture_output=True, text=True)
    return r.stdout.strip() if r.returncode == 0 else ""


def read_item(slug):
    """The flow item's header fields and its history lines, from `flow.sh show`."""
    r = subprocess.run([os.path.join(TOOLS, "flow.sh"), "show", slug], capture_output=True, text=True)
    if r.returncode != 0:
        die(r.stderr.strip() or f"no open item '{slug}'")
    fields, log, in_header = {}, [], True
    for line in r.stdout.splitlines():
        if in_header:
            if line == "---":
                in_header = False
                continue
            key, sep, value = line.partition(": ")
            if sep:
                fields[key] = value.strip()
            elif line.endswith(":"):
                fields[line[:-1]] = ""
        elif line.startswith("- "):
            log.append(line[2:])
    return fields, log


def find_plan(fields):
    plan = fields.get("plan", "")
    if not plan:
        die("the item has no plan yet (tools/flow.sh set <slug> plan=docs/plans/<name>-implementation.md)")
    if os.path.isabs(plan):
        return plan
    roots = []
    if fields.get("worktree"):
        roots.append(fields["worktree"])
    common = git("rev-parse", "--path-format=absolute", "--git-common-dir")
    if common:
        roots.append(os.path.dirname(common))
    for root in roots:
        path = os.path.join(root, plan)
        if os.path.isfile(path):
            return path
    die(f"can't find {plan} in {' or '.join(roots) or 'this repository'}")


def checklist(md):
    """Group the plan's - [ ] items: by phase under "## Phases", by section everywhere else.

    Returns the groups and the markdown with an anchor before each group's heading, so the page can
    link a group to its place in the plan.
    """
    groups, out = [], []
    h2, current, in_fence = None, None, False

    def group_for(name, line_index):
        if not groups or groups[-1]["name"] != name:
            groups.append({"name": name, "anchor": f"g{len(groups) + 1}", "items": [], "line": line_index})
        return groups[-1]

    lines = md.splitlines()
    heading_at = {}  # line index of the heading each group starts under
    for i, line in enumerate(lines):
        if line.lstrip().startswith(("```", "~~~")):
            in_fence = not in_fence
            continue
        if in_fence:
            continue
        m = HEADING.match(line)
        if m:
            level, text = len(m.group(1)), m.group(2).strip()
            if level <= 2:
                h2, current = text, None
                heading_at[text] = i
            elif level == 3:
                in_phases = h2 is not None and h2.lower().startswith("phases")
                current = text if in_phases else None
                if in_phases:
                    heading_at[text] = i
            continue
        m = CHECK.match(line)
        if m:
            name = current or h2 or "Plan"
            g = group_for(name, heading_at.get(name))
            g["items"].append({"done": m.group(1) != " ", "text": m.group(2).strip()})

    anchors = {g["line"]: g["anchor"] for g in groups if g["line"] is not None}
    for i, line in enumerate(lines):
        if i in anchors:
            out.append(f'<a id="{anchors[i]}"></a>')
            out.append("")
        out.append(line)
    for g in groups:
        g.pop("line")
        g["done"] = sum(1 for it in g["items"] if it["done"])
        g["total"] = len(g["items"])
    return groups, "\n".join(out)


def current_group(groups, phase):
    """The group the work is on: the item's phase n/m when it names one, else the first unfinished."""
    m = re.match(r"^(\d+)/\d+$", phase or "")
    if m:
        pattern = re.compile(rf"^phase\s+{m.group(1)}\b", re.I)
        for g in groups:
            if pattern.match(g["name"]):
                return g["anchor"]
    for g in groups:
        if g["done"] < g["total"]:
            return g["anchor"]
    return None


def plan_title(md, path):
    for line in md.splitlines():
        m = HEADING.match(line)
        if m and len(m.group(1)) == 1:
            name = re.sub(r"^implementation plan\s*[—:-]+\s*", "", m.group(2).strip(), flags=re.I)
            return name, f"{name} plan"
    name = os.path.splitext(os.path.basename(path))[0]
    return name, f"{name} plan"


def main():
    ap = argparse.ArgumentParser(description="Render a plan into its plan view page.")
    ap.add_argument("slug", nargs="?", help="the flow item")
    ap.add_argument("--plan", help="a plan file to render instead of the item's")
    ap.add_argument("--out", required=True, help="where to write the page (publish it from there)")
    args = ap.parse_args()
    if not args.slug and not args.plan:
        ap.error("give a flow item slug or --plan <path>")

    fields, log = ({}, [])
    if args.slug:
        fields, log = read_item(args.slug)
    path = os.path.abspath(args.plan) if args.plan else find_plan(fields)
    if not os.path.isfile(path):
        die(f"no such plan: {path}")
    with open(path, encoding="utf-8") as f:
        md = f.read()

    md = re.sub(r"<!--.*?-->\n?", "", md, flags=re.S)  # TEMPLATE notes and optional-component markers
    name, title = plan_title(md, path)
    groups, md = checklist(md)
    done = sum(g["done"] for g in groups)
    total = sum(g["total"] for g in groups)

    plan_dir = os.path.dirname(path)
    rel = os.path.relpath(path, git("rev-parse", "--show-toplevel", cwd=plan_dir) or plan_dir)
    data = {
        "name": name,
        "slug": args.slug or "",
        "type": fields.get("type", ""),
        "stage": fields.get("stage", ""),
        "phase": fields.get("phase", ""),
        "next": fields.get("next", ""),
        "planPath": rel,
        "branch": git("rev-parse", "--abbrev-ref", "HEAD", cwd=plan_dir),
        "commit": git("rev-parse", "--short", "HEAD", cwd=plan_dir),
        "uncommitted": bool(git("status", "--porcelain", "--", path, cwd=plan_dir)),
        "generated": datetime.datetime.now().strftime("%Y-%m-%d %H:%M"),
        "done": done,
        "total": total,
        "current": current_group(groups, fields.get("phase", "")),
        "groups": groups,
        "activity": list(reversed(log[-ACTIVITY_LINES:])),
        "upNext": UP_NEXT_LINES,
        "markdown": md,
    }
    # Escaping every "<" keeps "</script>" and "<!--" in the plan from ending the data block early.
    payload = json.dumps(data).replace("<", "\\u003c")
    page = PAGE.replace("__TITLE__", html.escape(title)).replace("__DATA__", payload)

    out = os.path.abspath(args.out)
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with open(out, "w", encoding="utf-8") as f:
        f.write(page)

    print(f"Plan view written to {out}")
    print(f"{name}: {done} of {total} checklist items done")
    for g in groups:
        mark = "  <- current" if g["anchor"] == data["current"] else ""
        print(f"  {g['name']}: {g['done']}/{g['total']}{mark}")


# The page. The Artifact publish wraps it in <!doctype html><head>...<body>, so it starts at <title>.
PAGE = r"""<title>__TITLE__</title>
<meta name="claude:viewport-fit-sides" content="cover">
<link rel="preconnect" href="https://fonts.googleapis.com">
<link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=IBM+Plex+Mono:wght@400;500&family=IBM+Plex+Sans:wght@400;500;600;700&display=swap">
<style>
/* Layout: a status band (where the work is, overall progress), then the plan itself beside a
   sticky rail of checklist progress, up next and recent activity; one column on a phone. */
:root {
  --bg: #f5f7fa; --surface: #ffffff; --fg: #1a2230; --muted: #586477; --line: #dce2ea;
  --accent: #2c5a88; --accent-soft: #e2ebf5; --done: #2e7650; --done-soft: #e0f0e6;
  --todo: #b9c1cc; --code-bg: #edf0f4; --band: #e9eef4;
  --font-body: "IBM Plex Sans", system-ui, -apple-system, "Segoe UI", sans-serif;
  --font-mono: "IBM Plex Mono", ui-monospace, "SFMono-Regular", Menlo, Consolas, monospace;
}
@media (prefers-color-scheme: dark) { :root:not([data-theme="light"]) {
  --bg: #11151b; --surface: #182029; --fg: #e2e7ee; --muted: #98a3b3; --line: #2b3441;
  --accent: #8bb5df; --accent-soft: #1e2e41; --done: #6fc394; --done-soft: #17321f;
  --todo: #465163; --code-bg: #212a35; --band: #161d26; color-scheme: dark;
} }
:root[data-theme="dark"] {
  --bg: #11151b; --surface: #182029; --fg: #e2e7ee; --muted: #98a3b3; --line: #2b3441;
  --accent: #8bb5df; --accent-soft: #1e2e41; --done: #6fc394; --done-soft: #17321f;
  --todo: #465163; --code-bg: #212a35; --band: #161d26; color-scheme: dark;
}
* { box-sizing: border-box; }
body { background: var(--bg); color: var(--fg); font-family: var(--font-body); font-size: 15px; line-height: 1.6; }
.wrap { max-width: 1240px; margin: 0 auto; padding-left: max(16px, env(safe-area-inset-left, 0px)); padding-right: max(16px, env(safe-area-inset-right, 0px)); }
code, .mono { font-family: var(--font-mono); font-size: 0.88em; }
a { color: var(--accent); }
:focus-visible { outline: 2px solid var(--accent); outline-offset: 2px; border-radius: 3px; }

/* Status band */
.band { background: var(--band); border-bottom: 1px solid var(--line); }
.band .wrap { padding-block: 28px 22px; display: grid; gap: 14px; }
.eyebrow { margin: 0; font-size: 12px; font-weight: 600; letter-spacing: 0.08em; text-transform: uppercase; color: var(--muted); }
h1 { margin: 0; font-size: clamp(24px, 3.2vw, 32px); line-height: 1.2; font-weight: 700; text-wrap: balance; }
.pills { display: flex; flex-wrap: wrap; gap: 8px; }
.pill { display: inline-flex; align-items: baseline; gap: 6px; padding: 3px 10px; border-radius: 999px; background: var(--surface); border: 1px solid var(--line); font-size: 13px; }
.pill b { font-weight: 600; }
.pill.stage { background: var(--accent-soft); border-color: transparent; color: var(--fg); }
.next { margin: 0; max-width: 70ch; }
.next b { font-weight: 600; }
.overall { display: grid; grid-template-columns: minmax(0, 1fr) auto; align-items: center; gap: 14px; max-width: 720px; }
.bar { height: 10px; border-radius: 999px; background: var(--todo); overflow: hidden; }
.bar > span { display: block; height: 100%; background: var(--done); border-radius: inherit; }
.count { font-variant-numeric: tabular-nums; font-weight: 600; white-space: nowrap; }
.meta { margin: 0; color: var(--muted); font-size: 13px; }
.flag { color: var(--fg); background: var(--accent-soft); padding: 0 6px; border-radius: 4px; }

/* Body: rail + plan */
.layout { display: grid; gap: 32px; padding-block: 28px 64px; grid-template-columns: minmax(0, 1fr); }
@media (min-width: 1060px) {
  .layout { grid-template-columns: minmax(0, 1fr) 320px; grid-template-areas: "plan rail"; }
  .rail { grid-area: rail; position: sticky; top: calc(env(safe-area-inset-top, 0px) + 16px); align-self: start; max-height: calc(100vh - 32px); overflow-y: auto; }
  main { grid-area: plan; }
}
.rail { display: grid; gap: 22px; align-content: start; min-width: 0; }
.rail h2 { margin: 0 0 8px; font-size: 12px; font-weight: 600; letter-spacing: 0.08em; text-transform: uppercase; color: var(--muted); }
.groups, .upnext, .activity { list-style: none; margin: 0; padding: 0; display: grid; gap: 4px; }
.group { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: 2px 10px; padding: 8px 10px; border-radius: 8px; background: none; border: 1px solid transparent; color: inherit; font: inherit; text-align: left; cursor: pointer; width: 100%; }
.group:hover { background: var(--surface); border-color: var(--line); }
.group.is-current { background: var(--surface); border-color: var(--accent); }
.group .label { font-size: 14px; font-weight: 500; overflow-wrap: anywhere; }
.group .n { font-size: 13px; font-variant-numeric: tabular-nums; color: var(--muted); }
.group.is-done .n { color: var(--done); font-weight: 600; }
.group .bar { grid-column: 1 / -1; height: 4px; }
.tag { font-size: 11px; font-weight: 600; letter-spacing: 0.06em; text-transform: uppercase; color: var(--accent); margin-left: 6px; }
.upnext li { display: grid; grid-template-columns: 14px minmax(0, 1fr); gap: 8px; font-size: 14px; line-height: 1.45; padding: 4px 0; overflow-wrap: anywhere; }
.upnext li::before { content: ""; width: 12px; height: 12px; margin-top: 4px; border: 1.5px solid var(--muted); border-radius: 3px; }
.activity li { font-size: 13px; line-height: 1.45; padding: 4px 0; border-top: 1px solid var(--line); overflow-wrap: anywhere; }
.activity li:first-child { border-top: 0; }
.activity time { display: block; color: var(--muted); font-variant-numeric: tabular-nums; font-size: 12px; }
.empty { color: var(--muted); font-size: 14px; margin: 0; }
/* Up next's empty state is a message, not a task: no checkbox. When every item is done it shows a done tick. */
.upnext li.empty { display: block; }
.upnext li.empty::before { content: none; }
.upnext li.all-done { color: var(--done); font-weight: 600; }
.upnext li.all-done::before { content: "\2713"; display: inline-block; width: auto; height: auto; margin: 0 8px 0 0; border: 0; }

/* The plan */
.prose { min-width: 0; max-width: 820px; }
.prose > :first-child { margin-top: 0; }
.prose h1 { display: none; }
.prose h2 { font-size: 22px; line-height: 1.3; margin: 40px 0 12px; padding-top: 8px; border-top: 1px solid var(--line); text-wrap: balance; }
.prose h3 { font-size: 17px; line-height: 1.35; margin: 28px 0 8px; text-wrap: balance; }
.prose h4 { font-size: 15px; margin: 20px 0 6px; }
.prose p, .prose li { max-width: 72ch; }
.prose ul, .prose ol { padding-left: 22px; }
.prose li { margin: 3px 0; }
.prose blockquote { margin: 16px 0; padding: 10px 16px; background: var(--surface); border: 1px solid var(--line); border-radius: 8px; }
.prose blockquote > :first-child { margin-top: 0; } .prose blockquote > :last-child { margin-bottom: 0; }
.prose code { background: var(--code-bg); padding: 1px 5px; border-radius: 4px; overflow-wrap: anywhere; }
.prose pre { background: var(--code-bg); padding: 12px 14px; border-radius: 8px; overflow-x: auto; }
.prose pre code { background: none; padding: 0; overflow-wrap: normal; }
.table-scroll { overflow-x: auto; margin: 14px 0; }
.prose table { border-collapse: collapse; font-size: 14px; min-width: 100%; }
.prose th, .prose td { text-align: left; vertical-align: top; padding: 7px 10px; border-bottom: 1px solid var(--line); }
.prose th { font-weight: 600; color: var(--muted); font-size: 13px; }
.prose li.task { list-style: none; margin-left: -22px; display: grid; grid-template-columns: 18px minmax(0, 1fr); gap: 8px; }
.prose li.task > input { margin: 5px 0 0; accent-color: var(--done); width: 15px; height: 15px; }
.prose li.task.is-done > .task-text { color: var(--muted); }
.prose .ref { font-family: var(--font-mono); font-size: 0.88em; border-bottom: 1px dotted var(--muted); }
.fallback { white-space: pre-wrap; font-family: var(--font-mono); font-size: 13px; }
</style>

<header class="band"><div class="wrap">
  <p class="eyebrow">Implementation plan</p>
  <h1 id="name"></h1>
  <div class="pills" id="pills"></div>
  <p class="next" id="next" hidden></p>
  <div class="overall"><div class="bar" id="overall-bar"><span></span></div><span class="count" id="overall-count"></span></div>
  <p class="meta" id="meta"></p>
</div></header>

<div class="wrap layout">
  <aside class="rail">
    <section><h2>Checklist by phase</h2><ul class="groups" id="groups"></ul></section>
    <section><h2>Up next</h2><ul class="upnext" id="upnext"></ul></section>
    <section id="activity-section"><h2>Recent activity</h2><ul class="activity" id="activity"></ul></section>
  </aside>
  <main class="prose" id="plan"></main>
</div>

<script type="application/json" id="plan-data">__DATA__</script>
<script src="https://cdnjs.cloudflare.com/ajax/libs/marked/4.3.0/marked.min.js"></script>
<script src="https://cdnjs.cloudflare.com/ajax/libs/dompurify/3.0.6/purify.min.js"></script>
<script>
(function () {
  const d = JSON.parse(document.getElementById("plan-data").textContent);
  const $ = (id) => document.getElementById(id);
  const el = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };
  const canRender = !!(window.marked && window.DOMPurify);
  const inline = (s) => canRender ? DOMPurify.sanitize(marked.parseInline(s, { mangle: false, headerIds: false })) : null;
  const pct = (a, b) => b ? Math.round((a / b) * 100) : 0;
  const STAGES = { interview: "Spec interview", plan: "Writing the plan", review: "Independent review", triage: "Triage", build: "Building", land: "Landing", ship: "Shipping", verify: "Verifying in production", record: "Recording the lesson", done: "Done" };

  // Status band
  $("name").textContent = d.name;
  const pills = $("pills");
  const pill = (cls, label, value) => { const p = el("span", "pill " + cls); if (label) p.appendChild(el("span", null, label)); p.appendChild(el("b", null, value)); pills.appendChild(p); };
  if (d.stage) pill("stage", "Stage", STAGES[d.stage] || d.stage);
  if (d.phase) pill("", "Phase", d.phase.replace("/", " of "));
  if (d.slug) pill("", "Item", d.slug);
  if (d.next) { const n = $("next"); n.hidden = false; n.appendChild(el("b", null, "Next: ")); n.appendChild(document.createTextNode(d.next)); }
  $("overall-bar").firstElementChild.style.width = pct(d.done, d.total) + "%";
  $("overall-count").textContent = d.total ? `${d.done} of ${d.total} done` : "No checklist yet";
  const meta = $("meta");
  meta.appendChild(document.createTextNode(`Updated ${d.generated} from `));
  meta.appendChild(el("span", "mono", d.planPath));
  if (d.branch) meta.appendChild(document.createTextNode(` on ${d.branch} @ ${d.commit}`));
  if (d.uncommitted) { meta.appendChild(document.createTextNode(" ")); meta.appendChild(el("span", "flag", "includes uncommitted edits")); }

  // The plan
  const plan = $("plan");
  if (canRender) {
    plan.innerHTML = DOMPurify.sanitize(marked.parse(d.markdown, { gfm: true, mangle: false, headerIds: false }));
    plan.querySelectorAll("table").forEach((t) => { const w = el("div", "table-scroll"); t.replaceWith(w); w.appendChild(t); });
    plan.querySelectorAll("li > input[type=checkbox]").forEach((box) => {
      const li = box.parentElement, text = el("span", "task-text");
      while (box.nextSibling) text.appendChild(box.nextSibling);
      li.appendChild(text); li.classList.add("task"); if (box.checked) li.classList.add("is-done");
      box.setAttribute("aria-label", box.checked ? "Done" : "Not done");
    });
    // Links into the repo don't resolve on this page; show them as paths.
    plan.querySelectorAll("a[href]").forEach((a) => {
      const href = a.getAttribute("href");
      if (/^https?:/i.test(href)) { a.target = "_blank"; a.rel = "noopener"; }
      else if (!href.startsWith("#")) { const s = el("span", "ref", a.textContent); s.title = href; a.replaceWith(s); }
    });
    plan.querySelectorAll("pre > code.language-mermaid").forEach((c) => { const p = el("pre", "mermaid", c.textContent); c.parentElement.replaceWith(p); });
  } else {
    plan.appendChild(el("p", "empty", "The formatter didn't load, so this is the plan as plain text."));
    plan.appendChild(el("div", "fallback", d.markdown));
  }

  // Rail: progress by group, up next, activity
  const jump = (anchor) => { const t = document.getElementById(anchor); if (t) (t.nextElementSibling || t).scrollIntoView({ behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth", block: "start" }); };
  const groups = $("groups");
  if (!d.groups.length) groups.appendChild(el("li", "empty", "The plan has no checklist items yet."));
  d.groups.forEach((g) => {
    const li = el("li"), b = el("button", "group");
    b.type = "button";
    if (g.anchor === d.current) b.classList.add("is-current");
    if (g.total && g.done === g.total) b.classList.add("is-done");
    const label = el("span", "label", g.name);
    if (g.anchor === d.current) label.appendChild(el("span", "tag", "Now"));
    b.appendChild(label);
    b.appendChild(el("span", "n", `${g.done}/${g.total}`));
    const bar = el("span", "bar"), fill = el("span"); fill.style.width = pct(g.done, g.total) + "%"; bar.appendChild(fill); b.appendChild(bar);
    b.addEventListener("click", () => jump(g.anchor));
    li.appendChild(b); groups.appendChild(li);
  });

  const upnext = $("upnext");
  const cur = d.groups.find((g) => g.anchor === d.current) || d.groups.find((g) => g.done < g.total);
  const open = cur ? cur.items.filter((i) => !i.done).slice(0, d.upNext) : [];
  if (!open.length) upnext.appendChild(el("li", d.total ? "empty all-done" : "empty", d.total ? "Every checklist item is done." : "Nothing yet."));
  open.forEach((i) => { const li = el("li"), s = el("span"); const h = inline(i.text); if (h != null) s.innerHTML = h; else s.textContent = i.text; li.appendChild(s); upnext.appendChild(li); });

  const activity = $("activity");
  if (!d.activity.length) $("activity-section").hidden = true;
  d.activity.forEach((line) => {
    const m = line.match(/^(\d{4}-\d{2}-\d{2} \d{2}:\d{2}) (.*)$/), li = el("li");
    if (m) { li.appendChild(el("time", null, m[1])); li.appendChild(document.createTextNode(m[2])); } else li.textContent = line;
    activity.appendChild(li);
  });
})();
</script>
"""

if __name__ == "__main__":
    main()
