using SoftHouse.Web.Components.Ui;

namespace SoftHouse.Web.Tests;

public sealed class SuggestionsTests
{
    private readonly Suggestions<string> _suggestions = new();

    [Fact]
    public void A_late_answer_does_not_replace_a_newer_one()
    {
        var first = _suggestions.Ask();
        var second = _suggestions.Ask();

        _suggestions.Answer(second, "oak", new Slice<string>(["Oak"], false));
        _suggestions.Answer(first, "o", new Slice<string>(["Onyx", "Oak"], true));

        Assert.Equal(["Oak"], _suggestions.Rows);
        Assert.False(_suggestions.HasMore);
        Assert.Equal("oak", _suggestions.FoundWith);
    }

    [Fact]
    public void An_early_answer_to_the_previous_text_is_dropped_while_the_next_is_awaited()
    {
        var first = _suggestions.Ask();
        _suggestions.Ask();

        _suggestions.Answer(first, "o", new Slice<string>(["Onyx"], false));

        Assert.Empty(_suggestions.Rows);
        Assert.True(_suggestions.Searching);
    }

    [Fact]
    public void Typing_lets_go_of_the_picked_item()
    {
        _suggestions.Pick("Oak", "Oak");

        _suggestions.Type("Oak M");

        Assert.Null(_suggestions.Picked);
        Assert.Equal("Oak M", _suggestions.Text);
    }

    [Fact]
    public void An_answer_that_comes_after_picking_changes_nothing()
    {
        var run = _suggestions.Ask();
        _suggestions.Pick("Oak", "Oak");

        _suggestions.Answer(run, "o", new Slice<string>(["Onyx"], false));

        Assert.Equal("Oak", _suggestions.Picked);
        Assert.Empty(_suggestions.Rows);
        Assert.False(_suggestions.Searching);
    }

    [Fact]
    public void A_failed_call_leaves_nothing_to_pick_from()
    {
        _suggestions.Answer(_suggestions.Ask(), "o", new Slice<string>(["Onyx"], true));

        _suggestions.Answer(_suggestions.Ask(), "oa", null);

        Assert.Empty(_suggestions.Rows);
        Assert.False(_suggestions.HasMore);
        Assert.Null(_suggestions.FoundWith);
    }
}
