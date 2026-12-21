using Microsoft.EntityFrameworkCore;

namespace TemplateApp.Core.Data;

/// <summary>
/// CAP-03-BR-04: hands out contexts that act for the current tenant. Registered in place of EF's own
/// factory, so every service that already takes <c>IDbContextFactory&lt;AppDbContext&gt;</c> is
/// tenant-scoped without knowing it. Scoped, because the tenant is per request or per circuit.
/// </summary>
public sealed class TenantDbContextFactory(DbContextOptions<AppDbContext> options, ITenantContext tenant)
    : IDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext() => new(options) { CurrentTenantId = tenant.TenantId };
}
