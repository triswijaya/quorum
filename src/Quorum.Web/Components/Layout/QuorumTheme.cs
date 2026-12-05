using MudBlazor;

namespace Quorum.Web.Components.Layout;

/// <summary>
/// Design tokens for MudBlazor components. Colors that MudBlazor does not cover
/// (sandbox banner, tally pips) live as CSS variables at the top of wwwroot/app.css.
/// </summary>
public static class QuorumTheme
{
    private const string Ink = "#16202B";
    private const string InkMuted = "#5B6675";
    private const string Canvas = "#F2F4F7";
    private const string Line = "#DCE1E7";
    private const string Teal = "#0B5D63";
    private const string Plum = "#6B3B73";

    private static readonly string[] Display = ["Schibsted Grotesk", "system-ui", "sans-serif"];
    private static readonly string[] Body = ["Public Sans", "system-ui", "sans-serif"];

    public static readonly MudTheme Theme = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = Teal,
            Secondary = Plum,
            Background = Canvas,
            Surface = "#FFFFFF",
            TextPrimary = Ink,
            TextSecondary = InkMuted,
            LinesDefault = Line,
            TableLines = Line,
            Divider = Line,
            Success = "#2E7D4F",
            Warning = "#A86A12",
            Error = "#B3261E",
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "10px" },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = Body },
            H1 = new H1Typography { FontFamily = Display, FontSize = "2rem", FontWeight = "700", LetterSpacing = "-0.02em", LineHeight = "1.2" },
            H2 = new H2Typography { FontFamily = Display, FontSize = "1.5rem", FontWeight = "700", LetterSpacing = "-0.015em", LineHeight = "1.25" },
            H3 = new H3Typography { FontFamily = Display, FontSize = "1.25rem", FontWeight = "600", LetterSpacing = "-0.01em", LineHeight = "1.3" },
            H4 = new H4Typography { FontFamily = Display, FontSize = "2rem", FontWeight = "700", LetterSpacing = "-0.02em", LineHeight = "1.2" },
            H6 = new H6Typography { FontFamily = Display, FontSize = "1.125rem", FontWeight = "600", LetterSpacing = "-0.01em" },
            Button = new ButtonTypography { FontFamily = Body, FontWeight = "600", TextTransform = "none", LetterSpacing = "0" },
        },
    };
}
