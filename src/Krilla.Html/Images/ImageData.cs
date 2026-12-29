/// <summary>
/// An encoded image: its bytes, its format, and the intrinsic size read from its header.
/// </summary>
/// <remarks>
/// <para>
/// The size is parsed here rather than taken from <see cref="PdfImage"/>, which also reports it.
/// Layout needs the intrinsic size to resolve an <c>auto</c> width, and going through
/// <see cref="PdfImage"/> for it would drag the native library into layout — undoing the same
/// separation <see cref="FontFace"/> keeps for fonts, and taking the box comparison with it. Only
/// a header is read, so the cost is a few dozen bytes rather than a decode.
/// </para>
/// <para>
/// krilla does the real decoding, which <see cref="ImageStore"/> asks for once before layout. An
/// image cut short has a header like any other, and is otherwise found out only when the finished
/// PDF is written.
/// </para>
/// <para>
/// An SVG is carried here too, and the same rule applies to it: its intrinsic size is read out
/// of the root element's own attributes in managed code, not by parsing the document through
/// <see cref="PdfSvg"/>. How big it is and how it is fitted into a box are the browser's rules
/// rather than usvg's, so <see cref="SvgFor"/> gives the document the size of the box it is drawn
/// in before usvg reads it.
/// </para>
/// </remarks>
sealed class ImageData :
    IDisposable
{
    readonly byte[] data;
    readonly ImageFormat? format;
    readonly SvgRoot root;
    readonly float? naturalWidth;
    readonly float? naturalHeight;
    readonly Dictionary<(float Width, float Height), PdfSvg> sized = [];
    PdfImage? image;
    PdfSvg? svg;

    ImageData(byte[] data, ImageFormat format, int width, int height)
    {
        this.data = data;
        this.format = format;
        (naturalWidth, naturalHeight) = (width, height);
        (Width, Height) = (width, height);

        if (width > 0 &&
            height > 0)
        {
            Ratio = (float) width / height;
        }

        HasIntrinsicSize = true;
    }

    /// <remarks>
    /// Measured, one root element at a time, in <c>image/svg_sizes</c>. One attribute and a
    /// <c>viewBox</c> give the other. Without a <c>viewBox</c>, or with one that
    /// <c>preserveAspectRatio</c> says may be stretched, there is no ratio and CSS's 300 by 150
    /// stands in for whatever is missing. In that second case a lone attribute is ignored as well,
    /// which is Chromium's own answer, and an <c>&lt;svg&gt;</c> written into the document keeps the
    /// ratio whatever it says.
    /// </remarks>
    ImageData(byte[] data, SvgRoot root, bool inline)
    {
        this.data = data;
        this.root = root;
        IsInline = inline;
        (naturalWidth, naturalHeight) = (root.Width, root.Height);

        if (root is {Width: {} width, Height: {} height})
        {
            (Width, Height) = (width, height);

            if (width > 0 &&
                height > 0)
            {
                Ratio = width / height;
            }

            HasIntrinsicSize = true;
            return;
        }

        if (root.ViewBox is {} box &&
            (inline || !root.Stretches))
        {
            var ratio = box.Width / box.Height;

            Ratio = ratio;
            naturalWidth ??= naturalHeight * ratio;
            naturalHeight ??= naturalWidth / ratio;
            (Width, Height) = (naturalWidth ?? box.Width, naturalHeight ?? box.Height);
            HasIntrinsicSize = naturalWidth is not null;
            return;
        }

        if (root.ViewBox is not null)
        {
            (naturalWidth, naturalHeight) = (null, null);
        }

        (Width, Height) = (naturalWidth ?? 300, naturalHeight ?? 150);
        HasIntrinsicSize = true;
    }

    /// <summary>
    /// Whether <see cref="Width"/> and <see cref="Height"/> are an intrinsic SIZE, or only carry
    /// the aspect ratio.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Always true for a raster image, which cannot be anything but a fixed grid of pixels. False
    /// for an SVG declaring only a <c>viewBox</c>, whose root <c>width</c> and <c>height</c>
    /// default to <c>100%</c> — a share of a containing block rather than a size. Such an image
    /// still has a ratio, so <see cref="Ratio"/> means the same thing either way, and only the
    /// case where NEITHER dimension is declared in CSS has to tell them apart.
    /// </para>
    /// <para>
    /// Measured, because reading it the other way is entirely plausible and wrong: the
    /// <c>#viewbox</c> row of <c>image/svg</c> is 816 wide in Chrome — the full content width —
    /// not the 40 its viewBox names, and not the 300 of the default object size that CSS 2.1's
    /// rule for a replaced element with no intrinsic width would give. Inline and block-level
    /// alike, which is what says this is the percentage resolving rather than a block box's
    /// <c>width: auto</c> filling its container.
    /// </para>
    /// </remarks>
    public bool HasIntrinsicSize { get; }

    /// <summary>
    /// Whether this is an SVG rather than a raster image.
    /// </summary>
    /// <remarks>
    /// The only thing outside this class that has to know: the painter draws through
    /// <see cref="Krilla.Surface.DrawSvg"/> instead of <see cref="Krilla.Surface.DrawImage"/>.
    /// Everything else — <c>object-fit</c>, background tiling, replaced sizing — works off
    /// <see cref="Width"/>, <see cref="Height"/> and <see cref="Ratio"/>, which mean the same
    /// thing either way.
    /// </remarks>
    public bool IsVector => format is null;

    /// <summary>
    /// Whether this is an <c>&lt;svg&gt;</c> written into the document, whose <c>viewBox</c> alone
    /// decides how it fits into its box.
    /// </summary>
    public bool IsInline { get; }

    /// <summary>Intrinsic width in pixels.</summary>
    public float Width { get; }

    /// <summary>Intrinsic height in pixels.</summary>
    public float Height { get; }

    /// <summary>
    /// The intrinsic aspect ratio, or null when either dimension is zero or an SVG has none.
    /// </summary>
    /// <remarks>
    /// Null rather than a divide by zero, because a degenerate image must not take the whole
    /// layout down with it — an image is content, and content being wrong is better than a
    /// document failing to render.
    /// </remarks>
    public float? Ratio { get; }

    /// <summary>
    /// The size it takes where nothing gives it one and there is a box of
    /// <paramref name="width"/> by <paramref name="height"/> to go by: CSS Images 3 §5.3.
    /// </summary>
    /// <remarks>
    /// Its own size where it has both halves of one, the largest of its shape that fits where it has
    /// only a shape, and the box's own where it has neither. A raster image is always the first.
    /// </remarks>
    public (float Width, float Height) Within(float width, float height)
    {
        if (naturalWidth is {} wide &&
            naturalHeight is {} tall)
        {
            return (wide, tall);
        }

        if (Ratio is {} ratio)
        {
            var across = Math.Min(width, height * ratio);

            return (across, across / ratio);
        }

        return (naturalWidth ?? width, naturalHeight ?? height);
    }

    /// <summary>The krilla image, decoded on first use.</summary>
    /// <exception cref="InvalidOperationException">This is an SVG.</exception>
    public PdfImage Image =>
        image ??= PdfImage.Load(
            format ?? throw new InvalidOperationException("This is an SVG; use Svg."),
            data);

    /// <summary>
    /// Whether krilla can draw it, found out by drawing it into a document nobody sees.
    /// </summary>
    /// <remarks>
    /// Not a second decode. krilla keeps what it decoded with the image, so the document this is
    /// drawn into afterwards starts from there. A file with nothing wrong but its end missing is
    /// refused with the rest, except a JPEG, which goes into the PDF as it came.
    /// </remarks>
    public bool CanDraw()
    {
        try
        {
            using var document = new KrillaDocument();

            using (var page = document.StartPage(100, 100))
            {
                var bounds = Rectangle.FromSize(0, 0, 100, 100);

                if (IsVector)
                {
                    // One that says it is nothing wide may still be given a size by its box.
                    var width = Width > 0 ? Width : 100;
                    var height = Height > 0 ? Height : 100;

                    page.Surface.DrawSvg(SvgFor(width, height), bounds);
                }
                else
                {
                    page.Surface.DrawImage(Image, bounds);
                }
            }

            document.Finish();
            return true;
        }
        catch (KrillaException)
        {
            return false;
        }
    }

    /// <summary>
    /// The fonts text inside this SVG is shaped against, supplied by <see cref="ImageStore"/>.
    /// </summary>
    /// <remarks>
    /// Assigned rather than passed to <see cref="Read"/>, which is format-agnostic and reads a
    /// header without knowing what it will find. Null leaves an SVG's text unshaped and therefore
    /// undrawn, which is what happens when the native library has no SVG support at all — and in
    /// that case the SVG never gets parsed either.
    /// </remarks>
    public SvgOptions? SvgOptions { get; set; }

    /// <summary>
    /// The krilla SVG for a box of <paramref name="width"/> by <paramref name="height"/>, parsed on
    /// first use.
    /// </summary>
    /// <remarks>
    /// One parse does for every box of the document's own shape. Any other shape needs one of its
    /// own, krilla-svg being able only to stretch what usvg has already fitted.
    /// </remarks>
    /// <exception cref="InvalidOperationException">This is a raster image.</exception>
    public PdfSvg SvgFor(float width, float height)
    {
        if (!IsVector)
        {
            throw new InvalidOperationException("This is a raster image; use Image.");
        }

        if (Fills(width, height))
        {
            return svg ??= PdfSvg.Load(data, SvgOptions);
        }

        // An image with no `viewBox` is stretched along whichever side it has a size on, and only there.
        var key = root.ViewBox is null && !IsInline
            ? (Positive(root.Width) ?? width, Positive(root.Height) ?? height)
            : (width, height);

        if (!sized.TryGetValue(key, out var parsed))
        {
            parsed = PdfSvg.Load(SvgHeader.Resize(data, key.Item1, key.Item2), SvgOptions);
            sized[key] = parsed;
        }

        return parsed;

        static float? Positive(float? size)
        {
            if (size > 0)
            {
                return size;
            }

            return null;
        }
    }

    /// <summary>
    /// Whether stretching the document as it was written to a box gives what a browser draws there.
    /// </summary>
    bool Fills(float width, float height)
    {
        if (root is {Width: {} wide, Height: {} tall})
        {
            if (wide <= 0 ||
                tall <= 0)
            {
                return false;
            }

            // With no `viewBox` there is nothing to fit, so an image is stretched, and an `<svg>` in
            // the document is drawn at its own size however big its box is.
            if (root.ViewBox is null)
            {
                return !IsInline ||
                       (Close(width, wide) && Close(height, tall));
            }

            return root.Stretches ||
                   Close(width, height * wide / tall);
        }

        return root is {ViewBox: {} box, Width: null, Height: null, IsRelative: false} &&
               (root.Stretches || Close(width, height * box.Width / box.Height));

        static bool Close(float left, float right) =>
            Math.Abs(left - right) < 0.05f;
    }

    /// <summary>
    /// Reads <paramref name="data"/>, or returns null when it is not an image format krilla can
    /// decode.
    /// </summary>
    /// <param name="data">The encoded image.</param>
    /// <param name="inline">Whether it is an <c>&lt;svg&gt;</c> written into the document.</param>
    public static ImageData? Read(byte[] data, bool inline = false)
    {
        if (TryPng(data, out var width, out var height))
        {
            return new(data, ImageFormat.Png, width, height);
        }

        if (TryJpeg(data, out width, out height))
        {
            return new(data, ImageFormat.Jpeg, width, height);
        }

        if (TryGif(data, out width, out height))
        {
            return new(data, ImageFormat.Gif, width, height);
        }

        if (TryWebp(data, out width, out height))
        {
            return new(data, ImageFormat.Webp, width, height);
        }

        // Last, because it is the one format identified by its content rather than by a magic
        // number at a fixed offset, so its sniff is the only one that could plausibly match
        // something else.
        if (SvgHeader.Read(data) is {} root)
        {
            return new(data, root, inline);
        }

        return null;
    }

    /// <summary>
    /// PNG: an 8-byte signature, then an IHDR chunk whose first two fields are the dimensions.
    /// </summary>
    static bool TryPng(byte[] data, out int width, out int height)
    {
        width = height = 0;

        if (data.Length < 24 ||
            data[0] != 0x89 || data[1] != 'P' || data[2] != 'N' || data[3] != 'G')
        {
            return false;
        }

        width = (int) BigEndian32(data, 16);
        height = (int) BigEndian32(data, 20);
        return true;
    }

    /// <summary>
    /// JPEG: a marker chain that has to be walked, because the frame header carrying the
    /// dimensions sits after a variable number of other segments.
    /// </summary>
    static bool TryJpeg(byte[] data, out int width, out int height)
    {
        width = height = 0;

        if (data.Length < 4 || data[0] != 0xFF || data[1] != 0xD8)
        {
            return false;
        }

        var offset = 2;

        while (offset + 4 <= data.Length)
        {
            if (data[offset] != 0xFF)
            {
                return false;
            }

            var marker = data[offset + 1];

            // Padding between segments is legal and encoded as repeated 0xFF bytes.
            if (marker == 0xFF)
            {
                offset++;
                continue;
            }

            // Standalone markers carry no length field.
            if (marker is 0xD8 or 0x01 or >= 0xD0 and <= 0xD7)
            {
                offset += 2;
                continue;
            }

            var length = (data[offset + 2] << 8) | data[offset + 3];
            if (length < 2)
            {
                return false;
            }

            // Any Start Of Frame carries the dimensions. The excluded values in these ranges are
            // DHT, JPG and DAC, which are not frame headers despite sitting among them.
            var isStartOfFrame =
                marker is >= 0xC0 and <= 0xC3 or >= 0xC5 and <= 0xC7 or >= 0xC9 and <= 0xCB or >= 0xCD and <= 0xCF;

            if (isStartOfFrame)
            {
                if (offset + 9 > data.Length)
                {
                    return false;
                }

                height = (data[offset + 5] << 8) | data[offset + 6];
                width = (data[offset + 7] << 8) | data[offset + 8];
                return true;
            }

            offset += 2 + length;
        }

        return false;
    }

    /// <summary>GIF: dimensions sit in the logical screen descriptor, little-endian.</summary>
    static bool TryGif(byte[] data, out int width, out int height)
    {
        width = height = 0;

        if (data.Length < 10 || data[0] != 'G' || data[1] != 'I' || data[2] != 'F')
        {
            return false;
        }

        width = data[6] | (data[7] << 8);
        height = data[8] | (data[9] << 8);
        return true;
    }

    /// <summary>
    /// WebP: a RIFF container whose dimensions live in whichever of three chunk types it uses.
    /// </summary>
    static bool TryWebp(byte[] data, out int width, out int height)
    {
        width = height = 0;

        if (data.Length < 30 ||
            data[0] != 'R' || data[1] != 'I' || data[2] != 'F' || data[3] != 'F' ||
            data[8] != 'W' || data[9] != 'E' || data[10] != 'B' || data[11] != 'P')
        {
            return false;
        }

        var chunk = Encoding.ASCII.GetString(data, 12, 4);

        switch (chunk)
        {
            case "VP8 ":
                // Lossy. Dimensions follow the 3-byte frame tag and the 3-byte start code, and
                // carry two high bits of scaling that are not part of the size.
                width = (data[26] | (data[27] << 8)) & 0x3FFF;
                height = (data[28] | (data[29] << 8)) & 0x3FFF;
                return true;

            case "VP8L":
                // Lossless. 14 bits each, stored minus one, packed across four bytes.
                var bits = (uint) (data[21] | (data[22] << 8) | (data[23] << 16) | (data[24] << 24));
                width = (int) (bits & 0x3FFF) + 1;
                height = (int) ((bits >> 14) & 0x3FFF) + 1;
                return true;

            case "VP8X":
                // Extended. Canvas size as two 24-bit little-endian values, stored minus one.
                width = (data[24] | (data[25] << 8) | (data[26] << 16)) + 1;
                height = (data[27] | (data[28] << 8) | (data[29] << 16)) + 1;
                return true;

            default:
                return false;
        }
    }

    static uint BigEndian32(byte[] data, int offset) =>
        ((uint) data[offset] << 24) |
        ((uint) data[offset + 1] << 16) |
        ((uint) data[offset + 2] << 8) |
        data[offset + 3];

    /// <inheritdoc />
    public void Dispose()
    {
        image?.Dispose();
        image = null;
        svg?.Dispose();
        svg = null;

        foreach (var parsed in sized.Values)
        {
            parsed.Dispose();
        }

        sized.Clear();
    }
}
