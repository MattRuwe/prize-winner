using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PickAName.Core.Entities;

namespace PickAName.Core.Data;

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
        });

    }

}
