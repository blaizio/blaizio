using Bunit;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace Blaizio.Base.Tests;

/// <summary>
/// The headless stepper: which step is open, which ones the list lets a user open, asking before a
/// step is left, finishing, and the states the items show.
/// </summary>
public class StepperRenderTests : BunitContext
{
    public StepperRenderTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    // Items with a trigger, content for each and for the closing page, and the two buttons.
    private static RenderFragment Parts(int count, Dictionary<int, StepperState>? states = null, bool keep = false) => builder =>
    {
        builder.OpenComponent<BaseStepperList>(0);
        builder.AddComponentParameter(1, nameof(BaseStepperList.ChildContent), (RenderFragment)(list =>
        {
            for (var i = 1; i <= count; i++)
            {
                var step = i;
                list.OpenComponent<BaseStepperItem>(0);
                list.SetKey(step);
                list.AddComponentParameter(1, nameof(BaseStepperItem.Step), step);
                if (states?.TryGetValue(step, out var state) == true) list.AddComponentParameter(2, nameof(BaseStepperItem.State), (StepperState?)state);
                list.AddComponentParameter(3, nameof(BaseStepperItem.ChildContent), (RenderFragment)(item =>
                {
                    item.OpenComponent<BaseStepperTrigger>(0);
                    item.AddComponentParameter(1, nameof(BaseStepperTrigger.ChildContent), (RenderFragment)(t => t.AddContent(0, $"Step {step}")));
                    item.CloseComponent();
                }));
                list.CloseComponent();
            }
        }));
        builder.CloseComponent();
        for (var i = 1; i <= count + 1; i++)
        {
            var step = i;
            builder.OpenComponent<BaseStepperContent>(2);
            builder.SetKey(step);
            builder.AddComponentParameter(3, nameof(BaseStepperContent.Step), step);
            builder.AddComponentParameter(4, nameof(BaseStepperContent.KeepRendered), keep);
            builder.AddComponentParameter(5, nameof(BaseStepperContent.ChildContent), (RenderFragment)(c => c.AddContent(0, $"Body {step}")));
            builder.CloseComponent();
        }
        builder.OpenComponent<BaseStepperPrevious>(6);
        builder.AddComponentParameter(7, "id", "back");
        builder.CloseComponent();
        builder.OpenComponent<BaseStepperNext>(8);
        builder.AddComponentParameter(9, "id", "next");
        builder.CloseComponent();
    };

    private static string[] States(IRenderedComponent<BaseStepper> cut) =>
        [.. cut.FindAll("li").Select(item => item.GetAttribute("data-state")!)];

    private static string Open(IRenderedComponent<BaseStepper> cut) => cut.Find("[role=group][data-state=active]").TextContent;

    [Fact]
    public void Next_and_back_walk_the_steps()
    {
        var cut = Render<BaseStepper>(p => p.AddChildContent(Parts(3)));
        Assert.Equal(["current", "upcoming", "upcoming"], States(cut));
        Assert.True(cut.Find("#back").HasAttribute("disabled"));

        cut.Find("#next").Click();
        Assert.Equal(["completed", "current", "upcoming"], States(cut));
        Assert.Equal("Body 2", Open(cut));

        cut.Find("#back").Click();
        Assert.Equal("Body 1", Open(cut));
    }

    [Fact]
    public void Finishing_moves_one_past_the_last_step_and_reports_it_once()
    {
        var completed = 0;
        var cut = Render<BaseStepper>(p => p.Add(x => x.DefaultValue, 2).Add(x => x.OnComplete, () => completed++).AddChildContent(Parts(2)));

        cut.Find("#next").Click();

        Assert.Equal(1, completed);
        Assert.Equal(["completed", "completed"], States(cut));
        Assert.Equal("Body 3", Open(cut));
        Assert.True(cut.Find("[data-bz-stepper]").HasAttribute("data-finished"));
        Assert.True(cut.Find("#next").HasAttribute("disabled"));
    }

    [Fact]
    public void The_list_of_a_linear_stepper_leads_back_and_not_ahead()
    {
        var cut = Render<BaseStepper>(p => p.Add(x => x.DefaultValue, 2).AddChildContent(Parts(3)));

        var triggers = cut.FindAll("li button");
        Assert.False(triggers[0].HasAttribute("disabled"));
        Assert.True(triggers[2].HasAttribute("disabled"));

        triggers[0].Click();
        Assert.Equal("Body 1", Open(cut));
    }

    [Fact]
    public void Without_linear_every_step_opens()
    {
        var cut = Render<BaseStepper>(p => p.Add(x => x.Linear, false).AddChildContent(Parts(3)));

        cut.FindAll("li button")[2].Click();

        Assert.Equal("Body 3", Open(cut));
    }

