using MudBlazor;

namespace Quorum.Web.Components.Layout;

/// <summary>
/// Colors and type for MudBlazor components (dialogs, snackbars), matching the CSS tokens in wwwroot/app.css.
/// </summary>
public static class QuorumTheme
{
    private static readonly string[] SystemFont = ["system-ui", "-apple-system", "BlinkMacSystemFont", "Helvetica Neue", "sans-serif"];

    public static readonly MudTheme Theme = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#0B6B72",
            Secondary = "#8944AB",
            Background = "#F5F5F7",
            Surface = "#FFFFFF",
            TextPrimary = "#1D1D1F",
            TextSecondary = "#6E6E73",
            Success = "#248A3D",
            Warning = "#B25000",
            Error = "#D70015",
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "14px" },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = SystemFont },
            Button = new ButtonTypography { FontFamily = SystemFont, FontWeight = "600", TextTransform = "none" },
        },
    };
}
