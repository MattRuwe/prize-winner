using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TemplateApp.Core.Entities;

namespace TemplateApp.Core.Data;

/// <summary>
/// The application's database.
///
/// <para>
/// <b>Never inject this directly.</b> A service takes <c>IDbContextFactory&lt;AppDbContext&gt;</c>
/// and opens one context per public operation. Blazor Server shares a scoped service across a whole
/// circuit and does not serialize async event handlers, so a shared context throws "a second
/// operation was started on this context instance" and the circuit dies.
/// <c>DbContextPerOperationTests</c> enforces this; docs/dev/data-access.md has the full story.
/// </para>
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    // [opt:multitenancy]
    public DbSet<Tenant> Tenants => Set<Tenant>();

    /// <summary>
    /// CAP-03-BR-04: the tenant this context acts for. Set once, by <see cref="TenantDbContextFactory"/>,
    /// before the context is handed out. EF reads it per query, so the filter below always compares
    /// against this instance's value, never a value cached into the compiled model.
    /// </summary>
    public int? CurrentTenantId { get; init; }
    // [/opt:multitenancy]

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // An unconfigured decimal defaults to decimal(18,2) on SQL Server, so 0.0123 is stored as
        // 0.01 and anything under half a hundredth as zero, silently. Give every decimal a default
        // that keeps four places; a property that needs a different scale says so explicitly.
        // DecimalPrecisionTests holds every decimal in the model to having a precision.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 4);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>(user =>
        {
            user.Property(u => u.DisplayName).HasMaxLength(200).IsRequired();
            // [opt:multitenancy]
            user.HasOne(u => u.Tenant).WithMany().HasForeignKey(u => u.TenantId).OnDelete(DeleteBehavior.Restrict);
            user.HasIndex(u => u.TenantId);
            // [/opt:multitenancy]
        });

        // [opt:multitenancy]
        builder.Entity<Tenant>(tenant =>
        {
            tenant.Property(t => t.Name).HasMaxLength(200).IsRequired();
            tenant.HasIndex(t => t.Name).IsUnique();
        });

        ApplyTenantQueryFilters(builder);
        // [/opt:multitenancy]
    }

    // [opt:multitenancy]
    /// <summary>
    /// CAP-03-BR-04: every <see cref="ITenantScoped"/> entity sees only the current tenant's rows.
    /// Applied by convention so a new entity cannot forget it; reach across tenants only with
    /// <c>IgnoreQueryFilters()</c>, and only in code that has a reason written next to it.
    /// </summary>
    private void ApplyTenantQueryFilters(ModelBuilder builder)
    {
        var apply = typeof(AppDbContext).GetMethod(nameof(ApplyTenantQueryFilter),
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (typeof(ITenantScoped).IsAssignableFrom(entityType.ClrType) && entityType.BaseType is null)
            {
                apply.MakeGenericMethod(entityType.ClrType).Invoke(this, [builder]);
            }
        }
    }

    private void ApplyTenantQueryFilter<TEntity>(ModelBuilder builder) where TEntity : class, ITenantScoped
    {
        builder.Entity<TEntity>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        builder.Entity<TEntity>().HasIndex(e => e.TenantId);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampTenant();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampTenant();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// CAP-03-BR-05: a new tenant-scoped record belongs to the tenant that created it. A record whose
    /// tenant is already set keeps it; one that names a different tenant than the context acts for
    /// is refused, because that is a write into somebody else's data.
    /// </summary>
    private void StampTenant()
    {
        foreach (var entry in ChangeTracker.Entries<ITenantScoped>())
        {
            if (entry.State != EntityState.Added)
            {
                continue;
            }

            if (entry.Entity.TenantId == 0)
            {
                entry.Entity.TenantId = CurrentTenantId
                    ?? throw new InvalidOperationException(
                        $"A new {entry.Entity.GetType().Name} has no tenant and this context acts for none (CAP-03-BR-04).");
            }
            else if (CurrentTenantId is { } current && entry.Entity.TenantId != current)
            {
                throw new InvalidOperationException(
                    $"A new {entry.Entity.GetType().Name} names tenant {entry.Entity.TenantId}, but this context acts for tenant {current} (CAP-03-BR-05).");
            }
        }
    }
    // [/opt:multitenancy]
}
