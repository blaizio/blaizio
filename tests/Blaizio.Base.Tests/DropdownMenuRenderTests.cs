using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace Blaizio.Base.Tests;

/// <summary>
/// Render + interaction tests for the headless dropdown menu. Positioning (ts/positioning.ts), the
/// presence animation (ts/presence.ts), focus management (ts/focusScope.ts), keyboard + pointer
/// navigation (ts/menu.ts), and outside-pointer-down dismissal (ts/dismissableLayer.ts) are JS,
/// verified in-browser; these cover the C# contract: the trigger's anchor hook + aria wiring,
/// click-to-toggle, role="menu", item selection closing through the presence handshake (and
/// PreventDefault keeping it open), checkbox / radio state, disabled items, controlled binding, and
/// a submenu opening. JSInterop is Loose so module imports are no-ops.
/// </summary>
public class DropdownMenuRenderTests : BunitContext
{
    public DropdownMenuRenderTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    private static void AddTrigger(RenderTreeBuilder b, int seq)
    {
        b.OpenComponent<BaseDropdownMenuTrigger>(seq);
        b.AddComponentParameter(seq + 1, nameof(BaseDropdownMenuTrigger.ChildContent),
            (RenderFragment)(t => t.AddContent(0, "Menu")));
        b.CloseComponent();
    }

    private static RenderFragment Body(RenderFragment items) => b =>
    {
        AddTrigger(b, 0);
        b.OpenComponent<BaseDropdownMenuContent>(2);
        b.AddComponentParameter(3, nameof(BaseDropdownMenuContent.ChildContent), items);
        b.CloseComponent();
    };

    private static RenderFragment Item(string text, EventCallback<MenuSelectEventArgs> onSelect = default, bool disabled = false) =>
        b =>
        {
            b.OpenComponent<BaseDropdownMenuItem>(0);
            b.AddComponentParameter(1, nameof(BaseDropdownMenuItem.ChildContent), (RenderFragment)(x => x.AddContent(0, text)));
            if (onSelect.HasDelegate) b.AddComponentParameter(2, nameof(BaseDropdownMenuItem.OnSelect), onSelect);
            if (disabled) b.AddComponentParameter(3, nameof(BaseDropdownMenuItem.Disabled), true);
            b.CloseComponent();
        };

    [Fact]
    public void Closed_by_default_with_anchor_hook_and_menu_aria()
    {
        var cut = Render<BaseDropdownMenu>(p => p.AddChildContent(Body(Item("Profile"))));

        var trigger = cut.Find("button");
        Assert.Equal("closed", trigger.GetAttribute("data-state"));
        Assert.True(trigger.HasAttribute("data-bz-dropdown-menu-anchor"));
        Assert.Equal("menu", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Empty(cut.FindAll("[role=menu]"));
    }

    [Fact]
    public void Click_opens_then_click_animates_closed_before_unmounting()
    {
        var cut = Render<BaseDropdownMenu>(p => p.AddChildContent(Body(Item("Profile"))));
        Assert.DoesNotContain("Profile", cut.Markup);

        cut.Find("button").Click();
        var content = cut.Find("[role=menu]");
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("true", cut.Find("button").GetAttribute("aria-expanded"));
        Assert.Contains("Profile", cut.Markup);

        // Clicking the trigger again begins closing; presence keeps it mounted with data-state="closed"
        // until JS reports animationend -> OnCloseFinished, which unmounts it.
        cut.Find("button").Click();
        var contentComponent = cut.FindComponent<BaseDropdownMenuContent>();
        Assert.Equal("closed", contentComponent.Find("[role=menu]").GetAttribute("data-state"));

        cut.InvokeAsync(() => contentComponent.Instance.OnCloseFinished());
        Assert.Empty(cut.FindAll("[role=menu]"));
    }

    [Fact]
    public void Open_wires_the_trigger_to_the_content()
    {
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(Item("Profile"))));

