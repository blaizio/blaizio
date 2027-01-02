namespace Blaizio;

/// <summary>The file a signature is saved as.</summary>
public enum SignatureImageFormat
{
    /// <summary>PNG, with a transparent background unless one is set.</summary>
    Png,

    /// <summary>JPEG. It has no transparency: the background is white unless one is set.</summary>
    Jpeg,

    /// <summary>WebP. A browser that cannot write it produces a PNG.</summary>
    Webp,

    /// <summary>SVG, sharp at any size.</summary>
    Svg,
}

/// <summary>How <c>ToImageAsync</c> and <c>DownloadAsync</c> make the picture of a signature.</summary>
public sealed record SignatureImageOptions
{
    /// <summary>The file format. Defaults to <see cref="SignatureImageFormat.Png"/>.</summary>
    public SignatureImageFormat Format { get; init; } = SignatureImageFormat.Png;

    /// <summary>Pixels per unit of the pad's width and height. Defaults to <c>3</c>, enough for print. SVG ignores it.</summary>
    public double Scale { get; init; } = 3;

    /// <summary>Cut the empty space around the ink away. Defaults to <see langword="true"/>.</summary>
    public bool Trim { get; init; } = true;

    /// <summary>Any CSS color to fill the background with. Unset, it stays transparent.</summary>
    public string? Background { get; init; }

    /// <summary>The MIME type of <see cref="Format"/>.</summary>
    public string ContentType => Format switch
    {
        SignatureImageFormat.Jpeg => "image/jpeg",
        SignatureImageFormat.Webp => "image/webp",
        SignatureImageFormat.Svg => "image/svg+xml",
        _ => "image/png",
    };
}
