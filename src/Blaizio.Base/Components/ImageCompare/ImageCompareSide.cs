namespace Blaizio;

/// <summary>Which of the two images a <see cref="BaseImageCompareItem"/> holds.</summary>
public enum ImageCompareSide
{
    /// <summary>The image at the start: the left one, the right one in a right-to-left layout, or the top one.</summary>
    Before,

    /// <summary>The image at the end, on the other side of the divider.</summary>
    After,
}
