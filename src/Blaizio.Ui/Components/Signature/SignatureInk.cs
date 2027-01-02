namespace Blaizio.Ui;

/// <summary>An ink a <see cref="BzSignature"/> offers.</summary>
/// <param name="Name">The name a screen reader says.</param>
/// <param name="Color">Any CSS color. This is the color that is stored; on a dark page the pad shows it lighter.</param>
public sealed record SignatureInk(string Name, string Color)
{
    /// <summary>Near black.</summary>
    public static SignatureInk Black { get; } = new("Black", "#18181b");

    /// <summary>Pen blue.</summary>
    public static SignatureInk Blue { get; } = new("Blue", "#1d4ed8");

    /// <summary>Red.</summary>
    public static SignatureInk Red { get; } = new("Red", "#b91c1c");

    /// <summary>The built-in inks.</summary>
    public static IReadOnlyList<SignatureInk> All { get; } = [Black, Blue, Red];
}
