using System.Globalization;
using System.Security;
using System.Text;
using System.Text.Json.Serialization;

namespace Blaizio;

/// <summary>
/// A signature: the strokes that were drawn, the name that was typed, or the picture that was
/// chosen. Plain data that serializes to JSON, so it can be stored and shown again, and turned into
/// an SVG without a browser. No signature at all is <see langword="null"/>, never an empty value.
/// </summary>
public sealed record SignatureValue
{
    /// <summary>How it was made.</summary>
    public SignatureMode Mode { get; init; }

    /// <summary>The width of the pad it was made on. Every measure in the value is in these units.</summary>
    public double Width { get; init; } = 600;

    /// <summary>The height of the pad it was made on.</summary>
    public double Height { get; init; } = 240;

    /// <summary>The drawn lines, in the order they were drawn.</summary>
    public IReadOnlyList<SignatureStroke> Strokes { get; init; } = [];

    /// <summary>The typed name.</summary>
    public string? Text { get; init; }

    /// <summary>The CSS <c>font-family</c> of <see cref="Text"/>.</summary>
    public string? FontFamily { get; init; }

    /// <summary>The CSS <c>font-weight</c> of <see cref="Text"/>.</summary>
    public string? FontWeight { get; init; }

    /// <summary>The size <see cref="Text"/> fits the pad at.</summary>
    public double FontSize { get; init; }

    /// <summary>The ink of <see cref="Text"/>, any CSS color.</summary>
    public string? Color { get; init; }

    /// <summary>The chosen picture, as a <c>data:</c> URL.</summary>
    public string? Image { get; init; }

    /// <summary>Where the line to sign on lies, as a share of the height. A typed name stands on it.</summary>
    internal const double Baseline = 0.72;

    [JsonIgnore]
    internal double BaselineY => Height * Baseline;

    /// <summary>
    /// The signature as an SVG document, made without a browser. A typed signature names its font
    /// and does not contain it; <c>ToImageAsync</c> on the component makes a picture that looks the
    /// same everywhere.
    /// </summary>
    public string ToSvg()
    {
        var svg = new StringBuilder()
            .Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 ").Append(Number(Width)).Append(' ').Append(Number(Height))
            .Append("\" width=\"").Append(Number(Width)).Append("\" height=\"").Append(Number(Height)).Append("\">");

        switch (Mode)
        {
            case SignatureMode.Draw:
                foreach (var stroke in Strokes)
                {
                    svg.Append("<path d=\"").Append(Escape(stroke.Path)).Append("\" fill=\"").Append(Escape(stroke.Color)).Append('"');
                    if (stroke.Opacity < 1) svg.Append(" fill-opacity=\"").Append(Number(stroke.Opacity)).Append('"');
                    svg.Append("/>");
                }
                break;
            case SignatureMode.Type:
                svg.Append("<text x=\"").Append(Number(Width / 2)).Append("\" y=\"").Append(Number(BaselineY))
                    .Append("\" text-anchor=\"middle\" font-family=\"").Append(Escape(FontFamily))
                    .Append("\" font-weight=\"").Append(Escape(FontWeight ?? "400"))
                    .Append("\" font-size=\"").Append(Number(FontSize))
                    .Append("\" fill=\"").Append(Escape(Color)).Append("\">").Append(Escape(Text)).Append("</text>");
                break;
            case SignatureMode.Upload:
                svg.Append("<image width=\"").Append(Number(Width)).Append("\" height=\"").Append(Number(Height))
                    .Append("\" href=\"").Append(Escape(Image)).Append("\"/>");
                break;
        }

        return svg.Append("</svg>").ToString();
    }

    internal static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Escape(string? text) => SecurityElement.Escape(text) ?? "";
}
