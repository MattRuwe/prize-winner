using MudBlazor;

namespace PickAName.UI.Components.Layout;

/// <summary>
/// The site's one theme: a dark night-indigo ground for projectors in dim rooms, raffle-ticket red
/// for the main actions, and gold kept for winners (app.css holds the same colors as CSS variables).
/// </summary>
public static class PickANameTheme
{
    private static readonly string[] Display = ["Big Shoulders Display", "Atkinson Hyperlegible", "sans-serif"];
    private static readonly string[] Body = ["Atkinson Hyperlegible", "Helvetica Neue", "Arial", "sans-serif"];

    public static MudTheme Theme { get; } = new()
    {
        PaletteDark = new PaletteDark
        {
            Primary = "#D6334C",
            PrimaryContrastText = "#FFFFFF",
            Secondary = "#B9C8FF",
            Background = "#171A45",
            Surface = "#232766",
            AppbarBackground = "rgba(0,0,0,0)",
            AppbarText = "#FFFFFF",
            TextPrimary = "#F3F4FF",
            TextSecondary = "#B9C8FF",
            ActionDefault = "#B9C8FF",
            ActionDisabled = "rgba(243,244,255,0.45)",
            // Opaque, so the starfield never shows through a disabled Show Winner.
            ActionDisabledBackground = "#2B2F6B",
            LinesInputs = "#8E9BD6",
            Divider = "rgba(185,200,255,0.2)",
            Error = "#FF7A8A",
            ErrorContrastText = "#171A45",
            Info = "#7FA0FF",
            Warning = "#FFC233",
        },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = Body },
            H1 = new H1Typography { FontFamily = Display, FontWeight = "800", LetterSpacing = "0" },
            H2 = new H2Typography { FontFamily = Display, FontWeight = "800", LetterSpacing = "0" },
            H3 = new H3Typography { FontFamily = Display, FontWeight = "800", LetterSpacing = "0" },
            H4 = new H4Typography { FontFamily = Display, FontWeight = "800", LetterSpacing = "0.01em" },
            H5 = new H5Typography { FontFamily = Display, FontWeight = "800", LetterSpacing = "0.01em" },
            H6 = new H6Typography { FontFamily = Display, FontWeight = "800", LetterSpacing = "0.01em" },
            Button = new ButtonTypography { FontFamily = Body, FontWeight = "700", TextTransform = "none", LetterSpacing = "0.01em" },
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "6px" },
    };
}
