namespace Blaizio;

/// <summary>One drawn line of a signature, as the outline the pen left.</summary>
public sealed record SignatureStroke
{
    /// <summary>The outline: SVG path data, in the units of the pad.</summary>
    public string Path { get; init; } = "";

    /// <summary>The ink, any CSS color.</summary>
    public string Color { get; init; } = "#18181b";

    /// <summary>How opaque the ink is, 0 to 1.</summary>
    public double Opacity { get; init; } = 1;
}
