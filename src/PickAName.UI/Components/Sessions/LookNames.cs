using PickAName.Core.Sessions;

namespace PickAName.UI.Components.Sessions;

/// <summary>
/// What a look is called on a page (session-looks plan A2): the value of the <c>data-look</c> attribute
/// the styles go by, and the label people read (CAP-07-BR-01).
/// </summary>
public static class LookNames
{
    /// <summary>
    /// The page's <c>data-look</c> value. A page with no session's look to follow (null) is Name stickers
    /// (CAP-07-BR-03).
    /// </summary>
    public static string Attribute(SessionLook? look) => (look ?? SessionLook.NameStickers) switch
    {
        SessionLook.NameStickers => "name-stickers",
        SessionLook.GameShow => "game-show",
        SessionLook.PrizeBalls => "prize-balls",
        SessionLook.Classic => "classic",
        _ => throw new ArgumentOutOfRangeException(nameof(look), look, "This look has no data-look value."),
    };

    /// <summary>The look's name, in the spec's words.</summary>
    public static string Label(SessionLook look) => look switch
    {
        SessionLook.NameStickers => "Name stickers",
        SessionLook.GameShow => "Game show",
        SessionLook.PrizeBalls => "Prize balls",
        SessionLook.Classic => "Classic",
        _ => throw new ArgumentOutOfRangeException(nameof(look), look, "This look has no label."),
    };

    /// <summary>The small picture of the look in the picker, under <c>wwwroot</c> (CAP-07-UC-01 step 1).</summary>
    public static string Picture(SessionLook look) => $"looks/{Attribute(look)}.svg";
}
