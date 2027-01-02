namespace Blaizio;

/// <summary>State a <see cref="BaseImageCompare"/> cascades to its items and its handle.</summary>
/// <param name="Value">How much of the first image shows, 0 to 100.</param>
/// <param name="Orientation">The axis the divider moves along.</param>
/// <param name="Disabled">Whether the divider is locked.</param>
public sealed record ImageCompareContext(double Value, Orientation Orientation, bool Disabled);
