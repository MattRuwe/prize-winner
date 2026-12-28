using MudBlazor;

namespace PickAName.UI.Components.Layout;

/// <summary>
/// The one theme object MudBlazor has. It is the defaults under every look, in the same colors as :root in app.css: each
/// look (CAP-07) sets the same CSS variables over it in wwwroot/css/looks, so nothing shows in these colors unless a look
/// leaves one out (LookStylesGuardTests).
/// </summary>
public static class PickANameTheme
{
    private static readonly string[] Display = ["Georgia", "serif"];
    private static readonly string[] Body = ["Helvetica Neue", "Arial", "sans-serif"];

    public static MudTheme Theme { get; } = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#1D2050",
            PrimaryContrastText = "#FFFFFF",
            Secondary = "#4B4F86",
            SecondaryContrastText = "#FFFFFF",
            // Gold is for drawing: Show Winner, and the winner.
            Warning = "#FFC233",
            WarningContrastText = "#1D2050",
            Background = "#F1F2FB",
            Surface = "#FFFFFF",
            AppbarBackground = "rgba(0,0,0,0)",
            AppbarText = "#1D2050",
            TextPrimary = "#1D2050",
            TextSecondary = "#4B4F86",
            ActionDefault = "#1D2050",
            ActionDisabled = "#7A7EA8",
            ActionDisabledBackground = "#DFE1F2",
            LinesInputs = "#8F93C4",
            Divider = "#D5D8EE",
            Error = "#B3261E",
            ErrorContrastText = "#FFFFFF",
            Info = "#1D2050",
        },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = Body },
            H1 = new H1Typography { FontFamily = Display, FontWeight = "400", LetterSpacing = "-0.01em" },
            H2 = new H2Typography { FontFamily = Display, FontWeight = "400", LetterSpacing = "-0.01em" },
            H3 = new H3Typography { FontFamily = Display, FontWeight = "400", LetterSpacing = "0" },
            H4 = new H4Typography { FontFamily = Display, FontWeight = "400", LetterSpacing = "0" },
            H5 = new H5Typography { FontFamily = Display, FontWeight = "400", LetterSpacing = "0" },
            H6 = new H6Typography { FontFamily = Display, FontWeight = "400", LetterSpacing = "0" },
            Button = new ButtonTypography { FontFamily = Body, FontWeight = "700", TextTransform = "none", LetterSpacing = "0" },
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "4px" },
    };
}
