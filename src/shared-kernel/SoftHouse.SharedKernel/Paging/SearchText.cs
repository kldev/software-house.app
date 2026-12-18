namespace SoftHouse.SharedKernel.Paging;

/// <summary>
/// What somebody typed to find a row of a list. Like <see cref="PageRequest"/>, it is brought into shape instead of
/// refused.
/// </summary>
public static class SearchText
{
    /// <summary>As long as the longest name or title there is to find.</summary>
    public const int MaxLength = 200;

    /// <summary>Without stray spaces and control characters; null when nothing is left, which means "any".</summary>
    public static string? Normalize(string? value)
    {
        // PostgreSQL refuses a text with a zero character, so control characters separate words like spaces do.
        var words = string.Concat((value ?? "").Select(c => char.IsControl(c) ? ' ' : c))
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var text = string.Join(' ', words);
        if (text.Length > MaxLength)
            text = text[..MaxLength].TrimEnd();
        return text.Length == 0 ? null : text;
    }
}
