using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace Blaizio.Base.Tests;

/// <summary>
/// Covers the C# contract of the tree. The pointer drag lives in ts/tree.ts and is verified
/// in-browser; here we test the pure move logic (<see cref="TreeChange"/>.Apply), the rendered
/// roles/aria/data contract, and the expansion / selection / checkbox / keyboard behaviour the
/// root drives. JSInterop is Loose so the module import in OnAfterRender is a no-op.
/// </summary>
public class TreeRenderTests : BunitContext
{
    public TreeRenderTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    private sealed class Node
    {
        public required string Value { get; init; }
        public string Text => Value;
        public bool Disabled { get; init; }
        public List<Node>? Children { get; set; }
    }

    private static Node Leaf(string value, bool disabled = false) => new() { Value = value, Disabled = disabled };

    private static Node Branch(string value, params Node[] children) =>
        new() { Value = value, Children = [.. children] };

    // docs/ (getting-started, api) src/ (button, tree) readme
    private static List<Node> Sample() =>
    [
        Branch("docs", Leaf("getting-started"), Leaf("api")),
        Branch("src", Leaf("button"), Leaf("tree")),
        Leaf("readme"),
    ];

    private static TreeChange Change(string source, string? target, TreeDropPosition position, string from = "t", string? to = null) =>
        new() { SourceValue = source, TargetValue = target, Position = position, FromId = from, ToId = to ?? from };

    private static bool Apply(TreeChange change, List<Node> roots) =>
        change.Apply(roots, n => n.Children, n => n.Value);

    // ---- TreeChange.Apply (pure move logic) ------------------------------------------------------

    [Fact]
    public void Apply_moves_before_a_sibling()
    {
        var roots = Sample();
        Assert.True(Apply(Change("readme", "docs", TreeDropPosition.Before), roots));
        Assert.Equal(["readme", "docs", "src"], roots.Select(n => n.Value));
    }

    [Fact]
    public void Apply_moves_after_across_levels()
    {
        var roots = Sample();
        Assert.True(Apply(Change("getting-started", "src", TreeDropPosition.After), roots));
        Assert.Equal(["docs", "src", "getting-started", "readme"], roots.Select(n => n.Value));
        Assert.Equal(["api"], roots[0].Children!.Select(n => n.Value));
    }

    [Fact]
    public void Apply_moves_inside_a_branch()
    {
        var roots = Sample();
        Assert.True(Apply(Change("readme", "docs", TreeDropPosition.Inside), roots));
        Assert.Equal(["docs", "src"], roots.Select(n => n.Value));
        Assert.Equal(["getting-started", "api", "readme"], roots[0].Children!.Select(n => n.Value));
    }

    [Fact]
    public void Apply_rejects_drop_into_own_subtree()
    {
        var roots = Sample();
        Assert.False(Apply(Change("docs", "api", TreeDropPosition.After), roots));
        Assert.Equal(["docs", "src", "readme"], roots.Select(n => n.Value));
        Assert.Equal(["getting-started", "api"], roots[0].Children!.Select(n => n.Value));
    }

    [Fact]
    public void Apply_rejects_inside_a_leaf()
    {
        var roots = Sample();
        Assert.False(Apply(Change("api", "readme", TreeDropPosition.Inside), roots));
        Assert.Equal(["getting-started", "api"], roots[0].Children!.Select(n => n.Value));
    }

    [Fact]
    public void Apply_null_target_appends_to_roots()
    {
        var roots = Sample();
        Assert.True(Apply(Change("api", null, TreeDropPosition.After), roots));
        Assert.Equal(["docs", "src", "readme", "api"], roots.Select(n => n.Value));
    }

    [Fact]
    public void Apply_single_tree_overload_ignores_cross_tree_change()
    {
        var roots = Sample();
        Assert.False(Apply(Change("api", "readme", TreeDropPosition.Before, from: "left", to: "right"), roots));
        Assert.Equal(["getting-started", "api"], roots[0].Children!.Select(n => n.Value));
    }

    [Fact]
    public void Apply_two_tree_overload_transfers_between_trees()
    {
        var left = Sample();
        var right = new List<Node> { Branch("inbox", Leaf("hello")) };
        var change = Change("api", "hello", TreeDropPosition.After, from: "left", to: "right");

        Assert.True(change.IsCrossTree);
        Assert.True(change.Apply(left, right, n => n.Children, n => n.Value));
        Assert.Equal(["getting-started"], left[0].Children!.Select(n => n.Value));
        Assert.Equal(["hello", "api"], right[0].Children!.Select(n => n.Value));
    }

    // ---- rendering --------------------------------------------------------------------------------

    [Fact]
    public void Renders_tree_roles_and_levels()
    {
        var cut = RenderTreeComponent(Sample(), expanded: ["docs"]);

        var tree = cut.Find("[role=tree]");
        Assert.Equal("Tree", tree.GetAttribute("aria-label"));

        var items = cut.FindAll("[role=treeitem]");
        Assert.Equal(5, items.Count); // docs (+2 children), src (collapsed), readme

        var docs = cut.Find("[data-part=branch][data-value=docs]");
        Assert.Equal("true", docs.GetAttribute("aria-expanded"));
        Assert.Equal("1", docs.GetAttribute("aria-level"));
        Assert.Equal("3", docs.GetAttribute("aria-setsize"));

        var child = cut.Find("[data-part=item][data-value=api]");
        Assert.Equal("2", child.GetAttribute("aria-level"));
        Assert.Equal("2", child.GetAttribute("aria-posinset"));

        Assert.Single(cut.FindAll("[role=group]")); // only the expanded branch renders its group
    }

