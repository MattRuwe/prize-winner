using PickAName.UI.Components.Looks;

namespace PickAName.Tests.Web;

/// <summary>The made-up names on the home and create pages (PR-UI-14).</summary>
[TestClass]
public class SampleNamesTests
{
    [TestMethod]
    public void EveryNameFitsAndIsListedOnce()
    {
        CollectionAssert.AllItemsAreUnique(SampleNames.All.ToArray());
        CollectionAssert.AreEqual(Array.Empty<string>(),
            SampleNames.All.Where(n => n.Length is 0 or > SampleNames.MaxLength).ToArray());
    }

    [TestMethod]
    public void ADrawFillsThePictureWithoutRepeatsAndTheNextOneDiffers()
    {
        var first = SampleNames.Draw();

        Assert.HasCount(SampleNames.Count, first);
        CollectionAssert.AllItemsAreUnique(first);
        CollectionAssert.IsSubsetOf(first, SampleNames.All.ToArray());
        // The same 15 names in the same order twice is less likely than one in 10^25.
        CollectionAssert.AreNotEqual(first, SampleNames.Draw());
    }
}
