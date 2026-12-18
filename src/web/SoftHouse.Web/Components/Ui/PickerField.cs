using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace SoftHouse.Web.Components.Ui;

/// <summary>
/// What <see cref="DateField"/> and <see cref="DateTimeField"/> share: a button that looks like a field and opens a
/// native popover with a calendar. The browser opens and closes it; the server only draws it.
/// </summary>
public abstract class PickerField<TValue> : InputBase<TValue>, IAsyncDisposable
{
    private IJSObjectReference? _module;
    private string? _focus;
    private bool _reveal;

    [Inject]
    private IJSRuntime Js { get; set; } = null!;

    [Parameter]
    public string Placeholder { get; set; } = "Pick a day";

    /// <summary>Unique per field: the id of the popover and the name of the anchor it opens at.</summary>
    protected string PopoverId { get; } = $"picker-{Guid.NewGuid():N}";

    protected ElementReference Popover { get; set; }

    protected Calendar? Calendar { get; set; }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_module is not null)
                await _module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // The browser is gone, and the module with it.
        }

        GC.SuppressFinalize(this);
    }

    protected void Opened()
    {
        Calendar?.Reset();
        _focus = Calendar?.FocusedCell;
        _reveal = true;
    }

    /// <summary>Gives this element focus once it is rendered.</summary>
    protected void FocusNext(string elementId) => _focus = elementId;

    /// <summary>Scrolls the picked hour and minute into sight once they are rendered.</summary>
    protected void RevealNext() => _reveal = true;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        try
        {
            if (firstRender)
            {
                _module = await Js.InvokeAsync<IJSObjectReference>(
                    "import",
                    $"./{Assets["Components/Ui/PickerField.js"]}"
                );
                await _module.InvokeVoidAsync("init", Popover);
            }

            if (_module is null || (_focus is null && !_reveal))
                return;
            var focus = _focus;
            (_focus, _reveal) = (null, false);
            await _module.InvokeVoidAsync("rendered", Popover, focus);
        }
        catch (JSDisconnectedException)
        {
            // The browser is gone; there is nothing to focus.
        }
    }

    /// <summary>Never called: the value is picked, not typed.</summary>
    protected override bool TryParseValueFromString(
        string? value,
        [MaybeNullWhen(false)] out TValue result,
        [NotNullWhen(false)] out string? validationErrorMessage
    ) => throw new NotSupportedException("The value is picked, not typed.");
}
