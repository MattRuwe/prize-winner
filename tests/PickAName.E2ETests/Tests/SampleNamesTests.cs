using System.Net;
using System.Text.RegularExpressions;
using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>
/// The made-up names around "Your name" on the home and create pages (PR-UI-14): new ones each visit, and the same ones
/// from the page the server sends until the visitor leaves it.
/// </summary>
[TestClass]
public partial class SampleNamesTests : PlaywrightTestBase
{
    [TestMethod]
    [DataRow("/")]
    [DataRow("/new")]
    public async Task NamesStayWhileThePageConnectsAndChangeOnTheNextVisit(string path)
    {
        var first = await VisitAsync(path);
        var second = await VisitAsync(path);

        CollectionAssert.AreNotEqual(first, second, "The second visit had the same names.");
    }

    [TestMethod]
    public async Task NamesStayWhenAnotherLookIsPicked()
    {
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        await form.PickLookAsync(Looks.PrizeBalls);
        await Looks.ExpectAsync(Page, Looks.PrizeBalls);
        var balls = await ShownAsync();

        await form.PickLookAsync(Looks.Corkboard);
        await Looks.ExpectAsync(Page, Looks.Corkboard);

        CollectionAssert.AreEqual(balls, await ShownAsync());
    }

    // The names once connected, checked against the ones in the page as the server sent it.
    private async Task<string[]> VisitAsync(string path)
    {
        var response = await Page.GotoAsync(BaseUrl + path);
        var sent = SentName().Matches(await response!.TextAsync()).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToArray();
        await Expect(Page.Locator("[data-interactive=yes]")).ToBeVisibleAsync();

        var shown = await ShownAsync();
        Assert.IsGreaterThanOrEqualTo(9, shown.Length, "The picture has hardly any names.");
        CollectionAssert.AreEqual(sent, shown, "The names changed when the page connected.");
        return shown;
    }

    private async Task<string[]> ShownAsync() =>
        [.. await Page.Locator(".sky-still .nb-text").AllTextContentsAsync()];

    [GeneratedRegex("<span class=\"nb-text\">([^<]+)</span>")]
    private static partial Regex SentName();
}
