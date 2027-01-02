using System.Text.Json;
using System.Xml.Linq;
using Bunit;
using Xunit;

namespace Blaizio.Base.Tests;

/// <summary>
/// The signature value (JSON, SVG) and the C# side of the pad: strokes put together from their
/// parts, the shapes it renders, and what it refuses. Drawing itself is ts/signature.ts, tested in a browser.
/// </summary>
public class SignaturePadTests : BunitContext
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    public SignaturePadTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    private static SignatureValue Drawn(params SignatureStroke[] strokes) => new() { Mode = SignatureMode.Draw, Strokes = strokes };

    private static SignatureValue Typed(string text) => new()
    {
        Mode = SignatureMode.Type, Text = text, FontFamily = "\"Segoe Script\", cursive", FontSize = 42.5, Color = "#1d4ed8",
    };

    [Fact]
    public async Task A_stroke_is_put_together_from_its_parts()
    {
        SignatureStroke? stroke = null;
        var cut = Render<BaseSignaturePad>(p => p.Add(x => x.Drawable, true).Add(x => x.OnStroke, (SignatureStroke s) => stroke = s));

        await cut.InvokeAsync(() =>
        {
            cut.Instance.OnStrokePart(1, "M0 0");
            cut.Instance.OnStrokePart(2, "M9 9");
            cut.Instance.OnStrokePart(1, "L5 5Z");
            return cut.Instance.OnStrokeEnd(1, "#b91c1c", 3);
        });

        Assert.Equal(new SignatureStroke { Path = "M0 0L5 5Z", Color = "#b91c1c", Opacity = 1 }, stroke);
    }

    [Fact]
    public async Task A_pad_that_is_not_drawable_takes_no_stroke()
    {
        var strokes = 0;
        var cut = Render<BaseSignaturePad>(p => p.Add(x => x.OnStroke, (SignatureStroke _) => strokes++));

        await cut.InvokeAsync(() =>
        {
            cut.Instance.OnStrokePart(1, "M0 0");
            return cut.Instance.OnStrokeEnd(1, "red", 1);
        });

        Assert.Equal(0, strokes);
        Assert.False(cut.Find("svg").HasAttribute("data-drawable"));
    }

    [Fact]
    public async Task One_stroke_cannot_grow_without_end()
    {
        SignatureStroke? stroke = null;
        var cut = Render<BaseSignaturePad>(p => p.Add(x => x.Drawable, true).Add(x => x.OnStroke, (SignatureStroke s) => stroke = s));

        await cut.InvokeAsync(() =>
        {
            for (var i = 0; i < 100; i++) cut.Instance.OnStrokePart(1, new string('1', 12_000));
            return cut.Instance.OnStrokeEnd(1, "red", 1);
        });

        Assert.InRange(stroke!.Path.Length, 1, 400_000);
    }

    [Fact]
    public void The_pen_reaches_the_script_in_the_invariant_culture()
    {
        var before = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new("de-DE");
            var cut = Render<BaseSignaturePad>(p => p.Add(x => x.Drawable, true).Add(x => x.Thickness, 2.5));

            var svg = cut.Find("svg");
            Assert.Equal("2.5", svg.GetAttribute("data-thickness"));
            Assert.DoesNotContain(',', svg.GetAttribute("data-pen")!);
            Assert.Equal(5, svg.GetAttribute("data-pen")!.Split(' ').Length);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void A_stored_signature_keeps_its_own_proportions()
    {
        var cut = Render<BaseSignaturePad>(p => p.Add(x => x.Value, Drawn(new SignatureStroke { Path = "M0 0" }) with { Width = 300, Height = 90.5 }));

        Assert.Equal("0 0 300 90.5", cut.Find("svg").GetAttribute("viewBox"));
        Assert.Equal("M0 0", cut.Find("path").GetAttribute("d"));
    }

    [Fact]
    public void A_color_from_a_stored_signature_adds_no_other_style()
    {
        var cut = Render<BaseSignaturePad>(p => p.Add(x => x.Value,
            Drawn(new SignatureStroke { Path = "M0 0", Color = "red;position:fixed" }, new SignatureStroke { Path = "M1 1", Color = "oklch(0.5 0.1 20)" })));

        var styles = cut.FindAll("path").Select(path => path.GetAttribute("style"));
        Assert.Equal(["--bz-signature-ink:currentcolor", "--bz-signature-ink:oklch(0.5 0.1 20)"], styles);
    }

    [Fact]
    public void The_value_survives_json()
    {
        var value = Drawn(new SignatureStroke { Path = "M0 0L1.5 2Z", Color = "#1d4ed8", Opacity = 0.7 }) with { Width = 500 };

        var json = JsonSerializer.Serialize(value);
        var back = JsonSerializer.Deserialize<SignatureValue>(json)!;

        Assert.Equal((value.Mode, value.Width, value.Height), (back.Mode, back.Width, back.Height));
        Assert.Equal(value.Strokes, back.Strokes);
        Assert.DoesNotContain("Baseline", json);
    }

    [Fact]
    public void Svg_of_a_drawing_has_a_path_per_stroke()
    {
        var svg = XDocument.Parse(Drawn(new SignatureStroke { Path = "M0 0" }, new SignatureStroke { Path = "M1 1", Color = "#b91c1c", Opacity = 0.5 }).ToSvg());

        Assert.Equal("0 0 600 240", svg.Root!.Attribute("viewBox")!.Value);
        var paths = svg.Root.Elements(Svg + "path").ToList();
        Assert.Null(paths[0].Attribute("fill-opacity"));
        Assert.Equal(("#b91c1c", "0.5"), (paths[1].Attribute("fill")!.Value, paths[1].Attribute("fill-opacity")!.Value));
    }

    [Fact]
    public void Svg_of_a_typed_name_is_escaped_and_stands_on_the_line()
    {
        var svg = XDocument.Parse(Typed("<Ann> & \"Bo\"").ToSvg());

        var text = svg.Root!.Element(Svg + "text")!;
        Assert.Equal("<Ann> & \"Bo\"", text.Value);
        Assert.Equal("\"Segoe Script\", cursive", text.Attribute("font-family")!.Value);
        Assert.Equal(("42.5", "172.8"), (text.Attribute("font-size")!.Value, text.Attribute("y")!.Value));
    }

    [Fact]
    public void Svg_of_a_picture_holds_the_picture()
    {
        var svg = XDocument.Parse(new SignatureValue { Mode = SignatureMode.Upload, Image = "data:image/png;base64,AAAA" }.ToSvg());

        Assert.Equal("data:image/png;base64,AAAA", svg.Root!.Element(Svg + "image")!.Attribute("href")!.Value);
    }

    [Fact]
    public async Task Without_a_signature_there_is_no_picture()
    {
        var cut = Render<BaseSignaturePad>();

        Assert.Empty(await cut.InvokeAsync(() => cut.Instance.ToImageAsync()));
    }

    [Theory]
    [InlineData(SignatureImageFormat.Png, "image/png")]
    [InlineData(SignatureImageFormat.Jpeg, "image/jpeg")]
    [InlineData(SignatureImageFormat.Webp, "image/webp")]
    [InlineData(SignatureImageFormat.Svg, "image/svg+xml")]
    public void Each_format_has_its_content_type(SignatureImageFormat format, string expected) =>
        Assert.Equal(expected, new SignatureImageOptions { Format = format }.ContentType);
}
