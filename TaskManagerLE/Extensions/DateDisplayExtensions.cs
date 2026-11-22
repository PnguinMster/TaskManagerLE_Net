namespace TaskManagerLE.Extensions;

// The date formats people see, in one place, so every page writes dates the same way.
// DateTime values are stored in UTC, so the DateTime overloads convert to local (server) time
// themselves: pass the *Utc value straight in. DateOnly values are calendar dates and need no conversion.
// (Machine formats like "yyyy-MM-dd" in data-* attributes for site.js are not display formats.)
public static class DateDisplayExtensions
{
    private const string ShortFormat = "MMM d";              // "Nov 20": due dates on cards and rows, "Deleted Nov 20"
    private const string LongFormat = "MMM d, yyyy";         // "Nov 20, 2026": headings, "Created ..." lines
    private const string DateTimeFormat = "MMM d, h:mm tt";  // "Nov 20, 3:45 PM": when something happened

    public static string ToShortDisplay(this DateOnly date) => date.ToString(ShortFormat);

    // EF Core reads DateTimes back with Kind = Unspecified; ToLocalTime() treats those as UTC, which they are.
    public static string ToShortDisplay(this DateTime utcDateTime) => utcDateTime.ToLocalTime().ToString(ShortFormat);

    public static string ToLongDisplay(this DateOnly date) => date.ToString(LongFormat);

    public static string ToLongDisplay(this DateTime utcDateTime) => utcDateTime.ToLocalTime().ToString(LongFormat);

    public static string ToDateTimeDisplay(this DateTime utcDateTime) => utcDateTime.ToLocalTime().ToString(DateTimeFormat);
}
