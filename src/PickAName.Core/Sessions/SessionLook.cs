namespace PickAName.Core.Sessions;

/// <summary>
/// How a session looks on its host screens and phones (data entity RaffleSession.look, CAP-07). Name
/// stickers comes first, so the default value is the default look (CAP-07-BR-01).
/// </summary>
public enum SessionLook
{
    NameStickers,
    GameShow,
    PrizeBalls,
    Classic,
}
