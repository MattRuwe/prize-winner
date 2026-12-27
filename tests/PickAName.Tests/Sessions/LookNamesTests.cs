using PickAName.Core.Sessions;
using PickAName.UI.Components.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-07-BR-01: the four looks' labels, and the data-look values the styles go by (session-looks plan A2).</summary>
[TestClass]
public class LookNamesTests
{
    [TestMethod]
    [DataRow(SessionLook.NameStickers, "name-stickers", "Name stickers")]
    [DataRow(SessionLook.GameShow, "game-show", "Game show")]
    [DataRow(SessionLook.PrizeBalls, "prize-balls", "Prize balls")]
    [DataRow(SessionLook.Classic, "classic", "Classic")]
    public void EachLookHasItsAttributeAndLabel(SessionLook look, string attribute, string label)
    {
        Assert.AreEqual(attribute, LookNames.Attribute(look));
        Assert.AreEqual(label, LookNames.Label(look));
    }

    // CAP-07-BR-01: exactly four. A look added to the enum with no name of its own fails here.
    [TestMethod]
    public void EveryLookHasItsOwnAttributeAndLabel()
    {
        var looks = Enum.GetValues<SessionLook>();

        Assert.HasCount(4, looks);
        Assert.HasCount(4, looks.Select(l => LookNames.Attribute(l)).Distinct().ToArray());
        Assert.HasCount(4, looks.Select(LookNames.Label).Distinct().ToArray());
    }
}
