namespace SoftHouse.SharedKernel.Paging;

/// <summary>
/// Which page of a list to read. Out-of-range numbers are brought into range instead of refused. A query reads one
/// row more than the page holds, which tells whether there is a next page without counting the table:
/// <code>
/// var rows = await query.Skip(page.Skip).Take(page.Take).ToListAsync(ct);
/// return page.ToSlice(rows);
/// </code>
/// </summary>
public sealed record PageRequest
{
    private const int DefaultSize = 20;
    public const int MaxSize = 200;

    /// <summary>The last page whose <see cref="Skip"/> still fits an int.</summary>
    private const int MaxPage = int.MaxValue / MaxSize;

    public PageRequest(int page = 1, int size = DefaultSize)
    {
        Page = Math.Clamp(page, 1, MaxPage);
        Size = Math.Clamp(size, 1, MaxSize);
    }

    public int Page { get; }

    public int Size { get; }

    public int Skip => (Page - 1) * Size;

    /// <summary>The page and the one row that says there is more.</summary>
    public int Take => Size + 1;

    public Slice<T> ToSlice<T>(IReadOnlyList<T> rows) =>
        new([.. rows.Take(Size)], rows.Count > Size);
}
