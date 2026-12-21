# AI Project Template

A starting point for building an application with Claude Code using spec-driven development: the
agent interviews you, writes down what the system should do with every rule numbered, and builds
everything else in layers on top of that spec. A plan, the code, the tests, and the deployment each
point back at the layers below. When production shows the spec was wrong, the spec gets fixed.

It comes with a working .NET 10 application skeleton (Blazor Server, MudBlazor, EF Core on SQL
Server, ASP.NET Core Identity with permissions, Aspire, Azure Container Apps), the tooling that lets
several agents build at once without stepping on each other, and the instructions that make the
process run on its own.

## Starting a New Project

1. On GitHub, **Use this template** → create a new repository. Clone it inside WSL.
2. Open Claude Code in the clone and say hello.
3. That's it. The first session notices the project hasn't been set up and walks you through it: a
   few questions (the name, what it's for, which optional parts you want), then it renames
   everything, checks the build, and starts asking what the product should do.

You never need to know the steps or name them. Ask for what you want ("customers should be able to
pay online", "the dashboard is slow", "what's next?") and Claude works out where it sits in the
process, picks up from there, and asks you only for answers and approvals.

### Optional components

Chosen at setup; anything not picked is removed.

| Component | Adds |
|-----------|------|
| Multi-tenancy | Several organizations in one deployment, each seeing only its own data |
| Azure Functions | Scheduled jobs and queue processing in a background host |
| Mobile | A .NET MAUI Blazor Hybrid Android app for people in the field |
| MCP server | An endpoint so an AI agent can query and run the live app |
| Ephemeral environments | Short-lived Azure environments per pull request |

## What You Need

WSL2 (Ubuntu), with:

- .NET 10 SDK and the Aspire CLI (`aspire`)
- Docker
- Claude Code
- Azure CLI with Bicep, and the GitHub CLI, signed in (for deployment)
- For the mobile option: the `maui-android` workload and an Android SDK

## How the Process Works

```
 6  Operations       bugs in the logs come back as spec changes
 5  Deployment       migrations proven on production data; the running revision checked
 4  Tests            written from the spec, not the code
 3  Implementation   cites the plan and the spec
 2  Plan             the spec run through the principles
 1  Spec             what the system does, and why
    Principles       how we build anything here
```

- **The interview.** Every feature starts with Claude asking you how it should work, one question at
  a time with concrete options. It checks each answer against the existing specs for gaps,
  ambiguities and contradictions. "I don't know" is a fine answer; it gets marked, never invented.
- **Fresh reviews.** The spec and plan are reviewed in rounds, each by a brand-new agent that knows
  only what's written down, until the rounds stop finding anything the build wouldn't.
- **Principles.** How we build anything here lives in `docs/principles/`, eleven domains of
  numbered rules, each with the failure it prevents.
- **One worktree, one stack.** Every change gets its own git worktree and its own complete Aspire
  stack (SQL Server, storage, the app) on its own ports, so several agents can build at once.
- **Commit, land, ship.** Claude asks before each. Landing merges onto your local `main` after
  re-testing; shipping pushes `main`, which deploys.
- **Tracking.** `tools/flow.sh` records which step each piece of work is on, and every session sees
  it when it starts.

[`docs/WORKFLOW.md`](docs/WORKFLOW.md) has the details, and [`CLAUDE.md`](CLAUDE.md) is what the
agent reads.

## Working on the Template Itself

See [`TEMPLATE.md`](TEMPLATE.md): the placeholders, how optional components are marked, and how to
test setup. The tables in markdown files can look broken here, because of the marker comments
between their rows; setup removes the markers.

The template was distilled from TurfHand, a production field service app built this way.
