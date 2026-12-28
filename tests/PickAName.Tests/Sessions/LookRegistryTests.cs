using PickAName.Core.Sessions;
using PickAName.UI.Components.Looks;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-07-BR-01: each look's label, and the data-look value its files go by (session-looks plan A2).</summary>
[TestClass]
public class LookRegistryTests
{
    [TestMethod]
    [DataRow(SessionLook.NameStickers, "name-stickers", "Name stickers")]
    [DataRow(SessionLook.GameShow, "game-show", "Game show")]
    [DataRow(SessionLook.PrizeBalls, "prize-balls", "Prize balls")]
    [DataRow(SessionLook.Arcade, "arcade", "Arcade")]
    [DataRow(SessionLook.SpaceLaunch, "space-launch", "Space launch")]
    [DataRow(SessionLook.Carnival, "carnival", "Carnival")]
    [DataRow(SessionLook.MovieNight, "movie-night", "Movie night")]
    [DataRow(SessionLook.Campfire, "campfire", "Campfire")]
    [DataRow(SessionLook.Corkboard, "corkboard", "Corkboard")]
    [DataRow(SessionLook.Halloween, "halloween", "Halloween")]
    [DataRow(SessionLook.WinterHolidays, "winter-holidays", "Winter holidays")]
    [DataRow(SessionLook.Spring, "spring", "Spring")]
    [DataRow(SessionLook.Summer, "summer", "Summer")]
    [DataRow(SessionLook.Fall, "fall", "Fall")]
    [DataRow(SessionLook.Winter, "winter", "Winter")]
    [DataRow(SessionLook.WarpSpeed, "warp-speed", "Warp speed")]
    public void EachLookHasItsAttributeAndLabel(SessionLook look, string attribute, string label)
    {
        Assert.AreEqual(attribute, LookRegistry.Attribute(look));
        Assert.AreEqual(label, LookRegistry.Of(look).Label);
    }

    // CAP-07-BR-01. LookStylesGuardTests has the rest of a look's parts.
    [TestMethod]
    public void EveryLookHasItsOwnAttributeAndLabel()
    {
        var looks = Enum.GetValues<SessionLook>();

        CollectionAssert.AreEqual(looks, LookRegistry.All.Select(p => p.Look).ToArray());
        Assert.HasCount(looks.Length, LookRegistry.All.Select(p => p.Attribute).Distinct().ToArray());
        Assert.HasCount(looks.Length, LookRegistry.All.Select(p => p.Label).Distinct().ToArray());
    }
}
