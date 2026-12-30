using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;

namespace Blaizio;

/// <summary>
/// The one tooltip of a <see cref="BaseTree{TItem}"/> that shows the cut-off label under the pointer
/// or the keyboard focus in full. ts/tooltip.ts watches the rows, marks the label as the tooltip's
/// anchor and reports it here; rows whose label fits are never reported. One tooltip for the tree
/// and not one per row, so a long tree costs nothing more. The delay, the provider's skip window
/// and Escape are those of every <see cref="BaseTooltip"/>.
/// </summary>
internal sealed class TreeLabelTooltip : ComponentBase, IAsyncDisposable
{
    private readonly JsInstance _instance = new();
    private DotNetObjectReference<TreeLabelTooltip>? _selfRef;
    private BaseTooltip? _tooltip;
    private string? _value;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    /// <summary>The tree's element. A function: it is captured only after the first render.</summary>
    [Parameter, EditorRequired] public Func<ElementReference> Tree { get; set; } = default!;

    /// <summary>Returns the text of the node with the given value.</summary>
    [Parameter, EditorRequired] public Func<string, string> Text { get; set; } = default!;

    /// <summary>The tooltip surface for a label's text.</summary>
    [Parameter, EditorRequired] public RenderFragment<string> Content { get; set; } = default!;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<BaseTooltip>(0);
        builder.AddComponentParameter(1, nameof(BaseTooltip.ChildContent), (RenderFragment)(tooltip =>
        {
            if (_value is null) return;
            // Keyed by node: a surface stays on the anchor it was opened for, so the next label gets
            // a new one, also while the last is still animating out.
            tooltip.OpenComponent<CascadingValue<string>>(0);
            tooltip.SetKey(_value);
            tooltip.AddComponentParameter(1, nameof(CascadingValue<string>.Value), _value);
            tooltip.AddComponentParameter(2, nameof(CascadingValue<string>.IsFixed), true);
            tooltip.AddComponentParameter(3, nameof(CascadingValue<string>.ChildContent), Content(Text(_value)));
            tooltip.CloseComponent();
        }));
        builder.AddComponentReferenceCapture(2, tooltip => _tooltip = (BaseTooltip)tooltip);
        builder.CloseComponent();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;
        _selfRef = DotNetObjectReference.Create(this);
        await _instance.CreateAsync(Js, "./_content/blaizio.base/dist/tooltip.js", "createLabelTooltip",
            Tree(), _selfRef, _tooltip!.Context.AnchorId, "[data-tree-row]");
    }

    /// <summary>
    /// JS reports the node whose cut-off label is pointed at or focused, or <see langword="null"/>
    /// when there is none any more. Keyboard focus shows the tooltip at once, the pointer after the delay.
    /// </summary>
    [JSInvokable]
    public async Task OnLabelChanged(string? value, bool focused)
    {
        if (_tooltip is not { Context: var tooltip }) return;

        await tooltip.Close.InvokeAsync();
        if (value is null) return;

        _value = value;
        StateHasChanged();
        await (focused ? tooltip.OpenImmediate : tooltip.OpenDelayed).InvokeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _instance.DisposeAsync();
        _selfRef?.Dispose();
    }
}
