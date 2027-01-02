using Bunit;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace Blaizio.Base.Tests;

/// <summary>
/// The C# side of the headless image comparison: the slider role and its ARIA, the position the
/// script calls back with (clamped, controlled, disabled), and the position property that stays
/// what the first render wrote. The pointer and the keyboard are ts/imageCompare.ts, tested in a browser.
/// </summary>
public class ImageCompareRenderTests : BunitContext
{
    public ImageCompareRenderTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    private IRenderedComponent<BaseImageCompare> Compare(Action<ComponentParameterCollectionBuilder<BaseImageCompare>>? more = null) =>
        Render<BaseImageCompare>(p =>
        {
            p.AddChildContent<BaseImageCompareHandle>();
            more?.Invoke(p);
        });

    private static string? Now(IRenderedComponent<BaseImageCompare> cut) => cut.Find("[role=slider]").GetAttribute("aria-valuenow");

    [Fact]
    public void Starts_in_the_middle_as_a_named_slider()
    {
        var cut = Compare();

        var handle = cut.Find("[role=slider]");
        Assert.Equal("Compare images", handle.GetAttribute("aria-label"));
        Assert.Equal("50", handle.GetAttribute("aria-valuenow"));
        Assert.Equal("50%", handle.GetAttribute("aria-valuetext"));
        Assert.Equal("horizontal", handle.GetAttribute("aria-orientation"));
        Assert.Equal("0", handle.GetAttribute("tabindex"));
        Assert.Contains("--bz-image-compare-position:50%", cut.Find("[data-bz-image-compare]").GetAttribute("style"));
    }

    [Theory]
    [InlineData(-20, "0")]
    [InlineData(140, "100")]
    [InlineData(double.NaN, "50")]
    [InlineData(33.4, "33")]
    public async Task A_reported_position_is_kept_between_the_ends(double reported, string shown)
    {
        var cut = Compare();

        await cut.InvokeAsync(() => cut.Instance.OnInput(reported));

        Assert.Equal(shown, Now(cut));
    }

    [Fact]
    public void The_script_is_told_to_glide_only_when_asked()
    {
        Assert.False(Compare().Find("[data-bz-image-compare]").HasAttribute("data-glide"));
        Assert.True(Compare(p => p.Add(x => x.Glide, true)).Find("[data-bz-image-compare]").HasAttribute("data-glide"));
    }

    [Fact]
    public void Handle_only_is_marked_for_the_script_and_off_by_default()
    {
        Assert.False(Compare().Find("[data-bz-image-compare]").HasAttribute("data-handle-only"));
        Assert.True(Compare(p => p.Add(x => x.HandleOnly, true)).Find("[data-bz-image-compare]").HasAttribute("data-handle-only"));
    }

    [Fact]
    public async Task The_style_attribute_keeps_the_first_position()
    {
        // The script owns the property after that: a rewritten attribute would pull the divider
        // back under a moving pointer.
        var cut = Compare(p => p.Add(x => x.DefaultValue, 20));

        await cut.InvokeAsync(() => cut.Instance.OnInput(80));

        Assert.Equal("80", Now(cut));
        Assert.Contains("--bz-image-compare-position:20%", cut.Find("[data-bz-image-compare]").GetAttribute("style"));
    }

    [Fact]
    public async Task A_page_that_limits_the_value_answers_the_script_with_its_own()
    {
        IRenderedComponent<BaseImageCompare> cut = null!;
        cut = Compare(p => p
            .Add(x => x.Value, 40)
            .Add(x => x.ValueChanged, (double value) => cut.Render(q => q.Add(x => x.Value, Math.Min(value, 60)))));

        var answer = await cut.InvokeAsync(() => cut.Instance.OnInput(90));

        Assert.Equal(60, answer);
        Assert.Equal("60", Now(cut));
    }

    [Fact]
    public async Task Disabled_ignores_the_script_and_leaves_the_tab_order()
    {
        var commits = 0;
        var cut = Compare(p => p.Add(x => x.Disabled, true).Add(x => x.OnValueCommit, (double _) => commits++));

        await cut.InvokeAsync(() => cut.Instance.OnInput(90));
        await cut.InvokeAsync(() => cut.Instance.OnCommit());

        var handle = cut.Find("[role=slider]");
        Assert.Equal("50", handle.GetAttribute("aria-valuenow"));
        Assert.Equal("true", handle.GetAttribute("aria-disabled"));
        Assert.False(handle.HasAttribute("tabindex"));
        Assert.Equal(0, commits);
    }

    [Fact]
    public async Task A_settled_move_is_committed_with_the_position_it_ended_on()
    {
        double? committed = null;
        var cut = Compare(p => p.Add(x => x.OnValueCommit, (double value) => committed = value));

        await cut.InvokeAsync(() => cut.Instance.OnInput(12.5));
        Assert.Null(committed);
        await cut.InvokeAsync(() => cut.Instance.OnCommit());

        Assert.Equal(12.5, committed);
    }

    [Fact]
    public void Vertical_and_the_spoken_value_reach_the_handle()
    {
        var cut = Render<BaseImageCompare>(p => p
            .Add(x => x.Orientation, Orientation.Vertical)
            .Add(x => x.DefaultValue, 25)
            .AddChildContent<BaseImageCompareHandle>(h => h.Add(x => x.ValueText, value => $"{value} percent old")));

        var handle = cut.Find("[role=slider]");
        Assert.Equal("vertical", handle.GetAttribute("aria-orientation"));
        Assert.Equal("vertical", handle.GetAttribute("data-orientation"));
        Assert.Equal("25 percent old", handle.GetAttribute("aria-valuetext"));
    }
}
