namespace PickAName.Core.Sessions;

/// <summary>
/// How a session looks on its host screens and phones (data entity RaffleSession.look, CAP-07), in the order the
/// create form lists them (CAP-07 UI table). A look with a <see cref="SeasonAttribute"/> is on offer only in its
/// season, and then comes first. Name stickers is the default look when none is in season (CAP-07-BR-01).
/// To add one, put its value where its comment is and follow docs/dev/adding-a-look.md.
/// </summary>
public enum SessionLook
{
    NameStickers,

    GameShow,

    PrizeBalls,

    // Arcade

    // SpaceLaunch

    // Carnival

    // MovieNight

    // Campfire

    // Corkboard

    // Halloween: [Season(10, 1, 10, 31)]

    [Season(12, 1, 1, 6)]
    WinterHolidays,

    // Summer: [Season(6, 1, 8, 31)]

    Classic,
}
