using Blaizio;
using Blaizio.Ui;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Xunit;

namespace Blaizio.Ui.Tests;

/// <summary>
/// The three theme controls (segmented switcher, one-button toggle, menu group) over a theme
/// service: what they show for the stored preference, what they ask the service for, and that they
/// follow a change made anywhere else.
/// </summary>
public class ThemeSwitcherTests : BunitContext
{
    private readonly FakeThemes _themes = new();

    public ThemeSwitcherTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddBlaizio();
        Services.AddScoped<IThemeService>(_ => _themes);
    }

    // A theme service with a stored preference and an operating system that is light or dark.
    private sealed class FakeThemes : IThemeService
    {
        public string Theme = "system";
        public bool SystemDark;
        public bool Disconnected;
        public List<string> Asked { get; } = [];

        // What the service remembers from before the control was created; null = nothing yet.
        public string? LastKnownTheme { get; set; }
        public string? LastKnownResolvedTheme { get; set; }

        // While set, the browser has not answered a read yet: what is rendered is the first frame.
        public TaskCompletionSource? Answer;

        public event Action<ThemeChangedEventArgs>? ThemeChanged;

        public int Listeners => ThemeChanged?.GetInvocationList().Length ?? 0;

        private string Resolved => Theme == "system" ? (SystemDark ? "dark" : "light") : Theme;

        private T Connected<T>(T value) => Disconnected ? throw new JSDisconnectedException("gone") : value;

        public async ValueTask<string> GetThemeAsync()
        {
            if (Answer is { } answer) await answer.Task;
            return Connected(Theme);
        }

        public async ValueTask<string> GetResolvedThemeAsync()
        {
            if (Answer is { } answer) await answer.Task;
            return Connected(Resolved);
        }

        public ValueTask SetThemeAsync(string theme)
        {
            Connected(0);
            Asked.Add(theme);
            Theme = theme;
            ThemeChanged?.Invoke(new ThemeChangedEventArgs(Theme, Resolved));
            return ValueTask.CompletedTask;
        }

        public ValueTask<string> GetStyleAsync() => new("ember");
        public ValueTask SetStyleAsync(string style) => ValueTask.CompletedTask;
        public ValueTask<string> GetPresetAsync() => new("default");
        public ValueTask SetPresetAsync(string preset) => ValueTask.CompletedTask;
        public ValueTask<Direction> GetDirectionAsync() => new(Direction.Ltr);
        public ValueTask SetDirectionAsync(Direction direction) => ValueTask.CompletedTask;
        public ValueTask<string> GetChartAsync() => new("default");
        public ValueTask SetChartAsync(string chart) => ValueTask.CompletedTask;
        public ValueTask<string> GetRadiusAsync() => new("default");
        public ValueTask SetRadiusAsync(string radius) => ValueTask.CompletedTask;
        public ValueTask<string> GetFontAsync() => new("default");
        public ValueTask SetFontAsync(string font) => ValueTask.CompletedTask;
        public ValueTask<string> GetHeadingAsync() => new("default");
        public ValueTask SetHeadingAsync(string heading) => ValueTask.CompletedTask;
    }

    // The drawing of an icon, to tell which one a control shows.
    private string Drawing(Icon icon) => Render<BzIcon>(p => p.Add(x => x.Icon, icon)).Find("svg").InnerHtml;

    // ---- the segmented switcher ---------------------------------------------------------------

    private static string[] Checked(IRenderedComponent<IComponent> cut) =>
        [.. cut.FindAll("[role=radio]").Select(option => option.GetAttribute("aria-checked") ?? "")];

    [Fact]
    public void The_switcher_is_a_named_radio_group_of_three_named_options()
    {
        var cut = Render<BzThemeSwitcher>(p => p.Add(x => x.Class, "ms-auto").AddUnmatched("id", "theme"));

        var group = cut.Find("[data-slot=theme-switcher]");
        Assert.Equal("radiogroup", group.GetAttribute("role"));
        Assert.Equal("Theme", group.GetAttribute("aria-label"));
        Assert.Equal("theme", group.Id);
        Assert.Contains("ms-auto", group.ClassList);
        Assert.Equal(
            ["System theme", "Light theme", "Dark theme"],
            cut.FindAll("[role=radio]").Select(option => option.GetAttribute("aria-label")));
    }

    [Theory]
    [InlineData("system", new[] { "true", "false", "false" })]
    [InlineData("light", new[] { "false", "true", "false" })]
    [InlineData("dark", new[] { "false", "false", "true" })]
    public void The_switcher_marks_the_stored_preference(string stored, string[] expected)
    {
        _themes.Theme = stored;
        // Following the system stays "system", whatever the system resolves to.
        _themes.SystemDark = true;

        var cut = Render<BzThemeSwitcher>();

        Assert.Equal(expected, Checked(cut));
        Assert.Equal(
            expected.Select(state => state == "true" ? "on" : "off"),
            cut.FindAll("[role=radio]").Select(option => option.GetAttribute("data-state")));
    }

    [Fact]
    public void Picking_an_option_asks_the_service_and_moves_the_mark()
    {
        _themes.Theme = "light";
        var cut = Render<BzThemeSwitcher>();

        cut.Find("[aria-label='Dark theme']").Click();

        Assert.Equal(["dark"], _themes.Asked);
        Assert.Equal(["false", "false", "true"], Checked(cut));
    }

    [Fact]
    public void The_system_option_can_be_left_out()
    {
        var cut = Render<BzThemeSwitcher>(p => p.Add(x => x.ShowSystem, false));

        Assert.Equal(["Light theme", "Dark theme"], cut.FindAll("[role=radio]").Select(option => option.GetAttribute("aria-label")));
    }

    [Fact]
    public async Task Every_control_follows_a_change_made_somewhere_else()
    {
        _themes.Theme = "light";
        var switcher = Render<BzThemeSwitcher>();
        var toggle = Render<BzThemeToggle>();
        var sun = Drawing(BzGlyphs.Sun);
        var moon = Drawing(BzGlyphs.Moon);
        Assert.Equal(sun, toggle.Find("svg").InnerHtml);

        await switcher.InvokeAsync(() => _themes.SetThemeAsync("dark").AsTask());

        Assert.Equal(["false", "false", "true"], Checked(switcher));
        toggle.WaitForAssertion(() => Assert.Equal(moon, toggle.Find("svg").InnerHtml));
    }

    [Fact]
    public void A_control_that_is_gone_stops_listening()
    {
        var cut = Render<BzThemeSwitcher>();
        Assert.Equal(1, _themes.Listeners);

        cut.Instance.Dispose();

        Assert.Equal(0, _themes.Listeners);
    }

    [Fact]
    public void A_circuit_that_is_gone_is_not_an_error()
    {
        _themes.Disconnected = true;

        var cut = Render<BzThemeSwitcher>();
        cut.Find("[aria-label='Dark theme']").Click();

        // Nothing could be read or applied: the preference stays unknown, and no option is marked.
        Assert.Equal(["false", "false", "false"], Checked(cut));
        Assert.Empty(_themes.Asked);
    }

    // ---- before the browser has answered ------------------------------------------------------

    [Fact]
    public void Until_the_preference_is_known_no_option_is_marked()
    {
        _themes.Theme = "light";
        _themes.Answer = new TaskCompletionSource();

        var cut = Render<BzThemeSwitcher>();

        // Not "system" for a moment and "light" after: nothing, then the answer.
        Assert.Equal(["false", "false", "false"], Checked(cut));

        _themes.Answer.SetResult();
        cut.WaitForAssertion(() => Assert.Equal(["false", "true", "false"], Checked(cut)));
    }

    [Fact]
    public void A_control_starts_from_what_the_service_remembers()
    {
        _themes.Theme = "light";
        (_themes.LastKnownTheme, _themes.LastKnownResolvedTheme) = ("light", "light");
        _themes.Answer = new TaskCompletionSource();

        var cut = Render<BzThemeSwitcher>();

        // The first frame, before the browser has answered.
        Assert.Equal(["false", "true", "false"], Checked(cut));

        var renders = cut.RenderCount;
        _themes.Answer.SetResult();
        // The answer agrees with what was remembered: nothing to render again.
        Assert.Equal(renders, cut.RenderCount);
    }

    [Fact]
    public void A_remembered_preference_that_is_out_of_date_is_corrected_by_the_answer()
    {
        // Changed where the service was not told (another tab).
        _themes.Theme = "dark";
        (_themes.LastKnownTheme, _themes.LastKnownResolvedTheme) = ("light", "light");
        _themes.Answer = new TaskCompletionSource();

        var cut = Render<BzThemeSwitcher>();
        Assert.Equal(["false", "true", "false"], Checked(cut));

        _themes.Answer.SetResult();
        cut.WaitForAssertion(() => Assert.Equal(["false", "false", "true"], Checked(cut)));
    }

    [Fact]
    public async Task A_change_reported_while_the_browser_is_answering_wins_over_the_answer()
    {
        _themes.Theme = "light";
        _themes.Answer = new TaskCompletionSource();
        var cut = Render<BzThemeSwitcher>();
        var answer = _themes.Answer;

        // The read is on its way with "light"; the theme is set to dark before it lands.
        _themes.Answer = null;
        await cut.InvokeAsync(() => _themes.SetThemeAsync("dark").AsTask());
        _themes.Theme = "light"; // what the overtaken read still carries
        answer.SetResult();

        cut.WaitForAssertion(() => Assert.Equal(["false", "false", "true"], Checked(cut)));
    }

    [Fact]
    public void The_switcher_names_can_be_replaced()
    {
        var cut = Render<BzThemeSwitcher>(p => p
            .Add(x => x.Label, "المظهر")
            .Add(x => x.SystemLabel, "النظام")
            .Add(x => x.LightLabel, "فاتح")
            .Add(x => x.DarkLabel, "داكن"));

        Assert.Equal("المظهر", cut.Find("[role=radiogroup]").GetAttribute("aria-label"));
        Assert.Equal(["النظام", "فاتح", "داكن"], cut.FindAll("[role=radio]").Select(option => option.GetAttribute("aria-label")));
    }

    // ---- the toggle ---------------------------------------------------------------------------

    [Theory]
    [InlineData("light", false, "dark")]
    [InlineData("dark", false, "light")]
    // From "system" the flip lands on an explicit choice: the opposite of what is on screen.
    [InlineData("system", false, "dark")]
    [InlineData("system", true, "light")]
    public void The_toggle_flips_what_is_on_screen(string stored, bool systemDark, string asked)
    {
        (_themes.Theme, _themes.SystemDark) = (stored, systemDark);
        var cut = Render<BzThemeToggle>();
        var onScreenDark = stored == "dark" || (stored == "system" && systemDark);
        Assert.Equal(Drawing(onScreenDark ? BzGlyphs.Moon : BzGlyphs.Sun), cut.Find("svg").InnerHtml);

        cut.Find("button").Click();

        Assert.Equal([asked], _themes.Asked);
        Assert.Equal(Drawing(asked == "dark" ? BzGlyphs.Moon : BzGlyphs.Sun), cut.Find("svg").InnerHtml);
    }

    [Fact]
    public void With_the_system_stop_the_toggle_cycles_through_all_three_and_shows_the_preference()
    {
        (_themes.Theme, _themes.SystemDark) = ("light", true);
        var cut = Render<BzThemeToggle>(p => p.Add(x => x.ShowSystem, true));
        Assert.Equal(Drawing(BzGlyphs.Sun), cut.Find("svg").InnerHtml);

        cut.Find("button").Click();
        Assert.Equal(Drawing(BzGlyphs.Moon), cut.Find("svg").InnerHtml);

        cut.Find("button").Click();
        // A monitor while following the system, even though the system is dark.
        Assert.Equal(Drawing(BzGlyphs.DeviceDesktop), cut.Find("svg").InnerHtml);

        cut.Find("button").Click();
        Assert.Equal(["dark", "system", "light"], _themes.Asked);
    }

    [Fact]
    public void The_toggle_is_named_for_screen_readers_and_takes_class_and_attributes()
    {
        var plain = Render<BzThemeToggle>().Find("button");
        Assert.Equal("Toggle theme", plain.TextContent.Trim());
        Assert.Contains("sr-only", plain.QuerySelector("span")!.ClassList);

        var custom = Render<BzThemeToggle>(p => p
            .Add(x => x.Label, "Switch appearance")
            .Add(x => x.Class, "rounded-full")
            .AddUnmatched("id", "appearance")).Find("button");
        Assert.Equal("Switch appearance", custom.TextContent.Trim());
        Assert.Equal("appearance", custom.Id);
        Assert.Contains("rounded-full", custom.ClassList);
        Assert.Contains("bz-theme-toggle", custom.ClassList);
    }

    [Fact]
    public void Until_the_theme_is_known_the_toggle_lets_the_page_pick_its_icon()
    {
        _themes.Theme = "dark";
        _themes.Answer = new TaskCompletionSource();

        var cut = Render<BzThemeToggle>();

        // Both drawings: the sun hides on a dark page, the moon shows only there.
        var icons = cut.FindAll("svg");
        Assert.Equal([Drawing(BzGlyphs.Sun), Drawing(BzGlyphs.Moon)], icons.Select(icon => icon.InnerHtml));
        Assert.Contains("dark:hidden", icons[0].ClassList);
        Assert.Contains("hidden", icons[1].ClassList);
        Assert.Contains("dark:block", icons[1].ClassList);

        _themes.Answer.SetResult();
        cut.WaitForAssertion(() => Assert.Equal(Drawing(BzGlyphs.Moon), Assert.Single(cut.FindAll("svg")).InnerHtml));
    }

    [Fact]
    public void A_toggle_that_starts_from_a_remembered_theme_draws_one_icon_at_once()
    {
        _themes.Theme = "dark";
        (_themes.LastKnownTheme, _themes.LastKnownResolvedTheme) = ("dark", "dark");
        _themes.Answer = new TaskCompletionSource();

        var cut = Render<BzThemeToggle>();

        Assert.Equal(Drawing(BzGlyphs.Moon), Assert.Single(cut.FindAll("svg")).InnerHtml);
    }

    // ---- the menu group -----------------------------------------------------------------------

    private IRenderedComponent<BzDropdownMenu> Menu(
        bool showSystem = true,
        bool open = true,
        Action<ComponentParameterCollectionBuilder<BzThemeMenu>>? parameters = null) =>
        Render<BzDropdownMenu>(p => p
            .Add(x => x.DefaultOpen, open)
            .AddChildContent<BzDropdownMenuTrigger>(trigger => trigger.AddChildContent("Account"))
            .AddChildContent<BzDropdownMenuContent>(content => content
                .AddChildContent<BzThemeMenu>(menu =>
                {
                    menu.Add(x => x.ShowSystem, showSystem);
                    parameters?.Invoke(menu);
                })));

    private static string[] CheckedChoices(IRenderedComponent<BzDropdownMenu> cut) =>
        [.. cut.FindAll("[role=menuitemradio]").Select(item => item.GetAttribute("aria-checked") ?? "")];

    [Fact]
    public void The_menu_group_lists_the_three_choices_and_checks_the_stored_one()
    {
        _themes.Theme = "dark";

        var cut = Menu();

        var items = cut.FindAll("[role=menuitemradio]");
        Assert.Equal(["Light", "Dark", "System"], items.Select(item => item.TextContent.Trim()));
        Assert.Equal(["false", "true", "false"], items.Select(item => item.GetAttribute("aria-checked")));
    }

    [Fact]
    public void Picking_a_menu_choice_asks_the_service()
    {
        _themes.Theme = "dark";
        var cut = Menu();

        cut.FindAll("[role=menuitemradio]")[0].Click();

        Assert.Equal(["light"], _themes.Asked);
    }

    [Fact]
    public void The_menu_group_can_leave_the_system_choice_out()
    {
        Assert.Equal(["Light", "Dark"], Menu(showSystem: false).FindAll("[role=menuitemradio]").Select(item => item.TextContent.Trim()));
    }

    [Fact]
    public void The_menu_choices_can_be_renamed()
    {
        var cut = Menu(parameters: menu => menu
            .Add(x => x.LightLabel, "فاتح")
            .Add(x => x.DarkLabel, "داكن")
            .Add(x => x.SystemLabel, "النظام"));

        Assert.Equal(["فاتح", "داكن", "النظام"], cut.FindAll("[role=menuitemradio]").Select(item => item.TextContent.Trim()));
    }

    [Fact]
    public void A_menu_that_opens_later_checks_the_remembered_choice_in_its_first_frame()
    {
        // The menu is closed: its content, and the theme group in it, does not exist yet.
        _themes.Theme = "light";
        (_themes.LastKnownTheme, _themes.LastKnownResolvedTheme) = ("light", "light");
        var cut = Menu(open: false);
        Assert.Empty(cut.FindAll("[role=menuitemradio]"));

        // Opening creates the group. The browser has not answered its read yet.
        _themes.Answer = new TaskCompletionSource();
        cut.Find("button").Click();

        // Light at once: not "System" first and "Light" a moment later.
        Assert.Equal(["true", "false", "false"], CheckedChoices(cut));
    }

    [Fact]
    public void With_nothing_remembered_a_menu_checks_no_choice_until_the_browser_answers()
    {
        _themes.Theme = "light";
        _themes.Answer = new TaskCompletionSource();

        var cut = Menu();

        Assert.Equal(["false", "false", "false"], CheckedChoices(cut));

        _themes.Answer.SetResult();
        cut.WaitForAssertion(() => Assert.Equal(["true", "false", "false"], CheckedChoices(cut)));
    }
}
