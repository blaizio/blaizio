using Microsoft.AspNetCore.Components;

namespace Blaizio;

/// <summary>
/// How a pen turns movement into a line. The widths are shares of the chosen thickness, so one pen
/// works at every thickness. Make your own, or start from a built-in one:
/// <c>SignaturePen.Brush with { Name = "Pinsel" }</c>.
/// </summary>
/// <param name="Name">The name shown in the list of pens.</param>
public sealed record SignaturePen(string Name)
{
    /// <summary>The line's width in a fast stroke, or under light pressure, as a share of the thickness.</summary>
    public double Thin { get; init; } = 0.5;

    /// <summary>The line's width in a slow stroke, or under full pressure, as a share of the thickness.</summary>
    public double Thick { get; init; } = 1.4;

    /// <summary>How much the hand's shake is evened out, 0 (none) to 1. Defaults to <c>0.5</c>.</summary>
    public double Smoothing { get; init; } = 0.5;

    /// <summary>How opaque the ink is, 0 to 1. Defaults to <c>1</c>.</summary>
    public double Opacity { get; init; } = 1;

    /// <summary>Whether a stroke thins out at both ends. Off, its ends are round. Defaults to <see langword="true"/>.</summary>
    public bool Taper { get; init; } = true;

    /// <summary>
    /// What stands before the name in the list of pens, usually an icon:
    /// <c>Icon = @&lt;BzIcon Icon="Tabler.Outline.Pencil" /&gt;</c>. Left out, the list picks an icon
    /// that fits the line this pen draws.
    /// </summary>
    public RenderFragment? Icon { get; init; }

    /// <summary>A nib that follows the speed of the hand. The default pen.</summary>
    public static SignaturePen Fountain { get; } = new("Fountain pen");

    /// <summary>An even, slightly thinner line.</summary>
    public static SignaturePen Ballpoint { get; } = new("Ballpoint") { Thin = 0.65, Thick = 0.8, Taper = false };

    /// <summary>A broad, even line.</summary>
    public static SignaturePen Marker { get; } = new("Marker") { Thin = 1.9, Thick = 2.1, Taper = false, Opacity = 0.9 };

    /// <summary>A brush: hairlines when it is quick, broad when it is slow.</summary>
    public static SignaturePen Brush { get; } = new("Brush") { Thin = 0.35, Thick = 2.8, Smoothing = 0.6 };

    /// <summary>The built-in pens.</summary>
    public static IReadOnlyList<SignaturePen> All { get; } = [Fountain, Ballpoint, Marker, Brush];
}
