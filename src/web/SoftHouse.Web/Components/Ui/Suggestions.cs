namespace SoftHouse.Web.Components.Ui;

/// <summary>
/// What a <see cref="SuggestField{TItem}"/> shows: the text in the field, the item picked and the items to pick from.
/// Typing lets go of the picked item, so the field never shows one name and holds another.
/// </summary>
public sealed class Suggestions<TItem>
    where TItem : class
{
    private int _run;

    public string Text { get; private set; } = "";

    public TItem? Picked { get; private set; }

    public IReadOnlyList<TItem> Rows { get; private set; } = [];

    /// <summary>More match than there are rows.</summary>
    public bool HasMore { get; private set; }

    /// <summary>The text the rows were found with; null before the first answer.</summary>
    public string? FoundWith { get; private set; }

    public bool Searching { get; private set; }

    public void Type(string? text)
    {
        Text = text ?? "";
        Picked = null;
    }

    public void Pick(TItem? item, string text)
    {
        Text = text;
        Picked = item;
        // Whatever is still on its way was asked for before this.
        _run++;
        Searching = false;
    }

    /// <summary>A new question. Only its own answer will be taken.</summary>
    public int Ask()
    {
        Searching = true;
        return ++_run;
    }

    public bool IsCurrent(int run) => run == _run;

    /// <param name="run">What <see cref="Ask"/> gave.</param>
    /// <param name="text">The text asked about.</param>
    /// <param name="slice">Null when the call failed: there is nothing to pick from then.</param>
    public void Answer(int run, string text, Slice<TItem>? slice)
    {
        if (!IsCurrent(run))
            return;
        Searching = false;
        Rows = slice?.Rows ?? [];
        HasMore = slice?.HasMore ?? false;
        FoundWith = slice is null ? null : text;
    }
}
