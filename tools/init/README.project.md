# Template App

[What Template App is for, in a sentence or two. Product discovery fills in the details in
`docs/specs/00-specification-overview.md`.]

## Working on It

Open Claude Code in this repository and say what you want. It keeps track of where every piece of
work is (`tools/flow.sh status`), asks you questions when the spec needs a decision, and asks before
every commit, land and ship. [`docs/WORKFLOW.md`](docs/WORKFLOW.md) explains the process;
[`CLAUDE.md`](CLAUDE.md) is what the agent reads.

## Running It Locally

```bash
./tools/run-dev.sh            # the whole stack under Aspire; prints the app and dashboard URLs
./tools/run-dev.sh --stop
```

Changes are made in their own worktrees, each with its own stack: see
[`docs/dev/local-dev.md`](docs/dev/local-dev.md).

## Docs

| Where | What |
|-------|------|
| [`docs/specs/`](docs/specs/00-specification-overview.md) | What the system does |
| [`docs/principles/`](docs/principles/README.md) | How we build it |
| [`docs/plans/`](docs/plans/) | How each piece is being built, and how far along it is |
| [`docs/dev/`](docs/dev/) | Guides for working in the code |
| [`infra/SETUP.md`](infra/SETUP.md) | First-time Azure and GitHub setup for production |
