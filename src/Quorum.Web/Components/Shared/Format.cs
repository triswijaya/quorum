using System.Globalization;

namespace Quorum.Web.Components.Shared;

public static class Format
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-GB");

    // shortcut: times show in the web server's time zone; a real app would use each viewer's zone.
    public static string Date(DateTimeOffset value) => value.ToLocalTime().ToString("d MMM yyyy", English);

    public static string Time(DateTimeOffset value) => value.ToLocalTime().ToString("HH:mm", English);

    public static string DateTime(DateTimeOffset value) => value.ToLocalTime().ToString("d MMM yyyy, HH:mm", English);

    public static string Score(double value) => value.ToString("0.0", English);
}
