using Microsoft.EntityFrameworkCore;
using TemplateApp.Core.Data;

namespace TemplateApp.Tests.Architecture;

/// <summary>
/// The E2E reset clears every table, or says why not. A table it misses carries one test's rows
/// into the next, and what that causes is order-dependent and intermittent: the worst kind of
/// failure to chase. A new entity must be added to <see cref="TestDataReset"/> in the same change.
/// </summary>
[TestClass]
public class E2EResetCoverageTests
{
    [TestMethod]
    public void EveryTableIsResetOrKeptOnPurpose()
    {
        var tables = ModelTables();

        Assert.IsGreaterThanOrEqualTo(7, tables.Count, "The model looks empty; is the guard reading the right context?");
        var uncovered = Uncovered(tables, TestDataReset.TablesInDeleteOrder, TestDataReset.KeptTables.Keys);
        Assert.IsEmpty(uncovered,
            "Add these to TestDataReset.TablesInDeleteOrder (children first), or to KeptTables with a reason:\n"
            + string.Join("\n", uncovered));
    }

    [TestMethod]
    public void TheResetNamesNoTableThatNoLongerExists()
    {
        var tables = ModelTables();
        var stale = TestDataReset.TablesInDeleteOrder
            .Concat(TestDataReset.KeptTables.Keys.Where(t => t != "__EFMigrationsHistory"))
            .Where(t => !tables.Contains(t))
            .ToList();
        Assert.IsEmpty(stale, "The reset names tables the model no longer has:\n" + string.Join("\n", stale));
    }

    [TestMethod]
    public void ChildrenAreDeletedBeforeTheirParents()
    {
        var order = TestDataReset.TablesInDeleteOrder.Select((t, i) => (t, i)).ToDictionary(x => x.t, x => x.i);
        var model = ModelInspection.AppModel();
        var wrong = new List<string>();

        foreach (var foreignKey in model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            var child = foreignKey.DeclaringEntityType.GetTableName()!;
            var parent = foreignKey.PrincipalEntityType.GetTableName()!;
            if (child != parent && order.TryGetValue(child, out var c) && order.TryGetValue(parent, out var p) && c > p)
            {
                wrong.Add($"{child} must come before {parent}");
            }
        }

        Assert.IsEmpty(wrong, string.Join("\n", wrong));
    }

    [TestMethod]
    public void TheGuardCatchesANewTable()
    {
        var uncovered = Uncovered(["Orders", "AspNetUsers"], ["AspNetUsers"], []);
        CollectionAssert.AreEqual(new[] { "Orders" }, uncovered);
    }

    private static HashSet<string> ModelTables() =>
        ModelInspection.AppModel().GetEntityTypes()
            .Select(e => e.GetTableName())
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

    internal static List<string> Uncovered(IEnumerable<string> tables, IEnumerable<string> reset, IEnumerable<string> kept)
    {
        var covered = reset.Concat(kept).ToHashSet(StringComparer.Ordinal);
        return tables.Where(t => !covered.Contains(t)).Order(StringComparer.Ordinal).ToList();
    }
}
