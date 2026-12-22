---
name: project-setup
description: Sets up a new project created from the project template - names it, picks the optional components, runs tools/init.sh, checks the build, and hands off to product discovery. Use when the session-start flow notice says the repository hasn't been set up, or the flow item is at stage "setup".
---

# Project Setup

This repository is a fresh copy of the project template. Setup turns it into this project. It is
the only time work happens directly in the primary checkout, because there is nothing on `main` yet
to protect.

## 1. Start the work item

```bash
tools/flow.sh new project-setup --type project --title "Set up the project" --next "Ask for the project name"
```

(Skip if `tools/flow.sh status` already shows it; pick up where its `next` says.)

## 2. Ask, one question at a time

Use `AskUserQuestion`. Tell the stakeholder in one line that setup comes first and takes a few
questions.

1. **What the product is for**, in a sentence or two. Open-ended. This seeds discovery and helps you
   recommend the optional parts below.
2. **The project name.** A PascalCase identifier used for namespaces, projects and containers
   (`Acme`, `FieldDesk`), and the display name people see (`Acme`, `Field Desk`). Offer two or three
   names drawn from the purpose, plus "Other".
3. **Optional components** (multi-select). Recommend the ones the purpose suggests and say why in a
   few words. Each one can be added later by hand, but it's cheaper now.
   - `multitenancy`: several separate organizations share one deployment. Hard to add later, so ask
     about this one carefully.
   - `functions`: scheduled jobs and queue processing in a separate background host.
   - `mobile`: an Android app for people in the field (offline, push, GPS).
   - `mcp`: an MCP server so an AI agent can look things up and act in the running app.
   - `ephemeral`: short-lived Azure environments per pull request.

Record each answer with `tools/flow.sh log project-setup "..."` as you go, so a restart doesn't lose
them.

## 3. Run init

```bash
tools/init.sh --name <Name> --display "<Display Name>" --with "<options, space separated>" --yes
```

It removes the components that weren't picked, renames every placeholder, picks free port bases,
and replaces the template's README. Read its summary. If it fails, fix the cause and rerun; it
refuses to run twice on a project that is already set up.

## 4. Check it works

```bash
dotnet build <Name>.CI.slnf
dotnet test <Name>.CI.slnf --filter "FullyQualifiedName!~E2ETests"
```

Docker must be running for the stack. Start it once to show the stakeholder it runs:
`./tools/run-dev.sh` (detached, per `docs/dev/local-dev.md`), then give the UI URL and the dev
sign-in from the seed. Stop it afterward.

## 5. Commit, and the GitHub repository

Ask: "Setup is done and the build passes. Commit it as the project's first commit?" Commit only on a
yes, with a message like `chore: set up <Name> from the project template`.

Check `git remote -v`. With no remote, ask whether to create the GitHub repository
(`gh repo create <owner>/<name> --private --source . --push` pushes `main`). Pushing `main` runs the
deploy workflow, which does nothing until Azure is set up.

## 6. Azure can wait

Production deployment needs a one-time Azure and GitHub setup (`infra/SETUP.md`). Ask whether to
do it now or later. Either way, track it so it isn't forgotten:

```bash
tools/flow.sh new azure-setup --type change --title "Set up Azure and the GitHub deploy" --next "Follow infra/SETUP.md with the stakeholder"
```

## 7. Hand off to discovery

```bash
tools/flow.sh advance project-setup --next "Start product discovery"
```

Then load the `discovery` skill and keep going. Tell the stakeholder in one line that the next step
is a set of questions about what the product should do.
