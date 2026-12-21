using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace TemplateApp.Tests.Architecture;

/// <summary>
/// Every decimal in the model has a stated precision and scale.
///
/// <para>
/// An unconfigured decimal is decimal(18,2) on SQL Server, so 0.0123 is stored as 0.01 and anything
/// under half a hundredth as zero, with no error anywhere. AppDbContext's convention gives every
/// decimal (18,4); this holds the convention in place and catches a property that opts out of it.
/// </para>
/// </summary>
[TestClass]
public class DecimalPrecisionTests
{
    [TestMethod]
    public void EveryDecimalStatesItsPrecision()
    {
        var model = ModelInspection.AppModel();

        Assert.IsGreaterThanOrEqualTo(7, model.GetEntityTypes().Count(), "The model looks empty; is the guard reading the right context?");
        var missing = Unconfigured(model);
        Assert.IsEmpty(missing, "Give these a precision (HasPrecision) or remove the override:\n" + string.Join("\n", missing));
    }

    [TestMethod]
    public void TheGuardCatchesADecimalWithoutPrecision()
    {
        var options = new DbContextOptionsBuilder<PlantedContext>().UseSqlServer("Server=(guard-test);Database=none").Options;
        using var db = new PlantedContext(options);

        var missing = Unconfigured(db.GetService<IDesignTimeModel>().Model);

        CollectionAssert.AreEqual(new[] { "PlantedRow.Amount" }, missing);
    }

    internal static List<string> Unconfigured(IModel model) =>
        model.GetEntityTypes()
            .SelectMany(e => e.GetProperties().Select(p => (Entity: e, Property: p)))
            .Where(x => Nullable.GetUnderlyingType(x.Property.ClrType) == typeof(decimal) || x.Property.ClrType == typeof(decimal))
            .Where(x => x.Property.GetPrecision() is null || x.Property.GetScale() is null)
            .Select(x => $"{x.Entity.ClrType.Name}.{x.Property.Name}")
            .ToList();

    private sealed class PlantedRow
    {
        public int Id { get; set; }
        public decimal Amount { get; set; }
        public decimal Rate { get; set; }
    }

    // No precision convention: the way a context looks before AppDbContext's was added.
    private sealed class PlantedContext(DbContextOptions<PlantedContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder builder) =>
            builder.Entity<PlantedRow>().Property(r => r.Rate).HasPrecision(9, 6);

        public DbSet<PlantedRow> Rows => Set<PlantedRow>();
    }
}
