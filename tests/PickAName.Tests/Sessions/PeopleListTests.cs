using PickAName.Core.Sessions;
using PickAName.UI.Components.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>
/// The Manage people panel's order (CAP-06 UI table: alphabetical, ignoring case) and search
/// (CAP-06-CALC-01; manage-entrants plan A8).
/// </summary>
[TestClass]
public class PeopleListTests
{
    private static PeopleList With(params string[] names)
    {
        var list = new PeopleList();
        list.Update(People(names));
        return list;
    }

    /// <summary>In join order, with ids e-0, e-1 and up.</summary>
    private static EntrantSnapshot[] People(params string[] names) =>
        names.Select((name, i) => new EntrantSnapshot("e-" + i, name, true, false)).ToArray();

    private static void AssertNames(IReadOnlyList<EntrantSnapshot> shown, params string[] expected) =>
        CollectionAssert.AreEqual(expected, shown.Select(e => e.Name).ToArray(), string.Join(", ", shown.Select(e => e.Name)));

    [TestMethod]
    public void AC_06_01_PeopleAreAlphabeticalIgnoringCase() =>
        AssertNames(With("Cy", "ana", "Ben").Matching(null), "ana", "Ben", "Cy");

    // Plan A8: an accented letter sorts with its plain one, not after Z.
    [TestMethod]
    public void AC_06_01_AnAccentedNameSortsWithItsLetter() =>
        AssertNames(With("Zed", "Élan", "Fay", "Eve", "Dee").Matching(null), "Dee", "Élan", "Eve", "Fay", "Zed");

    // Names that sort the same keep one order, by entrant id, whatever order they arrive in. The sort
    // ignores a zero-width joiner.
    [TestMethod]
    public void AC_06_01_ATieIsBrokenByTheEntrantId()
    {
        var first = new EntrantSnapshot("e-1", "A\u200dna", true, false);
        var second = new EntrantSnapshot("e-2", "Ana", true, false);
        var list = new PeopleList();

        list.Update([second, first]);

        CollectionAssert.AreEqual(new[] { first, second }, list.Matching(null).ToArray());
    }

    // AC-06-03, CAP-06-CALC-01's worked example.
    [TestMethod]
    public void AC_06_03_SearchFindsTheTextAnywhereIgnoringCase()
    {
        var list = With("Joana", "Ben", "Ana Ruiz");

        AssertNames(list.Matching("ANA"), "Ana Ruiz", "Joana");
        AssertNames(list.Matching("zed"));
    }

    // CAP-06-CALC-01: an empty search matches everyone; so does one with nothing visible in it.
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("\u200b")]
    public void AC_06_03_AnEmptySearchMatchesEveryone(string? search) =>
        AssertNames(With("Cy", "ana", "Ben").Matching(search), "ana", "Ben", "Cy");

    // CAP-06-CALC-01, CAP-04-CALC-01 step 6: accents typed either way match, but an accent still counts; ß
    // compares as ss.
    [TestMethod]
    public void AC_06_03_SearchComparesNamesAsCap04Does()
    {
        var list = With("Jos\u00e9", "Jose", "Strauß");

        AssertNames(list.Matching("JOSE\u0301"), "Jos\u00e9");
        AssertNames(list.Matching("jose"), "Jose");
        AssertNames(list.Matching("STRAUSS"), "Strauß");
        AssertNames(list.Matching("ß"), "Strauß");
    }

    // AC-06-04, AC-06-06: the list follows the session's entrants.
    [TestMethod]
    public void AC_06_04_AnUpdateReplacesThePeople()
    {
        var list = With("Sam", "Ana");

        list.Update([new EntrantSnapshot("e-1", "Ana", true, true), new EntrantSnapshot("e-2", "Dee", true, false)]);

        CollectionAssert.AreEqual(
            new[] { new EntrantSnapshot("e-1", "Ana", true, true), new EntrantSnapshot("e-2", "Dee", true, false) },
            list.Matching(null).ToArray());
        AssertNames(list.Matching("sam"));
        AssertNames(list.Matching("dee"), "Dee");
    }
}
