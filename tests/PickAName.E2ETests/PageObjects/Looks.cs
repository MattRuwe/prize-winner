namespace PickAName.E2ETests.PageObjects;

/// <summary>
/// The looks as a page names them in <c>data-look</c> and the picker in its test ids (CAP-07-BR-01), and the one list the
/// look tests take their rows from (more-looks plan B6): <c>[DynamicData(nameof(Looks.FunRows), typeof(Looks))]</c>.
/// A new look is a constant and a line in <see cref="Known"/>.
/// </summary>
public static class Looks
{
    public const string NameStickers = "name-stickers";
    public const string GameShow = "game-show";
    public const string PrizeBalls = "prize-balls";
    public const string Arcade = "arcade";
    public const string SpaceLaunch = "space-launch";
    public const string Carnival = "carnival";
    public const string MovieNight = "movie-night";
    public const string Campfire = "campfire";
    public const string Corkboard = "corkboard";
    public const string Halloween = "halloween";
    public const string WinterHolidays = "winter-holidays";
    public const string Spring = "spring";
    public const string Summer = "summer";
    public const string Fall = "fall";
    public const string Winter = "winter";
    public const string Classic = "classic";

    /// <summary>
    /// A look, its label in the picker, and for a seasonal one a day it is the default look. A holiday look also names the
    /// season look on offer that day.
    /// </summary>
    public sealed record Look(string Name, string Label, string? InSeason = null, string? Alongside = null);

    /// <summary>In the order the picker shows them (CAP-07 UI table), the seasonal ones aside: those come first.</summary>
    private static readonly Look[] Known =
    [
        new(NameStickers, "Name stickers"),
        new(GameShow, "Game show"),
        new(PrizeBalls, "Prize balls"),
        new(Arcade, "Arcade"),
        new(SpaceLaunch, "Space launch"),
        new(Carnival, "Carnival"),
        new(MovieNight, "Movie night"),
        new(Campfire, "Campfire"),
        new(Corkboard, "Corkboard"),
        new(Halloween, "Halloween", InSeason: "2026-10-15", Alongside: Fall),
        new(WinterHolidays, "Winter holidays", InSeason: "2026-12-26", Alongside: Winter),
        new(Spring, "Spring", InSeason: "2026-03-15"),
        new(Summer, "Summer", InSeason: "2026-07-15"),
        new(Fall, "Fall", InSeason: "2026-11-15"),
        new(Winter, "Winter", InSeason: "2027-02-15"),
        new(Classic, "Classic"),
    ];

    public static readonly string[] All = Known.Select(l => l.Name).ToArray();

    /// <summary>Every look but Classic: the ones with a name board and confetti (CAP-07, glossary "fun look").</summary>
    public static readonly string[] Fun = All.Where(l => l != Classic).ToArray();

    public static IEnumerable<object[]> AllRows => All.Select(l => new object[] { l });

    public static IEnumerable<object[]> FunRows => Fun.Select(l => new object[] { l });

    /// <summary>Every look on a desktop screen and on a phone-sized one: look, width, height.</summary>
    public static IEnumerable<object[]> AllRowsAtBothSizes =>
        All.Select(l => new object[] { l, 1280, 800 }).Concat(All.Select(l => new object[] { l, 375, 667 }));

    /// <summary>A day in the look's season, or null for a year-round look (CAP-07-BR-14).</summary>
    public static string? SeasonDayOf(string look) => Known.Single(l => l.Name == look).InSeason;

    /// <summary>
    /// What the create form offers on this look's day, in order (CAP-07-BR-01, BR-14). A year-round look's day is the one
    /// every test starts on, in spring.
    /// </summary>
    public static Look[] Offered(string look = Spring)
    {
        var first = Known.Single(l => l.Name == (SeasonDayOf(look) is null ? Spring : look));
        return [first, .. Known.Where(l => l.Name == first.Alongside), .. Known.Where(l => l.InSeason is null)];
    }

    /// <summary>The page's root, which alone carries its look (session-looks plan A2).</summary>
    public static ILocator Root(IPage page) => page.Locator("[data-look]");

    /// <summary>Waits until the page shows in this look: one root, with this look's name.</summary>
    public static async Task ExpectAsync(IPage page, string look, float? timeoutMs = null)
    {
        await Assertions.Expect(Root(page)).ToHaveCountAsync(1, new() { Timeout = timeoutMs });
        await Assertions.Expect(Root(page)).ToHaveAttributeAsync("data-look", look, new() { Timeout = timeoutMs });
    }
}
