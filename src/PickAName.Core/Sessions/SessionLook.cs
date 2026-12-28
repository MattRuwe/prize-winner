namespace PickAName.Core.Sessions;

/// <summary>
/// How a session looks on its host screens and phones (data entity RaffleSession.look, CAP-07), in the order the
/// create form lists them (CAP-07 UI table). A look with a <see cref="SeasonAttribute"/> is on offer only in its
/// season, and then comes first. The holiday looks are before the season looks, so a holiday's is the default look
/// while both are in season (CAP-07-BR-14). A season look is in season every day of the year.
/// To add one, put its value where its comment is and follow docs/dev/adding-a-look.md.
/// </summary>
public enum SessionLook
{
    NameStickers,

    GameShow,

    PrizeBalls,

    Arcade,

    SpaceLaunch,

    Carnival,

    MovieNight,

    Campfire,

    Corkboard,

    [Season(10, 1, 10, 31)]
    Halloween,

    [Season(12, 1, 1, 6)]
    WinterHolidays,

    [Season(3, 1, 5, 31)]
    Spring,

    [Season(6, 1, 8, 31)]
    Summer,

    [Season(9, 1, 11, 30)]
    Fall,

    // Its last day is the last of February, in a leap year too.
    [Season(12, 1, 2, 29)]
    Winter,

    WarpSpeed,
}