    [Fact]
    public void A_prevented_change_stays_on_the_step()
    {
        StepperChangingEvent? asked = null;
        var cut = Render<BaseStepper>(p => p
            .Add(x => x.OnValueChanging, (StepperChangingEvent e) => { asked = e; e.PreventDefault(); })
            .AddChildContent(Parts(2)));

        cut.Find("#next").Click();

        Assert.Equal((1, 2, false, true), (asked!.From, asked.To, asked.Finishing, asked.Forward));
        Assert.Equal("Body 1", Open(cut));
    }

    [Fact]
    public async Task A_second_press_while_the_handler_runs_skips_nothing()
    {
        var gate = new TaskCompletionSource();
        var asked = 0;
        var cut = Render<BaseStepper>(p => p
            .Add(x => x.OnValueChanging, (StepperChangingEvent _) => { asked++; return gate.Task; })
            .AddChildContent(Parts(3)));

        var first = cut.InvokeAsync(() => cut.Instance.NextAsync());
        Assert.Equal("true", cut.Find("#next").GetAttribute("aria-busy"));
        await cut.InvokeAsync(() => cut.Instance.NextAsync());
        await cut.InvokeAsync(() => cut.Instance.GoToAsync(3));
        gate.SetResult();
        await first;

        Assert.Equal(1, asked);
        Assert.Equal("Body 2", Open(cut));
        Assert.False(cut.Find("#next").HasAttribute("aria-busy"));
    }

    [Fact]
    public async Task A_handler_that_throws_does_not_lock_the_buttons()
    {
        var cut = Render<BaseStepper>(p => p
            .Add(x => x.OnValueChanging, (StepperChangingEvent _) => throw new InvalidOperationException("no network"))
            .AddChildContent(Parts(2)));

        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.NextAsync()));

        Assert.False(cut.Find("#next").HasAttribute("disabled"));
        Assert.Equal("Body 1", Open(cut));
    }

    [Fact]
    public void A_controlled_stepper_waits_for_the_page()
    {
        int? wanted = null;
        var cut = Render<BaseStepper>(p => p.Add(x => x.Value, 1).Add(x => x.ValueChanged, (int next) => wanted = next).AddChildContent(Parts(2)));

        cut.Find("#next").Click();
        Assert.Equal(2, wanted);
        Assert.Equal("Body 1", Open(cut));

        cut.Render(p => p.Add(x => x.Value, 2));
        Assert.Equal("Body 2", Open(cut));
    }

    [Fact]
    public void An_item_can_say_its_own_state()
    {
        var cut = Render<BaseStepper>(p => p.AddChildContent(Parts(3, new() { [1] = StepperState.Error, [3] = StepperState.Loading })));

        Assert.Equal(["error", "upcoming", "loading"], States(cut));
    }

    [Fact]
    public void The_current_trigger_names_and_controls_its_content()
    {
        var cut = Render<BaseStepper>(p => p.AddChildContent(Parts(2)));

        var trigger = cut.Find("li button");
        var content = cut.Find("[role=group][data-state=active]");
        Assert.Equal("step", trigger.GetAttribute("aria-current"));
        Assert.Equal(content.Id, trigger.GetAttribute("aria-controls"));
        Assert.Equal(trigger.Id, content.GetAttribute("aria-labelledby"));
        // Content that is not in the page is not pointed at.
        Assert.False(cut.FindAll("li button")[1].HasAttribute("aria-controls"));
    }

    [Fact]
    public void Kept_content_stays_in_the_page_hidden()
    {
        var cut = Render<BaseStepper>(p => p.AddChildContent(Parts(2, keep: true)));

        cut.Find("#next").Click();

        var first = cut.FindAll("[role=group]")[0];
        Assert.Equal("Body 1", first.TextContent);
        Assert.True(first.HasAttribute("hidden"));
    }

    [Fact]
    public void Disabled_locks_the_list_and_the_buttons()
    {
        var cut = Render<BaseStepper>(p => p.Add(x => x.Disabled, true).Add(x => x.DefaultValue, 2).AddChildContent(Parts(3)));

        Assert.All(cut.FindAll("button"), button => Assert.True(button.HasAttribute("disabled")));
    }

    [Fact]
    public void A_part_outside_its_parent_says_so()
    {
        Assert.Throws<InvalidOperationException>(() => Render<BaseStepperTrigger>());
        Assert.Throws<InvalidOperationException>(() => Render<BaseStepperContent>(p => p.Add(x => x.Step, 1)));
    }
}
