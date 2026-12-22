using PickAName.E2ETests.Fixtures;

namespace PickAName.E2ETests.PageObjects;

/// <summary>The home page at <c>/</c>.</summary>
public sealed class HomePage(IPage page)
{
    public ILocator Root => page.GetByTestId("home");

    public async Task<IResponse?> OpenAsync() => await page.GotoAsync($"{TestConfig.BaseUrl}/");
}
