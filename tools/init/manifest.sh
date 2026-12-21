# shellcheck shell=bash disable=SC2034  # sourced by tools/init.sh, which reads these
# Sourced by tools/init.sh. Every path owned wholly by one optional component, relative to the
# repo root. Blocks inside shared files are marked in place instead; see TEMPLATE.md.
# Keep each list complete: init deletes exactly these when the option is off.

OPTIONS=(functions mobile multitenancy ephemeral mcp)

OPT_PATHS_functions=(
    src/TemplateApp.Functions
)
OPT_PATHS_mobile=(
    src/TemplateApp.Mobile
    src/TemplateApp.UI/Endpoints/MobileEndpoints.cs
    tests/TemplateApp.Tests/Mobile
    .github/workflows/deploy-mobile.yml
)
OPT_PATHS_multitenancy=(
    src/TemplateApp.Core/Entities/Tenant.cs
    src/TemplateApp.Core/Data/ITenantScoped.cs
    src/TemplateApp.Core/Data/TenantDbContextFactory.cs
    src/TemplateApp.Core/Migrations/20261110002201_AddMultitenancy.cs
    src/TemplateApp.Core/Migrations/20261110002201_AddMultitenancy.Designer.cs
    src/TemplateApp.UI/Tenancy
    tests/TemplateApp.Tests/Multitenancy
    tests/TemplateApp.E2ETests/Tests/Multitenancy
    docs/specs/03-cap-multi-tenant-data-isolation.md
)
OPT_PATHS_ephemeral=(
    tools/env
    tools/env.sh
    .github/workflows/ephemeral-env.yml
    docs/dev/ephemeral-environments.md
)
OPT_PATHS_mcp=(
    src/TemplateApp.UI/Mcp
    tests/TemplateApp.Tests/Mcp
)
