namespace Krilla;

/// <summary>
/// A parsed SVG document, drawable into any rectangle.
/// </summary>
/// <remarks>
/// <para>
/// Parsing is the expensive half and drawing is cheap, so one instance should be shared
/// everywhere the same graphic appears — a logo repeated on every page is parsed once.
/// </para>
/// <para>
/// An <c>&lt;image&gt;</c> inside the SVG is honoured only when its <c>href</c> is a
/// <c>data:</c> URI. One naming a file or a URL resolves to nothing, deliberately: an SVG is
/// content, frequently from somewhere untrusted, and usvg's stock behaviour is to read the path
/// off disk relative to the working directory and embed what it finds. A data URI's bytes are
/// already in the document, so admitting them grants nothing.
/// </para>
/// </remarks>
public sealed class PdfSvg :
    IDisposable
{
    IntPtr handle;
    readonly bool small;

    PdfSvg(IntPtr handle, bool small, float width, float height)
    {
        this.handle = handle;
        this.small = small;
        Width = width;
        Height = height;
    }

    internal IntPtr Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(handle == IntPtr.Zero, this);
            return handle;
        }
    }

    /// <summary>
    /// Intrinsic width, in CSS pixels. Always positive.
    /// </summary>
    /// <remarks>
    /// The resolved size rather than the raw <c>width</c> attribute: a document giving only a
    /// <c>viewBox</c> reports the viewBox's extent, and one giving neither reports usvg's
    /// 100x100 default. Positive in every case, so <see cref="Width"/> over <see cref="Height"/>
    /// is always a usable aspect ratio.
    /// </remarks>
    public float Width { get; }

    /// <summary>
    /// Intrinsic height, in CSS pixels. Always positive.
    /// </summary>
    public float Height { get; }

    /// <summary>
    /// Parses an SVG document, plain or gzip-compressed.
    /// </summary>
    /// <param name="data">The bytes. Copied, so the buffer need not be retained.</param>
    /// <param name="options">
    /// The fonts text inside the SVG resolves against, or null for none — correct unless the
    /// document carries <c>&lt;text&gt;</c>.
    /// </param>
    /// <exception cref="KrillaException">The data is not a parseable SVG document.</exception>
    public static PdfSvg Load(ReadOnlySpan<byte> data, SvgOptions? options = null)
    {
        KrillaNative.EnsureLoaded();
        EnsureSupported();

        if (IsSmall(data))
        {
            return Parse(data, small: true, options);
        }

        var copy = data.ToArray();

        return DeepStack.Run(() => Parse(copy, small: false, options));
    }

    static PdfSvg Parse(ReadOnlySpan<byte> data, bool small, SvgOptions? options)
    {
        Status.Check(
            KrillaNative.krilla_svg_new(
                data,
                (nuint) data.Length,
                options?.Handle ?? IntPtr.Zero,
                out var handle),
            "Parsing an SVG");

        Status.Check(
            KrillaNative.krilla_svg_size(handle, out var width, out var height),
            "Reading SVG size");

        return new(handle, small, width, height);
    }

    /// <summary>
    /// Whether an SVG is too short to be deep.
    /// </summary>
    /// <remarks>
    /// usvg goes down a call or more for every level, at 3 KB each, and takes 1,024 of them. It does so
    /// again to draw one and to free one. The levels are not counted, there being more than one way to
    /// hide them, such as an entity or an SVG inside the SVG. A level takes at least the seven bytes
    /// of <c>&lt;g&gt;&lt;/g&gt;</c> wherever it is, though, and nothing can be inside itself, so there
    /// can only be so many in a short one. A compressed one says nothing by its length.
    /// </remarks>
    static bool IsSmall(ReadOnlySpan<byte> data) =>
        data.Length < 512 &&
        !data.StartsWith((ReadOnlySpan<byte>) [0x1f, 0x8b]);

    /// <summary>
    /// Does something with it, on a stack with room for as many levels as it may have.
    /// </summary>
    /// <remarks>
    /// A failure has to be read by <paramref name="use"/>, the native library keeping the last one of
    /// each thread.
    /// </remarks>
    internal void Use(Action<IntPtr> use)
    {
        var svg = Handle;

        if (small)
        {
            use(svg);
            return;
        }

        DeepStack.Run(() => use(svg));
    }

    /// <summary>
    /// Parses an SVG document from a file.
    /// </summary>
    public static PdfSvg LoadFile(string path, SvgOptions? options = null) =>
        Load(File.ReadAllBytes(path), options);

    /// <summary>
    /// Whether the loaded native library was built with SVG support.
    /// </summary>
    /// <remarks>
    /// True for every published package. False only against a native built by hand with
    /// <c>--no-default-features</c>, which is the case this exists to name.
    /// </remarks>
    public static bool IsSupported
    {
        get
        {
            KrillaNative.EnsureLoaded();
            return KrillaNative.SvgSupported;
        }
    }

    internal static void EnsureSupported()
    {
        if (!KrillaNative.SvgSupported)
        {
            throw new KrillaException(
                "The native krilla library was built without SVG support. Rebuild it with the 'svg' cargo feature, which is on by default and off only for a hand-built native.");
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (handle == IntPtr.Zero)
        {
            return;
        }

        Use(_ => KrillaNative.krilla_svg_free(_));
        handle = IntPtr.Zero;
    }
}
