using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using PickAName.Core.Sessions;

namespace PickAName.UI.Components.Looks;

/// <summary>
/// One look's own words and markup, for the shared components to place (CAP-07; more-looks plan B1). Each look is one
/// <c>&lt;Name&gt;Look.razor</c> beside this file that inherits it; <see cref="LookRegistry"/> finds them all. Its other
/// files go by <see cref="Attribute"/>: docs/dev/adding-a-look.md lists them.
/// </summary>
public abstract partial class LookParts : ComponentBase
{
    public abstract SessionLook Look { get; }

    /// <summary>The look's name in the picker, in the spec's words (CAP-07-BR-01).</summary>
    public abstract string Label { get; }

    /// <summary>
    /// The look's lettering, as the families of a Google Fonts css2 address, or null for none. The stylesheet names
    /// a fallback for each. The browser fetches only the ones the page uses.
    /// </summary>
    public virtual string? Fonts => null;

    /// <summary>What is inside the still picture on the home and create pages (StillSky.razor), with these names in its places. Decoration only.</summary>
    public abstract RenderFragment StillScene(IReadOnlyList<string> names);

    /// <summary>What the winner's card says before the name (WinnerCard.razor). Classic has no card.</summary>
    public virtual RenderFragment? WinnerWords => null;

    /// <summary>What the entrant's phone shows above their name, on the sticker, tile or ball (EntrantView.razor).</summary>
    public virtual RenderFragment? Badge(bool hasWon) => null;

    /// <summary>The page's <c>data-look</c> value and the name of the look's files: "winter-holidays".</summary>
    public string Attribute => WordStart().Replace(Look.ToString(), "-$0").ToLowerInvariant();

    /// <summary>The small picture in the picker, under <c>wwwroot</c> (CAP-07-UC-01 step 1).</summary>
    public string Picture => $"looks/{Attribute}.svg";

    /// <summary>The look's stylesheet, under <c>wwwroot</c>; Classic's is app.css (null).</summary>
    public string? Styles => Look == SessionLook.Classic ? null : $"css/looks/{Attribute}.css";

    /// <summary>The look's shape for nameboard.js, under <c>wwwroot</c>; Classic uses starfield.js (null).</summary>
    public string? Script => Look == SessionLook.Classic ? null : $"js/looks/{Attribute}.js";

    [GeneratedRegex("(?<!^)[A-Z]")]
    private static partial Regex WordStart();
}
