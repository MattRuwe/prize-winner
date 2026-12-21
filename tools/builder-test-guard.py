#!/usr/bin/env python3
"""Keeps the builder agent to targeted test runs (PR-TEST-15).

A PreToolUse hook on Bash, declared in .claude/agents/builder.md, so it applies to the builder only.
The main agent still makes the final run. It reads the hook's JSON on stdin and refuses a command
that would run a full or E2E test pass:

    refused                                    allowed
    worktree.sh verify   (the full gate)       worktree.sh verify --unit "ClassName~X"
    worktree.sh verify --e2e / --e2e-all       worktree.sh verify --unit "..." --integration "..."
    tools/e2e-shard.py                         dotnet test --filter "ClassName~X"
    dotnet test with no --filter
    dotnet test on the E2E project

It reads the command text, so a test run disguised past it gets through; the written rule in
builder.md still applies. A command it can't parse is allowed. Standard library only.

Usage (by Claude Code): echo '{"tool_input": {"command": "..."}}' | tools/builder-test-guard.py
"""

import json
import re
import shlex
import sys

RULE = "PR-TEST-15 (docs/principles/testing.md)"
TARGETED = ('Run only the tests for what you changed: ./tools/worktree.sh verify --unit '
            '"ClassName~YourTests", plus --integration "ClassName~..." for an integration class '
            'you touched. Name the E2E classes in your report; the main agent runs them.')
SEPARATORS = re.compile(r"&&|\|\||[;|&\n()]")
ASSIGNMENT = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*=")
WRAPPERS = {"setsid", "nohup", "env", "time", "exec", "command", "python", "python3", "bash", "sh"}


def segments(command):
    """Each simple command in the line, as tokens. Quoted separators are rare enough to ignore."""
    for part in SEPARATORS.split(command):
        try:
            tokens = shlex.split(part)
        except ValueError:
            tokens = part.split()
        if tokens:
            yield tokens


def program(tokens):
    """The program a simple command runs and its arguments, past env assignments and wrappers
    (`setsid nohup X`, `python3 X`, `timeout 600 X`)."""
    i = 0
    while i < len(tokens):
        name = tokens[i].rsplit("/", 1)[-1]
        if ASSIGNMENT.match(tokens[i]) or name in WRAPPERS or tokens[i].startswith("-"):
            i += 1
        elif name == "timeout":
            i += 2
        else:
            return name, tokens[i + 1:]
    return None, []


def refusal(tokens):
    """Why this one command is refused, or None."""
    name, args = program(tokens)
    if name == "e2e-shard.py":
        return "The full E2E suite is run on request only, never by the builder."

    if name == "worktree.sh":
        if args[:1] == ["verify"]:
            if "--e2e" in args or "--e2e-all" in args:
                return "E2E runs once, in the main agent's final run."
            if "--unit" not in args and "--no-unit" not in args:
                return "A bare verify is the full unit gate, which runs once, in the main agent's final run."

    if name == "dotnet":
        if args[:1] == ["test"]:
            if any("E2ETests" in a for a in args):
                return "E2E runs once, in the main agent's final run."
            if not any(a == "--filter" or a.startswith("--filter:") or a.startswith("--filter=")
                       for a in args):
                return "dotnet test with no --filter runs every test, integration and E2E included."
    return None


def main():
    try:
        command = json.load(sys.stdin).get("tool_input", {}).get("command", "")
    except (ValueError, AttributeError):
        return 0
    for tokens in segments(command or ""):
        reason = refusal(tokens)
        if reason:
            print(f"Refused by the builder's test guard, {RULE}: {reason} {TARGETED}", file=sys.stderr)
            return 2
    return 0


if __name__ == "__main__":
    sys.exit(main())
