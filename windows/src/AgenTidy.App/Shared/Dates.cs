using System.Globalization;

namespace AgenTidy.App;

/// Dates in English like the rest of the app, on the clock the user chose in Windows.
public static class Dates
{
    private static string Clock => CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('H') ? "HH:mm" : "h:mm tt";

    public static string Time(this DateTimeOffset date) => Write(date, Clock);

    /// "December 24 at 15:32"
    public static string Full(this DateTimeOffset date) => Write(date, $"MMMM d 'at' {Clock}");

    /// The time today, the day before that.
    public static string Brief(this DateTimeOffset date) => date.LocalDateTime.Date == DateTime.Today ? date.Time() : Write(date, "MMM d");

    /// "2 minutes ago"
    public static string Ago(this DateTimeOffset date)
    {
        var passed = DateTimeOffset.Now - date;
        return passed switch
        {
            { TotalMinutes: < 1 } => "just now",
            { TotalHours: < 1 } => Count((int)passed.TotalMinutes, "minute"),
            { TotalDays: < 1 } => Count((int)passed.TotalHours, "hour"),
            _ => Count((int)passed.TotalDays, "day")
        };
    }

    private static string Count(int count, string unit) => count == 1 ? $"1 {unit} ago" : $"{count} {unit}s ago";

    private static string Write(DateTimeOffset date, string pattern) => date.LocalDateTime.ToString(pattern, CultureInfo.InvariantCulture);
}