    [Fact]
    public void Roving_tab_stop_starts_on_first_node()
    {
        var cut = RenderTreeComponent(Sample());
        Assert.Equal("0", cut.Find("[data-value=docs]").GetAttribute("tabindex"));
        Assert.Equal("-1", cut.Find("[data-part=item][data-value=readme]").GetAttribute("tabindex"));
    }

    // ---- expansion + selection ----------------------------------------------------------------------

    [Fact]
    public void Clicking_a_branch_row_expands_and_selects_it()
    {
        var cut = RenderTreeComponent(Sample());
        cut.Find("[data-part=branch-control][data-value=docs]").Click();

        Assert.Equal("true", cut.Find("[data-part=branch][data-value=docs]").GetAttribute("aria-expanded"));
        Assert.NotNull(cut.Find("[data-part=branch-control][data-value=docs]").GetAttribute("data-selected"));
        Assert.Equal(2, cut.FindAll("[data-part=item]").Count(e => e.GetAttribute("data-depth") == "1"));
    }

    // ---- controlled or not (ControllableState.IsControlled) -------------------------------------------

    private static bool Expanded(IRenderedComponent<BaseTree<Node>> cut, string value) =>
        cut.Find($"[data-part=branch][data-value={value}]").GetAttribute("aria-expanded") == "true";

    private static bool Selected(IRenderedComponent<BaseTree<Node>> cut, string selector) =>
        cut.Find(selector).GetAttribute("data-selected") is not null;

    // The tree keyed its lists on "the value is not null": a binding to a list that is still null
    // started uncontrolled, and the parent could not empty the tree again by passing null.
    [Fact]
    public void A_bound_list_that_is_still_null_is_controlled_and_follows_the_parent_back_to_null()
    {
        IReadOnlyList<string>? expanded = null;
        var cut = RenderTreeComponent(Sample(), configure: ps => ps
            .Add(t => t.ExpandedValuesChanged, EventCallback.Factory.Create<IReadOnlyList<string>>(this, v => expanded = v)));

        cut.Find("[data-part=branch-control][data-value=docs]").Click();
        Assert.Equal(["docs"], expanded);
        Assert.False(Expanded(cut, "docs"));   // controlled: nothing opens until the parent says so

        cut.Render(ps => ps.Add(t => t.ExpandedValues, expanded));
        Assert.True(Expanded(cut, "docs"));

        cut.Render(ps => ps.Add(t => t.ExpandedValues, null));
        Assert.False(Expanded(cut, "docs"));
    }

    [Fact]
    public void A_default_list_with_a_listener_only_listens()
    {
        IReadOnlyList<string> expanded = [];
        var cut = RenderTreeComponent(Sample(), expanded: [], configure: ps => ps
            .Add(t => t.ExpandedValuesChanged, EventCallback.Factory.Create<IReadOnlyList<string>>(this, v => expanded = v)));

        cut.Find("[data-part=branch-control][data-value=docs]").Click();
        Assert.Equal(["docs"], expanded);
        Assert.True(Expanded(cut, "docs"));
    }

    // Single selection keyed on "the value is set or the listener is bound", so a default next to
    // a listener was controlled with no value and the highlight never moved.
    [Fact]
    public void A_default_selection_with_a_listener_only_listens()
    {
        string? selected = null;
        var cut = RenderTreeComponent(Sample(), configure: ps => ps
            .Add(t => t.DefaultSelectedValue, "readme")
            .Add(t => t.SelectedValueChanged, EventCallback.Factory.Create<string?>(this, v => selected = v)));
        Assert.True(Selected(cut, "[data-part=item][data-value=readme]"));

        cut.Find("[data-part=branch-control][data-value=src]").Click();
        Assert.Equal("src", selected);
        Assert.True(Selected(cut, "[data-part=branch-control][data-value=src]"));
        Assert.False(Selected(cut, "[data-part=item][data-value=readme]"));
    }

    [Fact]
    public void A_one_way_selection_holds()
    {
        var cut = RenderTreeComponent(Sample(), configure: ps => ps.Add(t => t.SelectedValue, "readme"));

        cut.Find("[data-part=branch-control][data-value=src]").Click();
        Assert.True(Selected(cut, "[data-part=item][data-value=readme]"));
        Assert.False(Selected(cut, "[data-part=branch-control][data-value=src]"));
    }

    [Fact]
    public void Single_mode_selection_replaces()
    {
        string? selected = null;
        var cut = RenderTreeComponent(Sample(), configure: ps => ps
            .Add(t => t.SelectedValueChanged, EventCallback.Factory.Create<string?>(this, v => selected = v)));

        cut.Find("[data-part=item][data-value=readme]").Click();
        Assert.Equal("readme", selected);

        cut.Find("[data-part=branch-control][data-value=src]").Click();
        Assert.Equal("src", selected);
    }

