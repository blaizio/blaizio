namespace Blaizio.Ui;

/// <summary>
/// Every text a <see cref="BzSignature"/> shows or says to a screen reader. Give one to its
/// <c>Labels</c> to word them in the reader's language, and set only the ones you need:
/// <c>new SignatureLabels { Draw = "...", Type = "..." }</c>. The names of pens, inks, fonts and
/// thicknesses are on those lists themselves.
/// </summary>
public sealed record SignatureLabels
{
    internal static readonly SignatureLabels English = new();

    /// <summary>The name of the whole control. Defaults to "Signature".</summary>
    public string Signature { get; init; } = "Signature";

    /// <summary>The name of the ways to sign. Defaults to "How to sign".</summary>
    public string Modes { get; init; } = "How to sign";

    /// <summary>The drawing mode. Defaults to "Draw".</summary>
    public string Draw { get; init; } = "Draw";

    /// <summary>The typing mode. Defaults to "Type".</summary>
    public string Type { get; init; } = "Type";

    /// <summary>The picture mode. Defaults to "Upload".</summary>
    public string Upload { get; init; } = "Upload";

    /// <summary>What an empty drawing surface says. Defaults to "Sign here".</summary>
    public string DrawPlaceholder { get; init; } = "Sign here";

    /// <summary>What an empty name field says. Defaults to "Your full name".</summary>
    public string TypePlaceholder { get; init; } = "Your full name";

    /// <summary>The name of the text field. Defaults to "Name to sign with".</summary>
    public string TypeField { get; init; } = "Name to sign with";

    /// <summary>The prompt for a picture. Defaults to "Drop a picture of your signature, or choose a file".</summary>
    public string UploadPrompt { get; init; } = "Drop a picture of your signature, or choose a file";

    /// <summary>Said when the picture is over the limit. Defaults to "The picture is too large."</summary>
    public string UploadTooLarge { get; init; } = "The picture is too large.";

    /// <summary>Said when the file is no picture. Defaults to "Choose a PNG, JPEG or WebP picture."</summary>
    public string UploadUnsupported { get; init; } = "Choose a PNG, JPEG or WebP picture.";

    /// <summary>The surface while it is empty, for screen readers. Defaults to "Signature, empty".</summary>
    public string EmptyPad { get; init; } = "Signature, empty";

    /// <summary>The surface once it is signed, for screen readers. Defaults to "Signature, signed".</summary>
    public string SignedPad { get; init; } = "Signature, signed";

    /// <summary>The list of pens. Defaults to "Pen".</summary>
    public string Pen { get; init; } = "Pen";

    /// <summary>The list of thicknesses. Defaults to "Thickness".</summary>
    public string Thickness { get; init; } = "Thickness";

    /// <summary>The list of fonts. Defaults to "Font".</summary>
    public string Font { get; init; } = "Font";

    /// <summary>The row of inks. Defaults to "Ink".</summary>
    public string Ink { get; init; } = "Ink";

    /// <summary>The ink of the signer's own choice. Defaults to "Another color".</summary>
    public string CustomInk { get; init; } = "Another color";

    /// <summary>Defaults to "Undo".</summary>
    public string Undo { get; init; } = "Undo";

    /// <summary>Defaults to "Redo".</summary>
    public string Redo { get; init; } = "Redo";

    /// <summary>Defaults to "Clear".</summary>
    public string Clear { get; init; } = "Clear";

    /// <summary>Defaults to "Download".</summary>
    public string Download { get; init; } = "Download";
}
