using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>
/// CAP-03 Phase 1: with no accounts, anyone can open the home page. This proves who can open it,
/// not its words (PR-TEST-17).
/// </summary>
[TestClass]
public class HomePageTests : PlaywrightTestBase
{
    [TestMethod]
    public async Task HomeOpensWithoutSigningIn()
    {
        var home = new HomePage(Page);

        var response = await home.OpenAsync();

        Assert.IsNotNull(response);
        Assert.AreEqual(200, response.Status);
        // No redirect anywhere: the request that answered is the one for "/".
        Assert.IsNull(response.Request.RedirectedFrom, "The home page redirected.");
        await Expect(Page).ToHaveURLAsync($"{BaseUrl}/");
        await Expect(home.Root).ToBeVisibleAsync();
    }
}
