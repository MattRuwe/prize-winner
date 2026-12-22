---
name: fix-bug
description: Takes a bug report from first sighting to a verified fix - finds the request in telemetry, reproduces it, checks the spec to decide whether the code or the spec is wrong, then hands off to build. Use when someone reports something broken, an error, a reference ID, or production misbehaving, and for a flow item at stage "triage".
---

# Bug Triage (Layer 6: operations)

Read `docs/dev/production-logs.md` and `docs/principles/infrastructure-operations.md`.

```bash
tools/flow.sh new <slug> --type bug --title "<what the user saw>" --next "Find it in telemetry"
```

## 1. Find it

- Every error page shows a reference ID, which is the request's trace ID. Ask for it if the report
  doesn't have it.
- Have an `ops` agent query telemetry by that ID, and by what that user did just before (their
  UserActivity events). Ask for counts and IDs, not customer details.
- Remember what the logs can't see: a form that never posted leaves nothing. Check the browser
  console too.

## 2. Reproduce it

Locally, in a worktree with its own stack (`./tools/worktree.sh new <slug> --start`). If the data
matters, note that nothing is stored, so there is no production copy to make. Write the failing
test now, named for the rule it breaks.

## 3. Check the spec

There are four answers, and each goes a different way:

| What's wrong | What to do |
|--------------|-----------|
| The code: the spec says what should happen and the code doesn't | Fix the code. The test cites the rule. |
| The spec is silent: nobody decided this case | If the answer is a product decision, go back to the interview: `tools/flow.sh back <slug> interview --reason "..."`. If the spec plainly implies it, add the rule and say so. |
| The spec is behind: the code is right and the spec never caught up | Fix the spec; there's no code change. |
| The spec is wrong: the code is right | Amend the rule. No behavior changes. |

Every spec change gets a changelog row in the overview.

## 4. A live bug ships alone

If it is reaching real people now, it goes ahead of any plan in progress: its own worktree, its own
commit, land and ship. Say so to the stakeholder and recommend fixing it now.

## Done when

The cause is known, it reproduces, the failing test exists, and it's settled which of the four it
is.

```bash
tools/flow.sh advance <slug> --next "Build the fix"
```

Then `build-phase`, `land-and-ship`, and finally `record-lesson`, which makes sure the lesson is
written where the next session will see it.