        var trigger = cut.Find("button");
        var content = cut.Find("[role=menu]");
        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        var controls = trigger.GetAttribute("aria-controls");
        Assert.False(string.IsNullOrEmpty(controls));
        Assert.Equal(controls, content.GetAttribute("id"));
        // The content is labelled by the trigger.
        Assert.Equal(trigger.GetAttribute("id"), content.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Escape_on_content_closes_via_handshake()
    {
        var cut = Render<BaseDropdownMenu>(p => p.AddChildContent(Body(Item("Profile"))));
        cut.Find("button").Click();
        Assert.Single(cut.FindAll("[role=menu]"));

        cut.Find("[role=menu]").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        var contentComponent = cut.FindComponent<BaseDropdownMenuContent>();
        Assert.Equal("closed", contentComponent.Find("[role=menu]").GetAttribute("data-state"));

        cut.InvokeAsync(() => contentComponent.Instance.OnCloseFinished());
        Assert.Empty(cut.FindAll("[role=menu]"));
    }

    [Fact]
    public void Selecting_an_item_invokes_OnSelect_and_closes()
    {
        var selected = false;
        var onSelect = EventCallback.Factory.Create<MenuSelectEventArgs>(this, _ => selected = true);
        // Uncontrolled, so RequestClose drives the internal state and the surface actually closes.
        var cut = Render<BaseDropdownMenu>(p => p.AddChildContent(Body(Item("Profile", onSelect))));
        cut.Find("button").Click();

        cut.Find("[role=menuitem]").Click();

        Assert.True(selected);
        Assert.Equal("closed", cut.Find("[role=menu]").GetAttribute("data-state"));
    }

    [Fact]
    public void Item_OnSelect_preventDefault_keeps_the_menu_open()
    {
        var onSelect = EventCallback.Factory.Create<MenuSelectEventArgs>(this, e => e.PreventDefault());
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(Item("Profile", onSelect))));

        cut.Find("[role=menuitem]").Click();

