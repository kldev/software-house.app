namespace SoftHouse.Web.Components.Ui;

/// <summary>One page of rows from the API and whether another follows.</summary>
public sealed record Slice<TRow>(IReadOnlyList<TRow> Rows, bool HasMore)
{
    public static Slice<TRow> Of(List<TRow>? rows, bool? hasMore) =>
        new(rows ?? [], hasMore ?? false);
}
