using Blaizio;
using Blaizio.Ui;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blaizio.Ui.Tests;

/// <summary>
/// BzSignature: what each Show parameter takes away, the lists that replace the built-in ones, the
/// history, the drafts each way of signing keeps, and what a page that owns the value sees.
/// </summary>
public class SignatureTests : BunitContext
{
    public SignatureTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddBlaizio();
    }

    // What the script reports for one finished line.
    private static Task DrawAsync(IRenderedComponent<BzSignature> cut, string path = "M0 0L9 9Z", string color = "#18181b")
    {
        var pad = cut.FindComponent<BaseSignaturePad>();
        return pad.InvokeAsync(() =>
        {
            pad.Instance.OnStrokePart(0, path);
            return pad.Instance.OnStrokeEnd(0, color, 1);
        });
    }

    // As @bind-Value does: what comes out goes back in.
    private IRenderedComponent<BzSignature> Bound(Action<SignatureValue?> seen, params SignatureMode[] modes)
    {
        IRenderedComponent<BzSignature> cut = null!;
        cut = Render<BzSignature>(p =>
        {
            if (modes.Length > 0) p.Add(x => x.Modes, modes);
            p.Add(x => x.Value, null);
            p.Add(x => x.ValueChanged, (SignatureValue? value) =>
            {
                seen(value);
                cut.Render(q => q.Add(x => x.Value, value));
            });
        });
        return cut;
    }

    private static int Lines(IRenderedComponent<BzSignature> cut) => cut.FindAll("[data-bz-signature-ink] path").Count;

    private static AngleSharp.Dom.IElement Button(IRenderedComponent<BzSignature> cut, string name) =>
        cut.FindAll("button").Single(b => b.GetAttribute("aria-label") == name || b.TextContent.Trim() == name);

    private static bool Has(IRenderedComponent<BzSignature> cut, string slot) => cut.FindAll($"[data-slot={slot}]").Count > 0;

    private static SignatureValue Drawn(int lines) => new()
    {
        Mode = SignatureMode.Draw,
        Strokes = [.. Enumerable.Range(0, lines).Select(i => new SignatureStroke { Path = $"M{i} 0" })],
    };

    [Fact]
    public void Everything_but_the_download_is_there_by_default()
    {
        var cut = Render<BzSignature>();

        Assert.All(["signature-modes", "signature-pad", "signature-pens", "signature-thickness", "signature-inks", "signature-guide", "signature-placeholder"],
            slot => Assert.True(Has(cut, slot), slot));
        Assert.NotNull(Button(cut, "Undo"));
        Assert.NotNull(Button(cut, "Clear"));
        Assert.NotNull(cut.Find("[data-slot=signature-custom-ink]"));
        Assert.DoesNotContain(cut.FindAll("button"), b => b.GetAttribute("aria-label") == "Download");
        // Fonts belong to typing.
        Assert.False(Has(cut, "signature-fonts"));
    }

    // The icon follows the line a pen draws, so a pen that is renamed or made up still gets one.
    public static TheoryData<SignaturePen, string> PenIcons => new()
    {
        { SignaturePen.Fountain, BzGlyphs.Feather.Body },
        { SignaturePen.Ballpoint, BzGlyphs.Ballpen.Body },
        { SignaturePen.Marker, BzGlyphs.Highlight.Body },
        { SignaturePen.Brush, BzGlyphs.Brush.Body },
        { SignaturePen.Brush with { Name = "Pinsel" }, BzGlyphs.Brush.Body },
        { new("Quill") { Thin = 0.3, Thick = 3.2 }, BzGlyphs.Brush.Body },
        { new("Felt tip") { Thin = 1.5, Thick = 1.6, Taper = false }, BzGlyphs.Highlight.Body },
    };

    [Theory]
    [MemberData(nameof(PenIcons), DisableDiscoveryEnumeration = true)]
    public void A_pen_without_an_icon_gets_the_one_that_fits_its_line(SignaturePen pen, string body)
    {
        var cut = Render<BzSignature>(p => p.Add(x => x.Pen, pen));

        var drawn = cut.FindAll("[data-slot=signature-pens] [data-slot=signature-pen-icon] svg path").Select(path => path.GetAttribute("d"));
        Assert.Equal(System.Text.RegularExpressions.Regex.Matches(body, " d=\"([^\"]+)\"").Select(match => match.Groups[1].Value), drawn);
    }

    [Fact]
    public void A_pen_with_an_icon_of_its_own_shows_that_one()
    {
        var pen = new SignaturePen("Crayon") { Icon = builder => builder.AddMarkupContent(0, "<b>C</b>") };

        var cut = Render<BzSignature>(p => p.Add(x => x.Pen, pen));

        var icon = cut.Find("[data-slot=signature-pens] [data-slot=signature-pen-icon]");
        Assert.Equal("C", icon.QuerySelector("b")!.TextContent);
        Assert.Null(icon.QuerySelector("svg"));
    }

    [Theory]
    [InlineData(nameof(BzSignature.ShowModes), "[data-slot=signature-modes]")]
    [InlineData(nameof(BzSignature.ShowPens), "[data-slot=signature-pens]")]
    [InlineData(nameof(BzSignature.ShowThickness), "[data-slot=signature-thickness]")]
    [InlineData(nameof(BzSignature.ShowInks), "[data-slot=toggle-group-item][aria-label=Blue]")]
    [InlineData(nameof(BzSignature.ShowCustomInk), "[data-slot=signature-custom-ink]")]
    [InlineData(nameof(BzSignature.ShowTooltips), "[data-bz-tooltip-anchor]")]
    [InlineData(nameof(BzSignature.ShowUndo), "[aria-label=Undo]")]
    [InlineData(nameof(BzSignature.ShowUndo), "[aria-label=Redo]")]
    [InlineData(nameof(BzSignature.ShowClear), "[aria-label=Clear]")]
    [InlineData(nameof(BzSignature.ShowGuide), "[data-slot=signature-guide]")]
    [InlineData(nameof(BzSignature.ShowPlaceholder), "[data-slot=signature-placeholder]")]
    public void Each_show_parameter_takes_its_own_part_away(string parameter, string selector)
    {
        Assert.NotEmpty(Render<BzSignature>().FindAll(selector));

        var cut = Render<BzSignature>(builder =>
        {
            builder.OpenComponent<BzSignature>(0);
            builder.AddComponentParameter(1, parameter, false);
            builder.CloseComponent();
        });

        Assert.Empty(cut.FindAll(selector));
        Assert.True(Has(cut, "signature-pad"));
    }

    [Fact]
    public void With_everything_off_only_the_surface_is_left()
    {
        var cut = Render<BzSignature>(p => p
            .Add(x => x.Modes, [SignatureMode.Draw])
            .Add(x => x.ShowPens, false).Add(x => x.ShowThickness, false)
            .Add(x => x.ShowInks, false).Add(x => x.ShowCustomInk, false)
            .Add(x => x.ShowUndo, false).Add(x => x.ShowClear, false));

        Assert.False(Has(cut, "signature-header"));
        Assert.False(Has(cut, "signature-footer"));
        Assert.Empty(cut.FindAll("button"));
    }

    [Fact]
    public async Task Undo_redo_and_clear_walk_the_history()
    {
        var cut = Render<BzSignature>();
        await DrawAsync(cut);
        await DrawAsync(cut);
        Assert.Equal(2, Lines(cut));

        Button(cut, "Undo").Click();
        Assert.Equal(1, Lines(cut));
        Button(cut, "Redo").Click();
        Assert.Equal(2, Lines(cut));

        Button(cut, "Clear").Click();
        Assert.Equal(0, Lines(cut));
        // A clear is a step like any other.
        Button(cut, "Undo").Click();
        Assert.Equal(2, Lines(cut));

        // A new line after an undo is a new history: there is nothing to redo.
        await DrawAsync(cut);
        Assert.True(Button(cut, "Redo").HasAttribute("disabled"));
    }

    [Fact]
    public async Task The_keys_undo_without_the_buttons()
    {
        var cut = Render<BzSignature>(p => p.Add(x => x.ShowUndo, false));
        await DrawAsync(cut);
        var root = cut.Find("[data-slot=signature]");

        root.KeyDown(new KeyboardEventArgs { Key = "z", CtrlKey = true });
        Assert.Equal(0, Lines(cut));
        root.KeyDown(new KeyboardEventArgs { Key = "Z", MetaKey = true, ShiftKey = true });
        Assert.Equal(1, Lines(cut));
    }

    [Fact]
    public async Task Each_way_of_signing_keeps_what_was_made_with_it()
    {
        SignatureValue? value = null;
        var cut = Bound(v => value = v);
        await DrawAsync(cut);

        Button(cut, "Type").Click();
        Assert.Null(value);
        cut.Find("[data-slot=signature-text]").Input("Ann Lee");
        Assert.Equal((SignatureMode.Type, "Ann Lee"), (value!.Mode, value.Text));

        Button(cut, "Draw").Click();
        Assert.Equal(1, Lines(cut));
        Button(cut, "Type").Click();
        Assert.Equal("Ann Lee", cut.Find("svg text").TextContent);
    }

    [Fact]
    public void An_emptied_name_is_no_signature()
    {
        var values = new List<SignatureValue?>();
        var cut = Bound(values.Add, SignatureMode.Type);

        cut.Find("[data-slot=signature-text]").Input("Ann");
        cut.Find("[data-slot=signature-text]").Input("  ");

        Assert.Null(values[^1]);
    }

    [Fact]
    public void An_ink_recolors_a_typed_name_at_once()
    {
        SignatureValue? value = null;
        var cut = Bound(v => value = v, SignatureMode.Type);
        cut.Find("[data-slot=signature-text]").Input("Ann");

        Button(cut, "Blue").Click();

        Assert.Equal(SignatureInk.Blue.Color, value!.Color);
    }

    [Fact]
    public async Task An_ink_leaves_the_lines_that_are_drawn_alone()
    {
        var inks = new List<string>();
        var cut = Render<BzSignature>(p => p.Add(x => x.InkChanged, (string c) => inks.Add(c)));
        await DrawAsync(cut);

        cut.Find("[data-slot=signature-custom-ink]").Click();
        var picker = cut.FindComponent<BzColorPicker>();
        Assert.Equal("#18181b", picker.Instance.Value);
        await picker.InvokeAsync(() => picker.Instance.ValueChanged.InvokeAsync("#123456"));
        await picker.InvokeAsync(() => picker.Instance.ValueChanged.InvokeAsync("#0f766e"));

        // Mid-drag the button shows the color and the signature is left alone, or the picker lags.
        Assert.Contains("#0f766e", cut.Find("[data-slot=signature-custom-ink] span").GetAttribute("style"));
        Assert.Empty(inks);
        Assert.Equal("#18181b", cut.Find("svg[data-drawable]").GetAttribute("data-color"));

        await picker.InvokeAsync(() => picker.Instance.OnValueCommit.InvokeAsync("#0f766e"));

        Assert.Equal(["#0f766e"], inks);
        Assert.Equal("#0f766e", cut.Find("svg[data-drawable]").GetAttribute("data-color"));
        Assert.Equal("#18181b", cut.Find("[data-bz-signature-ink] path").GetAttribute("data-color"));
    }

    [Fact]
    public void The_ink_in_use_is_pressed_and_not_overruled_by_its_tooltip()
    {
        var cut = Render<BzSignature>(p => p.Add(x => x.Ink, SignatureInk.Blue.Color));

        // Both the toggle and the tooltip have a data-state; the swatch's ring goes by the toggle's.
        Assert.Equal("on", Button(cut, "Blue").GetAttribute("data-state"));
        Assert.Equal("off", Button(cut, "Black").GetAttribute("data-state"));
        Assert.True(Button(cut, "Blue").HasAttribute("data-bz-tooltip-anchor"));
        Assert.Empty(cut.FindAll("[title]"));
    }

    [Fact]
    public void Your_own_lists_replace_the_built_in_ones()
    {
        var pen = new SignaturePen("Quill") { Thin = 0.2, Thick = 2, Smoothing = 0.8 };
        var cut = Render<BzSignature>(p => p
            .Add(x => x.Inks, [new SignatureInk("Sepia", "#704214"), new SignatureInk("Violet", "oklch(0.5 0.2 300)")])
            .Add(x => x.Pens, [pen])
            .Add(x => x.Thicknesses, [new SignatureThickness("Hair", 1), new SignatureThickness("Bold", 8)]));

        var pad = cut.Find("svg[data-drawable]");
        Assert.Equal("#704214", pad.GetAttribute("data-color"));
        Assert.StartsWith("0.2 2 0.8", pad.GetAttribute("data-pen"));
        Assert.Equal("1", pad.GetAttribute("data-thickness"));
        Assert.Equal(["Sepia", "Violet"], cut.FindAll("[data-slot=signature-inks] [data-slot=toggle-group-item]").Select(b => b.GetAttribute("aria-label")));
        // One pen is no choice.
        Assert.False(Has(cut, "signature-pens"));
    }

    [Fact]
    public void A_font_of_your_own_carries_its_file()
    {
        var font = new SignatureFont("Caveat", "'Caveat', cursive") { Weight = "700", Source = "/fonts/caveat.woff2" };
        var cut = Render<BzSignature>(p => p.Add(x => x.Modes, [SignatureMode.Type]).Add(x => x.Fonts, [font, SignatureFont.Script]));

        cut.Find("[data-slot=signature-text]").Input("Ann");

        var text = cut.Find("svg text");
        Assert.Equal("'Caveat', cursive", text.GetAttribute("font-family"));
        Assert.Equal("700", text.GetAttribute("font-weight"));
        Assert.Equal("/fonts/caveat.woff2", text.GetAttribute("data-font-source"));
        Assert.True(Has(cut, "signature-fonts"));
    }

    [Fact]
    public void A_layout_of_your_own_shows_the_parts_you_place_and_no_others()
    {
        var cut = Render<BzSignature>(p => p.AddChildContent<BzSignaturePad>().AddChildContent<BzSignatureClear>());

        Assert.True(Has(cut, "signature-pad"));
        Assert.Single(cut.FindAll("button"));
        Assert.False(Has(cut, "signature-inks"));
    }

    [Fact]
    public async Task A_value_from_the_page_replaces_the_history()
    {
        var cut = Render<BzSignature>(p => p.Add(x => x.Value, Drawn(1)).Add(x => x.ValueChanged, (SignatureValue? _) => { }));
        Assert.Equal(1, Lines(cut));
        await DrawAsync(cut);

        cut.Render(p => p.Add(x => x.Value, Drawn(3)));

        Assert.Equal(3, Lines(cut));
        Assert.True(Button(cut, "Undo").HasAttribute("disabled"));
    }

    [Fact]
    public void A_stored_signature_opens_in_the_way_it_was_made()
    {
        var cut = Render<BzSignature>(p => p.Add(x => x.DefaultValue,
            new SignatureValue { Mode = SignatureMode.Type, Text = "Ann", FontFamily = "cursive", FontSize = 40 }));

        Assert.Equal("Ann", cut.Find("[data-slot=signature-text]").GetAttribute("value"));
    }

    [Fact]
    public async Task Read_only_shows_the_signature_and_takes_none()
    {
        var cut = Render<BzSignature>(p => p.Add(x => x.DefaultValue, Drawn(2)).Add(x => x.ReadOnly, true));

        Assert.Equal(2, Lines(cut));
        Assert.Empty(cut.FindAll("button"));
        Assert.Empty(cut.FindAll("svg[data-drawable]"));
        await DrawAsync(cut);
        Assert.Equal(2, Lines(cut));
    }

    [Fact]
    public void Disabled_locks_every_control()
    {
        var cut = Render<BzSignature>(p => p.Add(x => x.Disabled, true));

        Assert.Empty(cut.FindAll("svg[data-drawable]"));
        Assert.All(cut.FindAll("button"), control => Assert.True(control.HasAttribute("disabled"), control.OuterHtml));
    }

    [Fact]
    public async Task A_form_post_carries_the_svg()
    {
        var cut = Render<BzSignature>(p => p.Add(x => x.Name, "signature"));
        await DrawAsync(cut, "M1 2L3 4Z");

        Assert.Contains("M1 2L3 4Z", cut.Find("input[name=signature]").GetAttribute("value"));
    }

    [Fact]
    public void Dark_ink_is_lifted_on_a_dark_page_unless_that_is_off()
    {
        Assert.Contains("dark:", Render<BzSignature>().Find("svg[data-drawable]").GetAttribute("data-ink-class"));
        Assert.DoesNotContain("dark:", Render<BzSignature>(p => p.Add(x => x.AdaptInk, false)).Find("svg[data-drawable]").GetAttribute("data-ink-class"));
    }

    [Fact]
    public void The_labels_reword_the_whole_control()
    {
        var cut = Render<BzSignature>(p => p.Add(x => x.Labels, new SignatureLabels { Draw = "Zeichnen", Clear = "Leeren", DrawPlaceholder = "Hier unterschreiben" }));

        Assert.NotNull(Button(cut, "Zeichnen"));
        Assert.NotNull(Button(cut, "Leeren"));
        Assert.Equal("Hier unterschreiben", cut.Find("[data-slot=signature-placeholder]").TextContent);
    }

    [Fact]
    public void A_part_outside_a_signature_says_so() =>
        Assert.Throws<InvalidOperationException>(() => Render<BzSignaturePad>());
}
