using Bunit;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace Blaizio.Base.Tests;

/// <summary>
/// The headless tour's C# side: walking the steps, passing over a target that is not there, why it
/// ended, and the card's dialog semantics. The light and the placing are ts/tour.ts, tested in a browser.
/// </summary>
public class TourRenderTests : BunitContext
{
    private const string Module = "./_content/blaizio.base/dist/tour.js";
    private readonly HashSet<string> _missing = [];
    private readonly List<string> _log = [];

    public TourRenderTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var module = JSInterop.SetupModule(Module);
        module.Mode = JSRuntimeMode.Loose;
        module.Setup<bool>("waitForTarget", call => !_missing.Contains((string)call.Arguments[0]!)).SetResult(true);
        module.Setup<bool>("waitForTarget", call => _missing.Contains((string)call.Arguments[0]!)).SetResult(false);
    }

    private RenderFragment Steps(params string[] titles) => builder =>
    {
        foreach (var title in titles)
        {
            builder.OpenComponent<BaseTourStep>(0);
            builder.SetKey(title);
            builder.AddComponentParameter(1, nameof(BaseTourStep.Title), title);
            builder.AddComponentParameter(2, nameof(BaseTourStep.Target), $"#{title}");
            builder.AddComponentParameter(3, nameof(BaseTourStep.OnShow), EventCallback.Factory.Create(this, () => _log.Add(title)));
            builder.CloseComponent();
        }
        builder.OpenComponent<BaseTourContent>(4);
        builder.AddComponentParameter(5, nameof(BaseTourContent.ChildContent), (RenderFragment)(card => card.AddContent(0, "Card")));
        builder.CloseComponent();
    };

    private IRenderedComponent<BaseTour> Tour(Action<ComponentParameterCollectionBuilder<BaseTour>>? more = null, params string[] titles) =>
        Render<BaseTour>(p =>
        {
            p.Add(x => x.ChildContent, Steps(titles.Length > 0 ? titles : ["one", "two", "three"]));
            more?.Invoke(p);
        });

    private int _step;
    private void Track(ComponentParameterCollectionBuilder<BaseTour> p) => p.Add(x => x.StepChanged, (int step) => _step = step);

    [Fact]
    public void Closed_there_is_nothing_on_the_page()
    {
        var cut = Tour();

        Assert.Equal("", cut.Markup.Trim());
    }

    [Fact]
    public async Task Next_and_back_walk_the_steps_and_run_their_handlers()
    {
        var cut = Tour(p => { p.Add(x => x.DefaultOpen, true); Track(p); });

        await cut.InvokeAsync(cut.Instance.NextAsync);
        Assert.Equal(2, _step);
        await cut.InvokeAsync(cut.Instance.PreviousAsync);
        Assert.Equal(1, _step);
        // Before the first step there is nowhere to go.
        await cut.InvokeAsync(cut.Instance.PreviousAsync);

        Assert.Equal(["one", "two", "one"], _log);
    }

    [Fact]
    public async Task The_end_of_the_steps_finishes_the_tour()
    {
        var reasons = new List<TourCloseReason>();
        var open = new List<bool>();
        var cut = Tour(p => p.Add(x => x.DefaultOpen, true).Add(x => x.OnClose, reasons.Add).Add(x => x.OpenChanged, open.Add), "one", "two");

        await cut.InvokeAsync(cut.Instance.NextAsync);
        await cut.InvokeAsync(cut.Instance.NextAsync);

        Assert.Equal([TourCloseReason.Finished], reasons);
        Assert.Equal([false], open);
    }

    [Fact]
    public async Task A_missing_target_is_passed_over_in_the_direction_of_travel()
    {
        _missing.Add("#two");
        var cut = Tour(p => { p.Add(x => x.DefaultOpen, true); Track(p); });

        await cut.InvokeAsync(cut.Instance.NextAsync);
        Assert.Equal(3, _step);
        await cut.InvokeAsync(cut.Instance.PreviousAsync);
        Assert.Equal(1, _step);
    }

    [Fact]
    public async Task A_missing_last_target_ends_the_tour()
    {
        _missing.Add("#two");
        TourCloseReason? reason = null;
        var cut = Tour(p => p.Add(x => x.DefaultOpen, true).Add(x => x.OnClose, (TourCloseReason r) => reason = r), "one", "two");

        await cut.InvokeAsync(cut.Instance.NextAsync);

        Assert.Equal(TourCloseReason.Finished, reason);
    }

    [Fact]
    public async Task Escape_skips_and_the_handler_hears_why()
    {
        TourCloseReason? reason = null;
        var cut = Tour(p => p.Add(x => x.DefaultOpen, true).Add(x => x.OnClose, (TourCloseReason r) => reason = r));

        var surface = cut.FindComponent<BaseTourContent>();
        await cut.InvokeAsync(surface.Instance.OnDismissRequested);

        Assert.Equal(TourCloseReason.Skipped, reason);
        Assert.Equal("closed", cut.Find("[data-bz-tour]").GetAttribute("data-state"));
    }

    [Fact]
    public async Task A_held_arrow_key_does_not_run_off_the_end()
    {
        var closed = false;
        var cut = Tour(p => { p.Add(x => x.DefaultOpen, true).Add(x => x.OnClose, (TourCloseReason _) => closed = true); Track(p); }, "one", "two");
        var surface = cut.FindComponent<BaseTourContent>();

        for (var i = 0; i < 4; i++) await cut.InvokeAsync(() => surface.Instance.OnArrowKey(true));

        Assert.Equal(2, _step);
        Assert.False(closed);
    }

    [Fact]
    public async Task A_second_press_during_a_slow_handler_skips_nothing()
    {
        var gate = new TaskCompletionSource();
        var cut = Render<BaseTour>(p =>
        {
            p.Add(x => x.DefaultOpen, true);
            Track(p);
            p.AddChildContent<BaseTourStep>(s => s.Add(x => x.Title, "one"));
            p.AddChildContent<BaseTourStep>(s => s.Add(x => x.Title, "two").Add(x => x.OnShow, () => gate.Task));
            p.AddChildContent<BaseTourStep>(s => s.Add(x => x.Title, "three"));
        });

        var first = cut.InvokeAsync(cut.Instance.NextAsync);
        await cut.InvokeAsync(cut.Instance.NextAsync);
        gate.SetResult();
        await first;

        Assert.Equal(2, _step);
    }

    [Fact]
    public async Task Unbound_it_opens_on_the_first_step_every_time()
    {
        var cut = Tour(Track);

        await cut.InvokeAsync(cut.Instance.StartAsync);
        await cut.InvokeAsync(cut.Instance.NextAsync);
        await cut.InvokeAsync(() => cut.Instance.CloseAsync(TourCloseReason.Skipped));
        await cut.InvokeAsync(cut.Instance.StartAsync);
        await cut.InvokeAsync(cut.Instance.NextAsync);

        Assert.Equal(2, _step);
    }

    [Fact]
    public void The_card_is_a_dialog_named_by_the_step()
    {
        var cut = Tour(p => p.Add(x => x.DefaultOpen, true));

        var card = cut.Find("[role=dialog]");
        Assert.False(string.IsNullOrEmpty(card.GetAttribute("aria-labelledby")));
        // No description, so nothing to point at.
        Assert.False(card.HasAttribute("aria-describedby"));
        Assert.Equal("true", cut.Find("[data-bz-tour-blocker]").GetAttribute("aria-hidden"));
    }

    [Fact]
    public async Task A_press_outside_ends_it_only_when_asked()
    {
        var reasons = new List<TourCloseReason>();
        var cut = Tour(p => p.Add(x => x.DefaultOpen, true).Add(x => x.OnClose, reasons.Add));

        await cut.Find("[data-bz-tour-blocker]").ClickAsync(new());

        Assert.Empty(reasons);
    }
}
