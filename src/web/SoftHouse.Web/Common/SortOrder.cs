namespace SoftHouse.Web.Common;

/// <summary>What a list is ordered by, as it stands in the address: "Since", or "Since-desc" from the last.</summary>
public readonly record struct SortOrder<TSort>(TSort By, bool Descending)
    where TSort : struct, Enum
{
    private const string Backwards = "-desc";

    /// <summary>The order in the address; the first one of the enum when there is none, or one nobody knows.</summary>
    public static SortOrder<TSort> Parse(string? text)
    {
        var descending = text?.EndsWith(Backwards, StringComparison.Ordinal) == true;
        var name = descending ? text![..^Backwards.Length] : text;
        return Enum.TryParse<TSort>(name, out var by) && Enum.IsDefined(by)
            ? new(by, descending)
            : default;
    }

    /// <summary>After a click on a heading: ascending, and the other way round when it already is.</summary>
    public SortOrder<TSort> Choose(TSort by) =>
        new(by, EqualityComparer<TSort>.Default.Equals(By, by) && !Descending);

    /// <summary>Null for the usual order, which needs no place in the address.</summary>
    public string? ToAddress() =>
        this == default ? null
        : Descending ? By + Backwards
        : By.ToString();
}