    [Fact]
    public void Multiple_mode_ctrl_click_toggles_and_shift_click_ranges()
    {
        IReadOnlyList<string> selected = [];
        var cut = RenderTreeComponent(Sample(), expanded: ["docs"], configure: ps => ps
            .Add(t => t.SelectionMode, SelectionMode.Multiple)
            .Add(t => t.ExpandOnClick, false)
            .Add(t => t.DefaultSelectedValues, [])
            .Add(t => t.SelectedValuesChanged, EventCallback.Factory.Create<IReadOnlyList<string>>(this, v => selected = v)));

        cut.Find("[data-part=branch-control][data-value=docs]").Click();
        cut.Find("[data-part=item][data-value=api]").Click(new MouseEventArgs { CtrlKey = true });
        Assert.Equal(["api", "docs"], selected.Order());

        // A plain click re-anchors on api; shift-click then ranges api..src in visible order.
        cut.Find("[data-part=item][data-value=api]").Click();
        cut.Find("[data-part=branch-control][data-value=src]").Click(new MouseEventArgs { ShiftKey = true });
        Assert.Equal(["api", "src"], selected);
    }

    [Fact]
    public void Disabled_node_is_not_selectable()
    {
        IReadOnlyList<string> selected = [];
        var items = new List<Node> { Leaf("a"), Leaf("locked", disabled: true) };
        var cut = RenderTreeComponent(items, configure: ps => ps
            .Add(t => t.SelectionMode, SelectionMode.Multiple)
            .Add(t => t.DefaultSelectedValues, [])
            .Add(t => t.SelectedValuesChanged, EventCallback.Factory.Create<IReadOnlyList<string>>(this, v => selected = v)));

        cut.Find("[data-part=item][data-value=locked]").Click();
        Assert.Empty(selected);
    }

    // ---- keyboard --------------------------------------------------------------------------------------

