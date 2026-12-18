using System.Globalization;
using System.Text.RegularExpressions;

namespace SoftHouse.Web.Common;

/// <summary>How values look on every page.</summary>
public static partial class Format
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    private static readonly NumberFormatInfo Grouped = new() { NumberGroupSeparator = "\u00a0" };

    public static string Day(DateOnly day) => day.ToString("d MMM yyyy", Culture);

    public static string Day(DateTime time) => Day(DateOnly.FromDateTime(time));

    public static string Time(DateTime time) => time.ToString("d MMM yyyy, HH:mm", Culture);

    public static string Month(DateOnly month) => month.ToString("MMMM yyyy", Culture);

    /// <summary>Two letters, as in a calendar.</summary>
    public static string Weekday(DateOnly day) => day.ToString("ddd", Culture)[..2];

    /// <summary>For a screen reader: "Wednesday, 16 December 2026".</summary>
    public static string Spoken(DateOnly day) => day.ToString("dddd, d MMMM yyyy", Culture);

    public static string Number(decimal? value) => value?.ToString("#,0.##", Grouped) ?? "-";

    public static string Money(decimal? value, object? currency) =>
        value is null
            ? "-"
            : $"{value.Value.ToString(value % 1 == 0 ? "#,0" : "#,0.00", Grouped)}\u00a0{currency}";

    /// <summary>A name from the API as people read it: "OnHold" is "On hold".</summary>
    public static string Words(object? value)
    {
        var name = value?.ToString() ?? "";
        if (name is "" or "DevOps")
            return name;
        var words = WordStart().Replace(name, " $1").ToLowerInvariant();
        return char.ToUpperInvariant(words[0]) + words[1..];
    }

    /// <summary>A phone number as a link dials it: the digits, and the plus in front.</summary>
    public static string Dial(string phone) =>
        string.Concat(phone.Where(c => char.IsAsciiDigit(c) || c == '+'));

    /// <summary>Up to two letters for the round badge of a person.</summary>
    public static string Initials(string? name) =>
        string.Concat(
            (name ?? "")
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2)
                .Select(word => char.ToUpperInvariant(word[0]))
        );

    [GeneratedRegex("(?<!^)([A-Z])")]
    private static partial Regex WordStart();
}
