using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using TemplateApp.Core.Data;
using TemplateApp.Core.Entities;
using TemplateApp.Tests.Architecture;

namespace TemplateApp.Tests.Multitenancy;

/// <summary>
/// CAP-03-BR-03/04: every entity that carries a tenant is tenant-scoped, and every tenant-scoped
/// entity is filtered. An entity with a <c>TenantId</c> that skips <see cref="ITenantScoped"/> is
/// visible to every tenant, and nothing else would notice.
/// </summary>
[TestClass]
public class TenantEntityRegistrationTests
{
    /// <summary>Entities that carry a tenant but are not filtered, each with the reason.</summary>
    private static readonly Dictionary<Type, string> Exceptions = new()
    {
        [typeof(AppUser)] = "The identity store must find a login before the tenant is known; " +
                            "services that list people filter by tenant explicitly (CAP-03-BR-06).",
    };

    [TestMethod]
    public void AC_03_01_EveryEntityWithATenantIsScoped()
    {
        var offenders = Unscoped(ModelInspection.AppModel());
        Assert.IsEmpty(offenders, "Implement ITenantScoped on:\n" + string.Join("\n", offenders));
    }

    [TestMethod]
    public void AC_03_02_EveryScopedEntityIsFiltered()
    {
        var model = ModelInspection.DesignTimeModel(options => new TenantTestDbContext(options));
        var scoped = model.GetEntityTypes().Where(e => typeof(ITenantScoped).IsAssignableFrom(e.ClrType)).ToList();

        // The test model always has TenantNote, so the convention is proven on at least one entity.
        Assert.IsNotEmpty(scoped);
        var unfiltered = scoped.Where(e => !e.GetDeclaredQueryFilters().Any()).Select(e => e.ClrType.Name).ToList();
        Assert.IsEmpty(unfiltered, "No tenant query filter on:\n" + string.Join("\n", unfiltered));
    }

    [TestMethod]
    public void TheGuardCatchesAnUnscopedEntityWithATenant()
    {
        var options = new DbContextOptionsBuilder<PlantedContext>().UseSqlServer("Server=(guard-test);Database=none").Options;
        using var db = new PlantedContext(options);

        CollectionAssert.AreEqual(new[] { nameof(PlantedInvoice) }, Unscoped(db.GetService<IDesignTimeModel>().Model));
    }

    private static List<string> Unscoped(IModel model) =>
        model.GetEntityTypes()
            .Where(e => e.FindProperty(nameof(ITenantScoped.TenantId)) is not null)
            .Where(e => !typeof(ITenantScoped).IsAssignableFrom(e.ClrType) && !Exceptions.ContainsKey(e.ClrType))
            .Select(e => e.ClrType.Name)
            .ToList();

    private sealed class PlantedInvoice
    {
        public int Id { get; set; }
        public int TenantId { get; set; }
    }

    private sealed class PlantedContext(DbContextOptions<PlantedContext> options) : DbContext(options)
    {
        public DbSet<PlantedInvoice> Invoices => Set<PlantedInvoice>();
    }
}
