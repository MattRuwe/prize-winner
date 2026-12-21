using Microsoft.EntityFrameworkCore;
using TemplateApp.Core.Data;

namespace TemplateApp.Tests.Multitenancy;

/// <summary>
/// A tenant-scoped entity that exists only in tests, so the convention in AppDbContext can be
/// exercised before the application has a tenant-scoped entity of its own. Delete nothing here
/// when you add real ones; the guards read both models.
/// </summary>
public sealed class TenantNote : ITenantScoped
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public string Text { get; set; } = string.Empty;
}

/// <summary>AppDbContext plus <see cref="TenantNote"/>. The base class's conventions apply to it unchanged.</summary>
public sealed class TenantTestDbContext(DbContextOptions<AppDbContext> options) : AppDbContext(options)
{
    public DbSet<TenantNote> Notes => Set<TenantNote>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Declared before the base runs, so the base's tenant convention sees it.
        builder.Entity<TenantNote>();
        base.OnModelCreating(builder);
    }
}