    [Fact]
    public void ArrowDown_moves_the_roving_focus()
    {
        var cut = RenderTreeComponent(Sample());
        cut.Find("[data-value=docs]").KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });

        Assert.Equal("-1", cut.Find("[data-part=branch][data-value=docs]").GetAttribute("tabindex"));
        Assert.Equal("0", cut.Find("[data-part=branch][data-value=src]").GetAttribute("tabindex"));
        Assert.NotNull(cut.Find("[data-part=branch-control][data-value=src]").GetAttribute("data-focus"));
    }

    [Fact]
    public void ArrowRight_expands_then_enters_a_branch()
    {
        var cut = RenderTreeComponent(Sample());
        var docs = cut.Find("[data-value=docs]");

        docs.KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });
        Assert.Equal("true", cut.Find("[data-part=branch][data-value=docs]").GetAttribute("aria-expanded"));

        cut.Find("[data-value=docs]").KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });
        Assert.Equal("0", cut.Find("[data-part=item][data-value=getting-started]").GetAttribute("tabindex"));
    }

    [Fact]
    public void ArrowLeft_collapses_then_climbs_to_the_parent()
    {
        var cut = RenderTreeComponent(Sample(), expanded: ["docs"]);
        var child = cut.Find("[data-part=item][data-value=api]");

        child.KeyDown(new KeyboardEventArgs { Key = "ArrowLeft" }); // on a leaf: climb
        Assert.Equal("0", cut.Find("[data-part=branch][data-value=docs]").GetAttribute("tabindex"));

        cut.Find("[data-value=docs]").KeyDown(new KeyboardEventArgs { Key = "ArrowLeft" }); // on an open branch: collapse
        Assert.Equal("false", cut.Find("[data-part=branch][data-value=docs]").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Home_and_End_jump_to_the_edges()
    {
        var cut = RenderTreeComponent(Sample(), expanded: ["docs"]);
        cut.Find("[data-value=docs]").KeyDown(new KeyboardEventArgs { Key = "End" });
        Assert.Equal("0", cut.Find("[data-part=item][data-value=readme]").GetAttribute("tabindex"));

        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = "Home" });
        Assert.Equal("0", cut.Find("[data-part=branch][data-value=docs]").GetAttribute("tabindex"));
    }

    [Fact]
    public void Enter_selects_the_focused_node()
    {
        string? selected = null;
        var cut = RenderTreeComponent(Sample(), configure: ps => ps
            .Add(t => t.ExpandOnClick, false)
            .Add(t => t.SelectedValueChanged, EventCallback.Factory.Create<string?>(this, v => selected = v)));

        cut.Find("[data-value=docs]").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("docs", selected);
    }

    [Fact]
    public void Ctrl_A_selects_all_visible_in_multiple_mode()
    {
        IReadOnlyList<string> selected = [];
        var cut = RenderTreeComponent(Sample(), expanded: ["docs"], configure: ps => ps
            .Add(t => t.SelectionMode, SelectionMode.Multiple)
            .Add(t => t.DefaultSelectedValues, [])
            .Add(t => t.SelectedValuesChanged, EventCallback.Factory.Create<IReadOnlyList<string>>(this, v => selected = v)));

        cut.Find("[data-value=docs]").KeyDown(new KeyboardEventArgs { Key = "a", CtrlKey = true });
        Assert.Equal(["docs", "getting-started", "api", "src", "readme"], selected);
    }

    [Fact]
    public void Asterisk_expands_all_sibling_branches()
    {
        var cut = RenderTreeComponent(Sample());
        cut.Find("[data-value=docs]").KeyDown(new KeyboardEventArgs { Key = "*" });

        Assert.Equal("true", cut.Find("[data-part=branch][data-value=docs]").GetAttribute("aria-expanded"));
        Assert.Equal("true", cut.Find("[data-part=branch][data-value=src]").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Typeahead_jumps_to_the_next_match()
    {
        var cut = RenderTreeComponent(Sample());
        cut.Find("[data-value=docs]").KeyDown(new KeyboardEventArgs { Key = "r" });
        Assert.Equal("0", cut.Find("[data-part=item][data-value=readme]").GetAttribute("tabindex"));
    }

    // ---- checkboxes ------------------------------------------------------------------------------------

    [Fact]
    public void Checking_a_leaf_makes_the_branch_indeterminate_then_checked()
    {
        IReadOnlyList<string> checkedValues = [];
        var cut = RenderTreeComponent(Sample(), expanded: ["docs"], configure: ps => ps
            .Add(t => t.Checkable, true)
            .Add(t => t.DefaultCheckedValues, [])
            .Add(t => t.CheckedValuesChanged, EventCallback.Factory.Create<IReadOnlyList<string>>(this, v => checkedValues = v)));

        cut.Find("[data-part=item][data-value=api] [data-part=checkbox]").Click();
        Assert.Equal(["api"], checkedValues);
        Assert.Equal("mixed", cut.Find("[data-part=branch][data-value=docs]").GetAttribute("aria-checked"));

        cut.Find("[data-part=item][data-value=getting-started] [data-part=checkbox]").Click();
        Assert.Equal(["api", "getting-started"], checkedValues.Order());
        Assert.Equal("true", cut.Find("[data-part=branch][data-value=docs]").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Checking_a_branch_toggles_its_whole_subtree()
    {
        IReadOnlyList<string> checkedValues = [];
        var cut = RenderTreeComponent(Sample(), expanded: ["docs"], configure: ps => ps
            .Add(t => t.Checkable, true)
            .Add(t => t.DefaultCheckedValues, [])
            .Add(t => t.CheckedValuesChanged, EventCallback.Factory.Create<IReadOnlyList<string>>(this, v => checkedValues = v)));

        cut.Find("[data-part=branch-control][data-value=docs] [data-part=checkbox]").Click();
        Assert.Equal(["api", "getting-started"], checkedValues.Order());

        cut.Find("[data-part=branch-control][data-value=docs] [data-part=checkbox]").Click();
        Assert.Empty(checkedValues);
    }

    [Fact]
    public void Checking_a_branch_that_was_never_loaded_loads_its_children_and_checks_them()
    {
        IReadOnlyList<string> checkedValues = [];
        var loads = 0;
        var cut = RenderTreeComponent([Leaf("lazy"), Leaf("readme")], configure: ps => ps
            .Add(t => t.Checkable, true)
            .Add(t => t.HasChildrenSelector, n => n.Value == "lazy")
            .Add(t => t.LoadChildren, _ =>
            {
                loads++;
                return Task.FromResult<IReadOnlyList<Node>>([Leaf("one"), Leaf("two")]);
            })
            .Add(t => t.DefaultCheckedValues, [])
            .Add(t => t.CheckedValuesChanged, EventCallback.Factory.Create<IReadOnlyList<string>>(this, v => checkedValues = v)));

        // The checked list holds leaves, and this branch has none yet: the press used to do nothing.
        cut.Find("[data-part=branch-control][data-value=lazy] [data-part=checkbox]").Click();

        Assert.Equal(1, loads);
        Assert.Equal(["one", "two"], checkedValues.Order());
        var branch = cut.Find("[data-part=branch][data-value=lazy]");
        Assert.Equal("true", branch.GetAttribute("aria-checked"));
        Assert.Equal("false", branch.GetAttribute("aria-expanded")); // loaded, not opened

        // Loaded once: the next press only unchecks.
        cut.Find("[data-part=branch-control][data-value=lazy] [data-part=checkbox]").Click();
        Assert.Equal(1, loads);
        Assert.Empty(checkedValues);
    }

    [Fact]
    public void Checking_a_branch_whose_load_fails_checks_nothing_and_reports_the_failure()
    {
        var raised = 0;
        Node? failed = null;
        var cut = RenderTreeComponent([Leaf("lazy")], configure: ps => ps
            .Add(t => t.Checkable, true)
            .Add(t => t.HasChildrenSelector, n => n.Value == "lazy")
            .Add(t => t.LoadChildren, _ => Task.FromException<IReadOnlyList<Node>>(new InvalidOperationException("offline")))
            .Add(t => t.OnLoadChildrenError, EventCallback.Factory.Create<Node>(this, n => failed = n))
            .Add(t => t.DefaultCheckedValues, [])
            .Add(t => t.CheckedValuesChanged, EventCallback.Factory.Create<IReadOnlyList<string>>(this, _ => raised++)));

        cut.Find("[data-part=branch-control][data-value=lazy] [data-part=checkbox]").Click();

        Assert.Equal("lazy", failed?.Value);
        Assert.Equal(0, raised);
        Assert.Equal("false", cut.Find("[data-part=branch][data-value=lazy]").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Space_toggles_the_check_when_checkable()
    {
        IReadOnlyList<string> checkedValues = [];
        var cut = RenderTreeComponent(Sample(), configure: ps => ps
            .Add(t => t.Checkable, true)
            .Add(t => t.DefaultCheckedValues, [])
            .Add(t => t.CheckedValuesChanged, EventCallback.Factory.Create<IReadOnlyList<string>>(this, v => checkedValues = v)));

        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = " " });
        Assert.Equal(["readme"], checkedValues);
    }

    [Fact]
    public void Space_toggles_selection_in_multiple_mode()
    {
        IReadOnlyList<string> selected = [];
        var cut = RenderTreeComponent(Sample(), configure: ps => ps
            .Add(t => t.SelectionMode, SelectionMode.Multiple)
            .Add(t => t.DefaultSelectedValues, [])
            .Add(t => t.SelectedValuesChanged, EventCallback.Factory.Create<IReadOnlyList<string>>(this, v => selected = v)));

        // Non-adjacent multi-select without a pointer: toggle docs, then toggle readme.
        cut.Find("[data-value=docs]").KeyDown(new KeyboardEventArgs { Key = " " });
        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = " " });
        Assert.Equal(["docs", "readme"], selected.Order());

        cut.Find("[data-value=docs]").KeyDown(new KeyboardEventArgs { Key = " " });
        Assert.Equal(["readme"], selected);
    }

    // ---- keyboard drag (grab mode) -----------------------------------------------------------------------

    [Fact]
    public void Ctrl_Space_grabs_and_arrows_move_the_node()
    {
        TreeChange? change = null;
        var cut = RenderTreeComponent(Sample(), configure: ps => ps
            .Add(t => t.Draggable, true)
            .Add(t => t.OnMove, EventCallback.Factory.Create<TreeChange>(this, c => change = c)));

        var readme = cut.Find("[data-part=item][data-value=readme]");
        readme.KeyDown(new KeyboardEventArgs { Key = " ", CtrlKey = true }); // grab
        Assert.NotNull(cut.Find("[data-part=item][data-value=readme]").GetAttribute("data-grabbed"));

        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = "ArrowUp" });
        Assert.NotNull(change);
        Assert.Equal("readme", change!.SourceValue);
        Assert.Equal("src", change.TargetValue);
        Assert.Equal(TreeDropPosition.Before, change.Position);

        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = "Escape" }); // release
        Assert.Null(cut.Find("[data-part=item][data-value=readme]").GetAttribute("data-grabbed"));
    }

    [Fact]
    public void Grabbed_ArrowRight_moves_inside_the_branch_above()
    {
        TreeChange? change = null;
        var cut = RenderTreeComponent(Sample(), configure: ps => ps
            .Add(t => t.Draggable, true)
            .Add(t => t.OnMove, EventCallback.Factory.Create<TreeChange>(this, c => change = c)));

        var readme = cut.Find("[data-part=item][data-value=readme]");
        readme.KeyDown(new KeyboardEventArgs { Key = " ", CtrlKey = true });
        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });

        Assert.NotNull(change);
        Assert.Equal("src", change!.TargetValue); // the collapsed branch just above
        Assert.Equal(TreeDropPosition.Inside, change.Position);
        // The receiving branch was expanded so the moved node stays visible.
        Assert.Equal("true", cut.Find("[data-part=branch][data-value=src]").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Pinned_nodes_render_drag_disabled_and_refuse_the_grab()
    {
        var items = new List<Node> { Leaf("a"), Leaf("pinned"), Leaf("b") };
        var cut = RenderTreeComponent(items, configure: ps => ps
            .Add(t => t.Draggable, true)
            .Add(t => t.CanDrag, n => n.Value != "pinned")
            .Add(t => t.OnMove, EventCallback.Factory.Create<TreeChange>(this, _ => { })));

        var pinned = cut.Find("[data-part=item][data-value=pinned]");
        Assert.NotNull(pinned.GetAttribute("data-drag-disabled"));
        Assert.Null(cut.Find("[data-part=item][data-value=a]").GetAttribute("data-drag-disabled"));

        pinned.KeyDown(new KeyboardEventArgs { Key = " ", CtrlKey = true });
        Assert.Null(cut.Find("[data-part=item][data-value=pinned]").GetAttribute("data-grabbed"));
    }

    // ---- rename -----------------------------------------------------------------------------------------

    [Fact]
    public void F2_starts_a_rename_and_enter_commits_it()
    {
        TreeRename<Node>? rename = null;
        var cut = RenderTreeComponent(Sample(), configure: ps => ps
            .Add(t => t.Renamable, true)
            .Add(t => t.OnRename, EventCallback.Factory.Create<TreeRename<Node>>(this, r => rename = r)));

        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = "F2" });
        var input = cut.Find("[data-part=rename-input]");
        Assert.Equal("readme", input.GetAttribute("value"));

        input.Input("changelog");
        cut.Find("[data-part=rename-input]").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.NotNull(rename);
        Assert.Equal("readme", rename!.Value);
        Assert.Equal("changelog", rename.Text);
        Assert.Empty(cut.FindAll("[data-part=rename-input]"));
    }

    // ---- cross-tree drops ----------------------------------------------------------------------------------

    [Fact]
    public async Task Receiving_a_cross_tree_drop_adopts_the_carried_expansion()
    {
        // Expansion is per-tree state: without the carried values, a subtree dropped in from another
        // tree would always arrive collapsed (its first visit here has no expansion record).
        var cut = RenderTreeComponent(Sample());
        Assert.Equal("false", cut.Find("[data-part=branch][data-value=src]").GetAttribute("aria-expanded"));

        await cut.InvokeAsync(() => cut.Instance.NotifyReceiveMove(
            "src", null, "after", fromId: "other", toId: "t", expandedValues: ["src"]));

        Assert.Equal("true", cut.Find("[data-part=branch][data-value=src]").GetAttribute("aria-expanded"));
    }

    // ---- virtualization guards -----------------------------------------------------------------------------

    [Fact]
    public void Virtualize_combined_with_Draggable_throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            RenderTreeComponent(Sample(), configure: ps => ps
                .Add(t => t.Virtualize, true)
                .Add(t => t.Draggable, true)));
        Assert.Contains("Virtualize", ex.Message);
        Assert.Contains("Draggable", ex.Message);
    }

    [Fact]
    public void Virtualize_renders_a_flat_list_of_treeitems_with_no_groups()
    {
        var cut = RenderTreeComponent(Sample(), expanded: ["docs", "src"],
            configure: ps => ps.Add(t => t.Virtualize, true));

        // Flattened: treeitems exist, but there are no nested role=group containers.
        Assert.NotEmpty(cut.FindAll("[role=treeitem]"));
        Assert.Empty(cut.FindAll("[role=group]"));

        // Every rendered row is a self-contained, focusable treeitem row.
        var rows = cut.FindAll("[data-tree-row]");
        Assert.NotEmpty(rows);
        Assert.All(rows, el => Assert.NotNull(el.GetAttribute("tabindex")));
    }

    [Fact]
    public async Task Virtualize_row_height_mismatch_reaches_the_error_boundary()
    {
        // The measurement comes from the script. An exception thrown back at it would end as a
        // console line; the tree hands it to the renderer so the app's error handling shows it.
        var cut = Render(b =>
        {
            b.OpenComponent<ErrorBoundary>(0);
            b.AddComponentParameter(1, nameof(ErrorBoundary.ChildContent), (RenderFragment)(c =>
            {
                c.OpenComponent<BaseTree<Node>>(0);
                c.AddComponentParameter(1, nameof(BaseTree<Node>.Items), Sample());
                c.AddComponentParameter(2, nameof(BaseTree<Node>.ValueSelector), (Func<Node, string>)(n => n.Value));
                c.AddComponentParameter(3, nameof(BaseTree<Node>.Virtualize), true);
                c.CloseComponent();
            }));
            b.AddComponentParameter(2, nameof(ErrorBoundary.ErrorContent),
                (RenderFragment<Exception>)(error => e => e.AddMarkupContent(0, $"<p data-reported>{error.GetType().Name}</p>")));
            b.CloseComponent();
        });
        var tree = cut.FindComponent<BaseTree<Node>>();

        // Default ItemSize is 36; a measured 50px row is a misconfiguration. The call itself
        // returns: nothing is thrown back at the script.
        await cut.InvokeAsync(() => tree.Instance.OnVirtualMeasure(50));

        cut.WaitForAssertion(() =>
            Assert.Equal("InvalidOperationException", cut.Find("[data-reported]").TextContent));
    }

    [Fact]
    public void Virtualize_matching_row_height_does_not_throw()
    {
        var cut = RenderTreeComponent(Sample(), configure: ps => ps.Add(t => t.Virtualize, true));

        cut.Instance.OnVirtualMeasure(36); // equals the default ItemSize - no exception
    }

    // ---- helpers ------------------------------------------------------------------------------------------

    private IRenderedComponent<BaseTree<Node>> RenderTreeComponent(
        List<Node> items,
        IReadOnlyList<string>? expanded = null,
        Action<ComponentParameterCollectionBuilder<BaseTree<Node>>>? configure = null)
    {
        return Render<BaseTree<Node>>(ps =>
        {
            ps.Add(t => t.Items, items)
              .Add(t => t.ValueSelector, n => n.Value)
              .Add(t => t.TextSelector, n => n.Text)
              .Add(t => t.ChildrenSelector, n => n.Children)
              .Add(t => t.DisabledSelector, n => n.Disabled);
            if (expanded is not null) ps.Add(t => t.DefaultExpandedValues, expanded);
            configure?.Invoke(ps);
        });
    }

    // ---- labels and announcements ------------------------------------------------------------------------

    private static string LiveText(IRenderedComponent<BaseTree<Node>> cut) => cut.Find("[role=status]").TextContent.Trim();

    [Fact]
    public void Keyboard_moves_are_announced_in_English_by_default()
    {
        var cut = RenderTreeComponent(Sample(), configure: ps => ps
            .Add(t => t.Draggable, true)
            .Add(t => t.OnMove, EventCallback.Factory.Create<TreeChange>(this, _ => { })));

        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = " ", CtrlKey = true });
        Assert.Equal("Grabbed readme. Use the arrow keys to move, Control Space or Enter to drop, Escape to cancel.", LiveText(cut));
        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = "ArrowUp" });
        Assert.Equal("Moved readme.", LiveText(cut));
        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.Equal("Move cancelled.", LiveText(cut));
    }

    [Fact]
    public void Announcement_words_the_grab_move_drop_and_rename()
    {
        var seen = new List<string>();
        var cut = RenderTreeComponent(Sample(), configure: ps => ps
            .Add(t => t.Draggable, true)
            .Add(t => t.Renamable, true)
            .Add(t => t.OnMove, EventCallback.Factory.Create<TreeChange>(this, _ => { }))
            .Add(t => t.Announcement, a =>
            {
                seen.Add($"{a.Kind} {a.Node}");
                return $"{a.Kind}: {a.Node}";
            }));

        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = " ", CtrlKey = true });
        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = "ArrowUp" });
        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("Dropped: readme", LiveText(cut));

        cut.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = "F2" });
        cut.Find("[data-part=rename-input]").Input("changelog");
        cut.Find("[data-part=rename-input]").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("Renamed: changelog", LiveText(cut));

        Assert.Equal(new[] { "Grabbed readme", "Moved readme", "Dropped readme", "Renamed changelog" }, seen);
    }

    [Fact]
    public async Task A_pointer_drop_names_the_node_by_its_text()
    {
        var cut = Render<BaseTree<Node>>(ps => ps
            .Add(t => t.Items, Sample())
            .Add(t => t.ValueSelector, n => n.Value)
            .Add(t => t.TextSelector, n => n.Value.ToUpperInvariant())
            .Add(t => t.ChildrenSelector, n => n.Children)
            .Add(t => t.Draggable, true)
            .Add(t => t.OnMove, EventCallback.Factory.Create<TreeChange>(this, _ => { })));

        await cut.InvokeAsync(() => cut.Instance.NotifyMove("readme", "src", "before", "", ""));

        Assert.Equal("Moved README.", LiveText(cut));
    }

    [Fact]
    public void A_failed_load_is_announced_through_Announcement()
    {
        var items = new List<Node> { Leaf("lazy") };
        var cut = RenderTreeComponent(items, configure: ps => ps
            .Add(t => t.HasChildrenSelector, n => n.Value == "lazy")
            .Add(t => t.LoadChildren, _ => Task.FromException<IReadOnlyList<Node>>(new InvalidOperationException("offline")))
            .Add(t => t.Announcement, a => a.Kind == TreeAnnouncementKind.LoadFailed ? $"تعذر تحميل {a.Node}" : a.Message));

        cut.Find("[data-part=branch-control][data-value=lazy]").Click();

        Assert.Equal("تعذر تحميل lazy", LiveText(cut));
        Assert.Equal("false", cut.Find("[data-part=branch][data-value=lazy]").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Rename_box_takes_its_name_from_RenameAriaLabel()
    {
        var english = RenderTreeComponent(Sample(), configure: ps => ps.Add(t => t.Renamable, true));
        english.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = "F2" });
        Assert.Equal("Rename", english.Find("[data-part=rename-input]").GetAttribute("aria-label"));

        var arabic = RenderTreeComponent(Sample(), configure: ps => ps
            .Add(t => t.Renamable, true)
            .Add(t => t.RenameAriaLabel, "إعادة التسمية"));
        arabic.Find("[data-part=item][data-value=readme]").KeyDown(new KeyboardEventArgs { Key = "F2" });
        Assert.Equal("إعادة التسمية", arabic.Find("[data-part=rename-input]").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Virtualize_keeps_rows_in_the_window_when_the_list_shrinks_under_a_deep_scroll()
    {
        var many = Enumerable.Range(0, 500).Select(i => Leaf($"n{i}")).ToList();
        var cut = RenderTreeComponent(many, configure: ps => ps.Add(t => t.Virtualize, true));
        await cut.InvokeAsync(() => cut.Instance.OnVirtualScroll(16_000, 480)); // far down the list
        Assert.NotEmpty(cut.FindAll("[data-tree-row]"));

        // A search leaves ten rows while the last reported offset still points far past them.
        cut.Render(ps => ps.Add(t => t.Items, many.Take(10).ToList()));

        Assert.Equal(10, cut.FindAll("[data-tree-row]").Count);
    }

    [Fact]
    public void Typeahead_with_the_same_letter_again_cycles_through_its_matches()
    {
        var cut = RenderTreeComponent([Leaf("apple"), Leaf("avocado"), Leaf("banana"), Leaf("apricot")]);

        cut.Find("[data-part=item][data-value=apple]").KeyDown(new KeyboardEventArgs { Key = "a" });
        Assert.Equal("0", cut.Find("[data-part=item][data-value=avocado]").GetAttribute("tabindex"));

        // The buffer is "aa" now, which no node starts with: the second press used to do nothing.
        cut.Find("[data-part=item][data-value=avocado]").KeyDown(new KeyboardEventArgs { Key = "a" });
        Assert.Equal("0", cut.Find("[data-part=item][data-value=apricot]").GetAttribute("tabindex"));

        cut.Find("[data-part=item][data-value=apricot]").KeyDown(new KeyboardEventArgs { Key = "a" });
        Assert.Equal("0", cut.Find("[data-part=item][data-value=apple]").GetAttribute("tabindex"));
    }

    [Fact]
    public void Checking_a_branch_with_nothing_under_it_raises_no_change()
    {
        var raised = 0;
        var cut = RenderTreeComponent([Branch("empty"), Leaf("readme")], configure: ps => ps
            .Add(t => t.Checkable, true)
            .Add(t => t.DefaultCheckedValues, [])
            .Add(t => t.CheckedValuesChanged, EventCallback.Factory.Create<IReadOnlyList<string>>(this, _ => raised++)));

        cut.Find("[data-part=branch-control][data-value=empty] [data-part=checkbox]").Click();

        Assert.Equal(0, raised);
    }

    [Fact]
    public void Marquee_speed_reaches_the_script_at_creation_and_on_every_change()
    {
        JSInterop.SetupModule("./_content/blaizio.base/dist/tree.js").Mode = JSRuntimeMode.Loose;
        var module = JSInterop.SetupModule("./_content/blaizio.base/dist/marquee.js");
        module.Mode = JSRuntimeMode.Loose;
        var instance = module.SetupModule(invocation => invocation.Identifier == "createMarquee");
        instance.Mode = JSRuntimeMode.Loose;

        var cut = RenderTreeComponent(Sample());
        Assert.Empty(module.Invocations);

        // createMarquee(root, speed, row)
        cut.Render(ps => ps.Add(t => t.MarqueeLabels, true));
        Assert.Equal(80d, Assert.Single(module.Invocations, i => i.Identifier == "createMarquee").Arguments[1]);
        Assert.DoesNotContain(instance.Invocations, i => i.Identifier == "update");

        cut.Render(ps => ps.Add(t => t.MarqueeSpeed, 40));
        Assert.Equal(40d, Assert.Single(instance.Invocations, i => i.Identifier == "update").Arguments[0]);

        // In the same render as another change that the tree's script hears about.
        cut.Render(ps => ps.Add(t => t.MarqueeSpeed, 120).Add(t => t.Disabled, true));
        Assert.Equal(120d, instance.Invocations.Last(i => i.Identifier == "update").Arguments[0]);

        cut.Render(ps => ps.Add(t => t.MarqueeLabels, false));
        Assert.Single(instance.Invocations, i => i.Identifier == "dispose");
    }

    [Fact]
    public async Task One_tooltip_shows_the_reported_label_and_moves_on_with_a_surface_of_its_own()
    {
        var tooltip = JSInterop.SetupModule("./_content/blaizio.base/dist/tooltip.js");
        tooltip.Mode = JSRuntimeMode.Loose;
        RenderFragment<string> content = text => builder =>
        {
            builder.OpenComponent<BaseTooltipContent>(0);
            builder.AddComponentParameter(1, nameof(BaseTooltipContent.Inline), true);
            builder.AddComponentParameter(2, nameof(BaseTooltipContent.ChildContent), (RenderFragment)(c => c.AddContent(0, text)));
            builder.CloseComponent();
        };
        var cut = RenderTreeComponent(Sample(), configure: ps => ps.Add(t => t.LabelTooltipContent, content));
        // One for the tree, outside the role=tree element, which may own tree items only.
        var labels = cut.FindComponent<TreeLabelTooltip>().Instance;
        Assert.Single(cut.FindComponents<BaseTooltip>());
        Assert.Single(tooltip.Invocations, i => i.Identifier == "createLabelTooltip");
        Assert.Empty(cut.FindAll("[role=tooltip]"));

        await cut.InvokeAsync(() => labels.OnLabelChanged("readme", true));
        Assert.Equal("readme", cut.Find("[role=tooltip][data-state=open]").TextContent);
        Assert.Empty(cut.FindAll("[role=tree] [role=tooltip]"));
        var first = cut.FindComponent<BaseTooltipContent>().Instance;

        await cut.InvokeAsync(() => labels.OnLabelChanged("docs", true));
        Assert.Equal("docs", Assert.Single(cut.FindAll("[role=tooltip]")).TextContent);
        Assert.NotSame(first, cut.FindComponent<BaseTooltipContent>().Instance);

        await cut.InvokeAsync(() => labels.OnLabelChanged(null, false));
        Assert.Empty(cut.FindAll("[role=tooltip][data-state=open]"));

        // The pointer waits out the delay, and moving on ends the wait.
        var waiting = cut.InvokeAsync(() => labels.OnLabelChanged("src", false));
        Assert.Empty(cut.FindAll("[role=tooltip][data-state=open]"));
        await cut.InvokeAsync(() => labels.OnLabelChanged(null, false));
        await waiting.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Empty(cut.FindAll("[role=tooltip][data-state=open]"));
    }
}
