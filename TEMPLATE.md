# Template Maintainer Notes

This file is for working on the template itself. `tools/init.sh` deletes it when a new project is
created from the template. Nothing in a generated project may depend on it.

The template was distilled from TurfHand (`~/dev/github/clippys-lawn/turfhand`), a production app
built with spec-driven development and Claude Code. It keeps the technology and the method, and none
of TurfHand's business features.

## Placeholders

`tools/init.sh --name Acme` replaces these everywhere, in file contents and in file and folder names:

| Placeholder    | Used for                                                     | Becomes (for `Acme`) |
| -------------- | ------------------------------------------------------------ | -------------------- |
| `TemplateApp`  | C# namespaces, project and solution names, class names       | `Acme`               |
| `templateapp`  | container names, database names, image names, lock files     | `acme`               |
| `TEMPLATEAPP`  | environment variable prefixes (`TEMPLATEAPP_INSTANCE`, ...)   | `ACME`               |
| `Template App` | the display name shown to people                             | `--display "Acme"`   |

Never write one of these strings where it must survive init.

## Optional Components

| Option         | What it adds                                                                  |
| -------------- | ----------------------------------------------------------------------------- |
| `functions`    | `src/TemplateApp.Functions`: Azure Functions isolated worker, timers and queues, run locally as its container |
| `mobile`       | `src/TemplateApp.Mobile`: .NET MAUI Blazor Hybrid Android app, plus the web app's `/api/mobile` endpoints |
| `multitenancy` | Tenants, tenant-scoped entities with EF query filters, tenant on every login and every log event |
| `ephemeral`    | `tools/env/`: short-lived non-production Azure environments per PR, and their workflows |
| `mcp`          | An MCP server endpoint in the web app, so an AI agent can query and run the app |

Always on: .NET 10, Aspire, Blazor Server with MudBlazor, EF Core on SQL Server, ASP.NET Core
Identity with permission-based authorization, Azurite, OpenTelemetry, MSTest + Testcontainers +
Playwright, the worktree workflow, GitHub Actions, and Azure Container Apps deployment from Bicep.

### The rule: optional code is purely additive

The raw template is the **all-options-on** state, and it must build and pass its tests that way.
Turning an option off only ever deletes things. Removing an option's code must leave a working,
building, passing project. There is no "else" code for the off state.

### How an option's code is marked

1. **Whole files and folders** owned by an option are listed in `tools/init/manifest.sh`.
2. **Blocks inside shared files** are wrapped in marker lines. A marker line is any line that
   contains `[opt:NAME]` (start) or `[/opt:NAME]` (end), whatever the comment syntax:

   ```csharp
   // [opt:multitenancy]
   modelBuilder.ApplyTenantQueryFilters(_tenantContext);
   // [/opt:multitenancy]
   ```

   ```xml
   <!-- [opt:functions] -->
   <Project Path="src/TemplateApp.Functions/TemplateApp.Functions.csproj" />
   <!-- [/opt:functions] -->
   ```

   ```razor
   @* [opt:mcp] *@
   <McpStatus />
   @* [/opt:mcp] *@
   ```

   With the option on, init deletes only the two marker lines. With it off, init deletes the
   markers and everything between them. Blocks for different options may nest. A block never
   starts and ends on the same line.
   `tools/init/strip-optional.sh` does this and is the only implementation.

## Ports and Instances

Several stacks run on one machine: one per git worktree, more for sharded E2E, and other projects
made from this template. `tools/project.conf` holds the project's port bases; init picks random,
non-overlapping bases so two projects from this template can run side by side.

- Slot N's ports are `BASE + N * 100` for each base (`UI_PORT_BASE`, `DASHBOARD_PORT_BASE`,
  `OTLP_PORT_BASE`, `RESOURCE_PORT_BASE`, `DATA_PORT_BASE`). `DATA_PORT_BASE` starts four in a
  row: SQL Server, then Azurite's blobs, queues and tables. Slots 0-9 for worktrees, 10-15 for E2E
  shards.
- `tools/run-dev.sh` claims a slot with `flock` on `/tmp/templateapp-slot-N.lock`, exports
  `TEMPLATEAPP_INSTANCE`, `TEMPLATEAPP_UI_PORT` and `TEMPLATEAPP_DATA_PORT`, and writes `.aspire-instance.json` (gitignored)
  in the worktree root: `instance`, `slot`, `uiUrl`, `dashboardUrl`, `otlpUrl`,
  `resourceServiceUrl`, `sqlContainer`, `storageContainer`, `worktree`.
- The AppHost reads `TEMPLATEAPP_INSTANCE` (falling back to the worktree folder name) and
  `TEMPLATEAPP_UI_PORT` and `TEMPLATEAPP_DATA_PORT` (falling back to `UI_PORT_BASE` and
  `DATA_PORT_BASE`), and names its containers
  `templateapp-<instance>-sql`, `-storage`, `-functions`.
- The E2E suite finds its target in `.aspire-instance.json`.

## Who Owns What (during the initial build)

| Area | Paths |
| ---- | ----- |
| Flow engine, CLAUDE.md, skills, agents, init | `CLAUDE.md`, `README.md`, `.claude/`, `tools/flow.sh`, `tools/plan-view.py`, `tools/init.sh`, `tools/init/`, `docs/WORKFLOW.md`, `docs/process/`, `docs/specs/00-*`, `docs/INDEX.md`, `docs/dev/agent-orchestration.md`, `docs/dev/plan-view.md` |
| Principles and code guides | `docs/principles/`, `docs/dev/{unit-tests,e2e-tests,data-access,authorization,ui-gotchas,common-errors}.md` |
| Application code | `src/`, `tests/`, `*.slnx`, `*.slnf`, `Directory.Build.*`, `.editorconfig`, `docs/specs/templates/`, `docs/specs/01-* 02-* 03-*`, `docs/plans/foundation-implementation.md`, `docs/plans/templates/` |
| Tooling, CI, infra | `tools/` (except flow and init), `.github/`, `infra/`, `.mcp.json`, `docs/dev/{local-dev,deploy-and-migrations,production-logs,ephemeral-environments}.md` |

## Testing the Template

```bash
tools/init/test-init.sh            # init with every option off, then every option on; checks the result
tools/init/test-init.sh --build    # ... and builds the CI solution filter and runs the unit tests in each
tools/init/test-init.sh --with "multitenancy mcp" --build --keep
```

Also run the template's own tests in the raw (all-options-on) state, and the script tests under
`tools/` (`test-worktree.sh`, `test-plan-view.sh`, `test-require-current-commit.sh`,
`test-builder-test-guard.sh`). Marker comments sit between markdown table rows, so tables can render broken on GitHub in
the raw template; setup removes the markers.

## The Flow While Maintaining the Template

`tools/flow.sh hook` recognizes this checkout as the template itself (TEMPLATE.md is present and
the folder or the origin is named `*project-template`) and stays out of the way. In a repository
created from the template, the same hook tells the first session to run the `project-setup` skill.
