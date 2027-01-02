namespace Blaizio;

/// <summary>
/// A handwriting font for a typed signature. The built-in ones name fonts that come with the
/// operating system, so they load nothing and look a little different from one to the next. Give
/// <see cref="Source"/> for a font file of your own: the pad then loads it, and an SVG of the
/// signature carries it along.
/// </summary>
/// <param name="Name">The name shown in the list of fonts.</param>
/// <param name="Family">The CSS <c>font-family</c>, fallbacks included: <c>"'Caveat', cursive"</c>.</param>
public sealed record SignatureFont(string Name, string Family)
{
    /// <summary>The CSS <c>font-weight</c>. Defaults to <c>400</c>.</summary>
    public string Weight { get; init; } = "400";

    /// <summary>
    /// The address of a font file (woff2, woff, ttf) for the first family in <see cref="Family"/>.
    /// Leave it out for a font the page already loads, or one the operating system has.
    /// </summary>
    public string? Source { get; init; }

    /// <summary>A joined-up script.</summary>
    public static SignatureFont Script { get; } =
        new("Script", "'Snell Roundhand', 'Segoe Script', 'Dancing Script', 'URW Chancery L', cursive");

    /// <summary>Loose handwriting.</summary>
    public static SignatureFont Handwriting { get; } =
        new("Handwriting", "'Bradley Hand', 'Ink Free', 'Segoe Print', 'Caveat', 'Comic Neue', cursive");

    /// <summary>A slanted brush script.</summary>
    public static SignatureFont Brush { get; } =
        new("Brush", "'Brush Script MT', 'Brush Script Std', 'Lucida Handwriting', 'Apple Chancery', cursive");

    /// <summary>The built-in fonts.</summary>
    public static IReadOnlyList<SignatureFont> All { get; } = [Script, Handwriting, Brush];
}
