namespace PickAName.E2ETests.PageObjects;

/// <summary>
/// The four looks as a page names them in <c>data-look</c> and the picker in its test ids (CAP-07-BR-01).
/// Constants, so a test can name them in a <c>[DataRow]</c>.
/// </summary>
public static class Looks
{
    public const string NameStickers = "name-stickers";
    public const string GameShow = "game-show";
    public const string PrizeBalls = "prize-balls";
    public const string Classic = "classic";

    /// <summary>In the order the picker shows them (CAP-07 UI table).</summary>
    public static readonly string[] All = [NameStickers, GameShow, PrizeBalls, Classic];

    /// <summary>The page's root, which alone carries its look (session-looks plan A2).</summary>
    public static ILocator Root(IPage page) => page.Locator("[data-look]");

    /// <summary>Waits until the page shows in this look: one root, with this look's name.</summary>
    public static async Task ExpectAsync(IPage page, string look, float? timeoutMs = null)
    {
        await Assertions.Expect(Root(page)).ToHaveCountAsync(1, new() { Timeout = timeoutMs });
        await Assertions.Expect(Root(page)).ToHaveAttributeAsync("data-look", look, new() { Timeout = timeoutMs });
    }
}