        Assert.Equal("open", cut.Find("[role=menu]").GetAttribute("data-state"));
    }

    [Fact]
    public void Disabled_item_marks_state_and_ignores_clicks()
    {
        var selected = false;
        var onSelect = EventCallback.Factory.Create<MenuSelectEventArgs>(this, _ => selected = true);
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(Item("Profile", onSelect, disabled: true))));

        var item = cut.Find("[role=menuitem]");
        Assert.Equal("true", item.GetAttribute("aria-disabled"));
        Assert.True(item.HasAttribute("data-disabled"));

        item.Click();
        Assert.False(selected);
        Assert.Equal("open", cut.Find("[role=menu]").GetAttribute("data-state"));
    }

    [Fact]
    public void Checkbox_item_toggles_state_and_reports()
    {
        var value = false;
        // Uncontrolled, so the click toggles the item's own state and it re-renders checked.
        RenderFragment items = b =>
        {
            b.OpenComponent<BaseDropdownMenuCheckboxItem>(0);
            b.AddComponentParameter(1, nameof(BaseDropdownMenuCheckboxItem.CheckedChanged),
                EventCallback.Factory.Create<bool>(this, v => value = v));
            b.AddComponentParameter(2, nameof(BaseDropdownMenuCheckboxItem.OnSelect),
                EventCallback.Factory.Create<MenuSelectEventArgs>(this, e => e.PreventDefault()));
            b.AddComponentParameter(3, nameof(BaseDropdownMenuCheckboxItem.ChildContent), (RenderFragment)(x => x.AddContent(0, "Status Bar")));
            b.CloseComponent();
        };
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(items)));

        var box = cut.Find("[role=menuitemcheckbox]");
        Assert.Equal("false", box.GetAttribute("aria-checked"));

        box.Click();
        Assert.True(value);
        Assert.Equal("true", cut.Find("[role=menuitemcheckbox]").GetAttribute("aria-checked"));
        // PreventDefault kept it open.
        Assert.Equal("open", cut.Find("[role=menu]").GetAttribute("data-state"));
    }

    [Fact]
    public void Radio_item_selection_sets_the_group_value()
    {
        var value = "top";
        RenderFragment items = b =>
        {
            b.OpenComponent<BaseDropdownMenuRadioGroup>(0);
            b.AddComponentParameter(1, nameof(BaseDropdownMenuRadioGroup.Value), value);
            b.AddComponentParameter(2, nameof(BaseDropdownMenuRadioGroup.ValueChanged),
                EventCallback.Factory.Create<string>(this, v => value = v));
            b.AddComponentParameter(3, nameof(BaseDropdownMenuRadioGroup.ChildContent), (RenderFragment)(g =>
            {
                g.OpenComponent<BaseDropdownMenuRadioItem>(0);
                g.AddComponentParameter(1, nameof(BaseDropdownMenuRadioItem.Value), "bottom");
                g.AddComponentParameter(2, nameof(BaseDropdownMenuRadioItem.ChildContent), (RenderFragment)(x => x.AddContent(0, "Bottom")));
                g.CloseComponent();
            }));
            b.CloseComponent();
        };
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(items)));

        var radio = cut.Find("[role=menuitemradio]");
        Assert.Equal("false", radio.GetAttribute("aria-checked"));

        radio.Click();
        Assert.Equal("bottom", value);
    }

    [Fact]
    public void Controlled_menu_renders_when_open_and_closes_via_handshake()
    {
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(Item("Profile"))));
        Assert.Single(cut.FindAll("[role=menu]"));

        cut.Render(p => p.Add(x => x.Open, false));
        Assert.Equal("closed", cut.Find("[role=menu]").GetAttribute("data-state"));

        cut.InvokeAsync(() => cut.FindComponent<BaseDropdownMenuContent>().Instance.OnCloseFinished());
        Assert.Empty(cut.FindAll("[role=menu]"));
    }

    [Fact]
    public void Sub_trigger_opens_the_submenu()
    {
        RenderFragment items = b =>
        {
            b.OpenComponent<BaseDropdownMenuSub>(0);
            b.AddComponentParameter(1, nameof(BaseDropdownMenuSub.ChildContent), (RenderFragment)(s =>
            {
                s.OpenComponent<BaseDropdownMenuSubTrigger>(0);
                s.AddComponentParameter(1, nameof(BaseDropdownMenuSubTrigger.ChildContent), (RenderFragment)(x => x.AddContent(0, "Invite users")));
                s.CloseComponent();
                s.OpenComponent<BaseDropdownMenuSubContent>(2);
                s.AddComponentParameter(3, nameof(BaseDropdownMenuSubContent.ChildContent), Item("Email"));
                s.CloseComponent();
            }));
            b.CloseComponent();
        };
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(items)));

        // Root menu only; submenu closed.
        Assert.Single(cut.FindAll("[role=menu]"));
        var subTrigger = cut.Find("[data-bz-dropdown-menu-sub-anchor]");
        Assert.Equal("false", subTrigger.GetAttribute("aria-expanded"));

        subTrigger.Click();

        // Submenu surface now mounted alongside the root.
        Assert.Equal(2, cut.FindAll("[role=menu]").Count);
        Assert.Equal("true", cut.Find("[data-bz-dropdown-menu-sub-anchor]").GetAttribute("aria-expanded"));
    }

    // ---- group naming ----

    [Fact]
    public void Group_is_named_by_its_label()
    {
        RenderFragment grouped = b =>
        {
            b.OpenComponent<BaseDropdownMenuGroup>(0);
            b.AddComponentParameter(1, nameof(BaseDropdownMenuGroup.ChildContent), (RenderFragment)(g =>
            {
                g.OpenComponent<BaseDropdownMenuLabel>(0);
                g.AddComponentParameter(1, nameof(BaseDropdownMenuLabel.ChildContent), (RenderFragment)(l => l.AddContent(0, "My Account")));
                g.CloseComponent();
                g.OpenRegion(2);
                Item("Profile")(g);
                g.CloseRegion();
            }));
            b.CloseComponent();
        };
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(grouped)));

        var group = cut.Find("[data-bz-menu-group]");
        var label = cut.Find($"#{group.GetAttribute("aria-labelledby")}");
        Assert.Equal("My Account", label.TextContent);
    }

    [Fact]
    public void Radio_group_is_named_by_its_label()
    {
        RenderFragment grouped = b =>
        {
            b.OpenComponent<BaseDropdownMenuRadioGroup>(0);
            b.AddComponentParameter(1, nameof(BaseDropdownMenuRadioGroup.ChildContent), (RenderFragment)(g =>
            {
                g.OpenComponent<BaseDropdownMenuLabel>(0);
                g.AddComponentParameter(1, nameof(BaseDropdownMenuLabel.ChildContent), (RenderFragment)(l => l.AddContent(0, "Panel Position")));
                g.CloseComponent();
                g.OpenRegion(2);
                g.OpenComponent<BaseDropdownMenuRadioItem>(3);
                g.AddComponentParameter(4, nameof(BaseDropdownMenuRadioItem.Value), "top");
                g.AddComponentParameter(5, nameof(BaseDropdownMenuRadioItem.ChildContent), (RenderFragment)(x => x.AddContent(0, "Top")));
                g.CloseComponent();
                g.CloseRegion();
            }));
            b.CloseComponent();
        };
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(grouped)));

        var group = cut.Find("[role=group]");
        var label = cut.Find($"#{group.GetAttribute("aria-labelledby")}");
        Assert.Equal("Panel Position", label.TextContent);
    }

    [Fact]
    public void Label_outside_a_group_carries_no_generated_id()
    {
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(b =>
        {
            b.OpenComponent<BaseDropdownMenuLabel>(0);
            b.AddComponentParameter(1, nameof(BaseDropdownMenuLabel.ChildContent), (RenderFragment)(l => l.AddContent(0, "My Account")));
            b.CloseComponent();
        })));

        Assert.False(cut.Find("[data-bz-menu-label]").HasAttribute("id"));
    }

    [Fact]
    public void A_submenu_closes_with_its_menu()
    {
        RenderFragment items = b =>
        {
            b.OpenComponent<BaseDropdownMenuSub>(0);
            b.AddComponentParameter(1, nameof(BaseDropdownMenuSub.ChildContent), (RenderFragment)(s =>
            {
                s.OpenComponent<BaseDropdownMenuSubTrigger>(0);
                s.AddComponentParameter(1, nameof(BaseDropdownMenuSubTrigger.ChildContent), (RenderFragment)(x => x.AddContent(0, "Share")));
                s.CloseComponent();
                s.OpenComponent<BaseDropdownMenuSubContent>(2);
                s.AddComponentParameter(3, nameof(BaseDropdownMenuSubContent.ChildContent), Item("Email"));
                s.CloseComponent();
            }));
            b.CloseComponent();
        };
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(items)));
        cut.Find("[data-bz-dropdown-menu-sub-anchor]").Click();
        Assert.Equal(2, cut.FindAll("[role=menu]").Count);

        cut.Render(p => p.Add(x => x.Open, false)); // the menu closes: the submenu drops at once
        Assert.Single(cut.FindAll("[role=menu]"));
        cut.Render(p => p.Add(x => x.Open, true));  // and is opened again while still closing

        // The submenu did not come back with it, and its trigger says so.
        Assert.Single(cut.FindAll("[role=menu]"));
        Assert.Equal("false", cut.Find("[data-bz-dropdown-menu-sub-anchor]").GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task A_close_request_after_the_menu_is_removed_is_ignored()
    {
        var subOpenChanges = 0;
        RenderFragment items = b =>
        {
            b.OpenComponent<BaseDropdownMenuSub>(0);
            b.AddComponentParameter(1, nameof(BaseDropdownMenuSub.OpenChanged),
                EventCallback.Factory.Create<bool>(this, _ => subOpenChanges++));
            b.AddComponentParameter(2, nameof(BaseDropdownMenuSub.ChildContent), (RenderFragment)(s =>
            {
                s.OpenComponent<BaseDropdownMenuSubTrigger>(0);
                s.AddComponentParameter(1, nameof(BaseDropdownMenuSubTrigger.ChildContent), (RenderFragment)(x => x.AddContent(0, "Share")));
                s.CloseComponent();
                s.OpenComponent<BaseDropdownMenuSubContent>(2);
                s.AddComponentParameter(3, nameof(BaseDropdownMenuSubContent.ChildContent), Item("Email"));
                s.CloseComponent();
            }));
            b.CloseComponent();
        };
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(items)));

        // Hovering the sub-trigger starts the delayed open, the timer the removed level used to re-cancel.
        var anchor = cut.Find("[data-bz-dropdown-menu-sub-anchor]").GetAttribute("data-bz-dropdown-menu-sub-anchor")!;
        await cut.InvokeAsync(() => cut.FindComponent<BaseDropdownMenuContent>().Instance.OnSubHovered(anchor));
        var subContent = cut.FindComponent<BaseDropdownMenuSubContent>().Instance;

        // The menu closes and finishes its exit: the whole level, submenu included, is removed.
        cut.Render(p => p.Add(x => x.Open, false));
        await cut.InvokeAsync(() => cut.FindComponent<BaseDropdownMenuContent>().Instance.OnCloseFinished());
        Assert.Empty(cut.FindComponents<BaseDropdownMenuSub>());
        var changesBefore = subOpenChanges;

        // The submenu panel's script reports the focus leaving the removed panel a moment later.
        await cut.InvokeAsync(() => subContent.OnSubCloseRequested());

        Assert.Equal(changesBefore, subOpenChanges);
    }

    // ---- submenus, as the surface's script reports the pointer ----

    // A menu with two submenus side by side, "Theme" and "Language".
    private static RenderFragment TwoSubs(int openDelay) => b =>
    {
        foreach (var (name, seq) in new[] { ("Theme", 0), ("Language", 10) })
        {
            b.OpenComponent<BaseDropdownMenuSub>(seq);
            b.AddComponentParameter(seq + 1, nameof(BaseDropdownMenuSub.OpenDelay), (int?)openDelay);
            b.AddComponentParameter(seq + 2, nameof(BaseDropdownMenuSub.ChildContent), (RenderFragment)(s =>
            {
                s.OpenComponent<BaseDropdownMenuSubTrigger>(0);
                s.AddComponentParameter(1, nameof(BaseDropdownMenuSubTrigger.ChildContent), (RenderFragment)(x => x.AddContent(0, name)));
                s.CloseComponent();
                s.OpenComponent<BaseDropdownMenuSubContent>(2);
                s.AddComponentParameter(3, nameof(BaseDropdownMenuSubContent.ChildContent), Item(name + " option"));
                s.CloseComponent();
            }));
            b.CloseComponent();
        }
    };

    private static string[] Anchors(IRenderedComponent<BaseDropdownMenu> cut) =>
        [.. cut.FindAll("[data-bz-dropdown-menu-sub-anchor]").Select(t => t.GetAttribute("data-bz-dropdown-menu-sub-anchor")!)];

    private static string[] Expanded(IRenderedComponent<BaseDropdownMenu> cut) =>
        [.. cut.FindAll("[data-bz-dropdown-menu-sub-anchor]").Select(t => t.GetAttribute("aria-expanded")!)];

    private static BaseDropdownMenuContent Root(IRenderedComponent<BaseDropdownMenu> cut) =>
        cut.FindComponent<BaseDropdownMenuContent>().Instance;

    [Fact]
    public async Task The_pointer_settling_on_a_sub_trigger_opens_its_submenu_after_the_delay()
    {
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(TwoSubs(openDelay: 1))));
        var anchors = Anchors(cut);

        await cut.InvokeAsync(() => Root(cut).OnSubHovered(anchors[1]));

        cut.WaitForAssertion(() => Assert.Equal(["false", "true"], Expanded(cut)));
    }

    [Fact]
    public async Task A_sub_trigger_takes_the_hover_from_its_surface_and_not_from_a_pointer_event_of_its_own()
    {
        // The surface's script knows the pointer is only crossing a trigger on its way to another
        // submenu; a pointerenter handled by the trigger opened a second submenu beside the first.
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(TwoSubs(openDelay: 1))));

        await Assert.ThrowsAsync<MissingEventHandlerException>(() =>
            cut.Find("[data-bz-dropdown-menu-sub-anchor]").TriggerEventAsync("onpointerenter", new PointerEventArgs()));
    }

    [Fact]
    public async Task The_highlight_moving_on_closes_the_other_submenus_of_the_level()
    {
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(TwoSubs(openDelay: 60_000))));
        var anchors = Anchors(cut);
        cut.FindAll("[data-bz-dropdown-menu-sub-anchor]")[0].Click();
        Assert.Equal(["true", "false"], Expanded(cut));

        // Onto the open submenu's own trigger: nothing of this level has been left.
        await cut.InvokeAsync(() => Root(cut).OnSubsLeft(anchors[0]));
        Assert.Equal(["true", "false"], Expanded(cut));

        // Onto the other sub-trigger: the open one closes, whether or not its panel's script exists.
        await cut.InvokeAsync(() => Root(cut).OnSubsLeft(anchors[1]));
        Assert.Equal(["false", "false"], Expanded(cut));
        Assert.Equal("closed", cut.FindAll("[role=menu]")[1].GetAttribute("data-state"));

        // Onto a plain item, a label, or out of the menu: no sub-trigger is kept.
        cut.FindAll("[data-bz-dropdown-menu-sub-anchor]")[1].Click();
        Assert.Equal(["false", "true"], Expanded(cut));
        await cut.InvokeAsync(() => Root(cut).OnSubsLeft(null));
        Assert.Equal(["false", "false"], Expanded(cut));
    }

    [Fact]
    public async Task The_highlight_moving_on_before_the_delay_is_over_leaves_the_submenu_closed()
    {
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(TwoSubs(openDelay: 40))));
        var anchors = Anchors(cut);

        // The pointer brushes past "Theme" and rests on "Language".
        await cut.InvokeAsync(() => Root(cut).OnSubHovered(anchors[0]));
        await cut.InvokeAsync(() => Root(cut).OnSubsLeft(anchors[1]));
        await cut.InvokeAsync(() => Root(cut).OnSubHovered(anchors[1]));

        cut.WaitForAssertion(() => Assert.Equal(["false", "true"], Expanded(cut)));
        await Task.Delay(120); // well past the delay of the first trigger
        Assert.Equal(["false", "true"], Expanded(cut));
    }

    [Fact]
    public async Task A_report_about_a_submenu_that_is_gone_is_ignored()
    {
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(TwoSubs(openDelay: 1))));
        var root = Root(cut);

        await cut.InvokeAsync(() => root.OnSubHovered("dropdown-menu-sub-gone"));
        await cut.InvokeAsync(() => root.OnSubsLeft("dropdown-menu-sub-gone"));

        Assert.Equal(["false", "false"], Expanded(cut));
    }

    [Fact]
    public async Task The_surface_answers_with_the_submenus_that_stayed_open()
    {
        // The script shows a submenu closed the moment the highlight leaves it, without waiting
        // for the render. One the app controls and keeps open has to be shown open again, so the
        // answer names it.
        RenderFragment Sub(string name, bool controlled) => b =>
        {
            b.OpenComponent<BaseDropdownMenuSub>(0);
            if (controlled)
            {
                b.AddComponentParameter(1, nameof(BaseDropdownMenuSub.Open), (bool?)true);
                b.AddComponentParameter(2, nameof(BaseDropdownMenuSub.OpenChanged), EventCallback.Factory.Create<bool>(this, _ => { }));
            }

            b.AddComponentParameter(3, nameof(BaseDropdownMenuSub.ChildContent), (RenderFragment)(s =>
            {
                s.OpenComponent<BaseDropdownMenuSubTrigger>(0);
                s.AddComponentParameter(1, nameof(BaseDropdownMenuSubTrigger.ChildContent), (RenderFragment)(x => x.AddContent(0, name)));
                s.CloseComponent();
                s.OpenComponent<BaseDropdownMenuSubContent>(2);
                s.AddComponentParameter(3, nameof(BaseDropdownMenuSubContent.ChildContent), Item(name + " option"));
                s.CloseComponent();
            }));
            b.CloseComponent();
        };
        RenderFragment both = b =>
        {
            b.OpenRegion(0);
            Sub("Pinned", controlled: true)(b);
            b.CloseRegion();
            b.OpenRegion(1);
            Sub("Plain", controlled: false)(b);
            b.CloseRegion();
        };
        var cut = Render<BaseDropdownMenu>(p => p.Add(x => x.Open, true).AddChildContent(Body(both)));
        var anchors = Anchors(cut);
        cut.FindAll("[data-bz-dropdown-menu-sub-anchor]")[1].Click();
        Assert.Equal(["true", "true"], Expanded(cut));

        var stillOpen = await cut.InvokeAsync(() => Root(cut).OnSubsLeft(null));

        Assert.Equal(anchors[0], stillOpen);
        Assert.Equal(["true", "false"], Expanded(cut));
        Assert.Equal("", await cut.InvokeAsync(() => Root(cut).OnSubsLeft(anchors[0])));
    }
}
