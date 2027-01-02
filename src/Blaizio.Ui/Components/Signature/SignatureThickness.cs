namespace Blaizio.Ui;

/// <summary>A pen thickness a <see cref="BzSignature"/> offers.</summary>
/// <param name="Name">The name shown in the list.</param>
/// <param name="Width">The width in the units of the pad, which is 600 wide unless you change it.</param>
public sealed record SignatureThickness(string Name, double Width)
{
    /// <summary>2 units.</summary>
    public static SignatureThickness Thin { get; } = new("Thin", 2);

    /// <summary>3 units.</summary>
    public static SignatureThickness Medium { get; } = new("Medium", 3);

    /// <summary>4.5 units.</summary>
    public static SignatureThickness Thick { get; } = new("Thick", 4.5);

    /// <summary>6.5 units.</summary>
    public static SignatureThickness ExtraThick { get; } = new("Extra thick", 6.5);

    /// <summary>The built-in thicknesses.</summary>
    public static IReadOnlyList<SignatureThickness> All { get; } = [Thin, Medium, Thick, ExtraThick];
}
