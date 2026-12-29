using System.IO.Compression;

/// <summary>
/// Reads an SVG's root element, without parsing the document, and gives it another size.
/// </summary>
/// <remarks>
/// <para>
/// The counterpart to <see cref="ImageData"/>'s PNG and JPEG header readers, and it exists for
/// the same reason: layout needs an intrinsic size, and going through <see cref="PdfSvg"/> for
/// it would drag the native library into layout and take the box comparison with it.
/// </para>
/// <para>
/// Not an XML parse. Only the root element's attributes are wanted, and reaching them needs the
/// start tag and nothing else — an SVG can carry a megabyte of paths behind a fifty-byte header.
/// </para>
/// </remarks>
static class SvgHeader
{
    /// <summary>
    /// How far in the root <c>&lt;svg&gt;</c> tag is looked for.
    /// </summary>
    /// <remarks>
    /// Generous enough for an XML declaration, a DOCTYPE and a licence comment, which is what
    /// stands in front of it in practice, and bounded so a file that merely happens to contain
    /// the text later is not scanned to its end.
    /// </remarks>
    const int headerBytes = 64 * 1024;

    /// <summary>
    /// The most an <c>.svgz</c> is inflated to when it is given another size, so that a compression
    /// bomb is drawn at the size it came with instead.
    /// </summary>
    const int mostBytes = 64 * 1024 * 1024;

    /// <summary>
    /// The root element of <paramref name="data"/>, or null when it is not an SVG.
    /// </summary>
    public static SvgRoot? Read(byte[] data)
    {
        if (Text(data, headerBytes) is not {} text ||
            RootTag(text) is not var (start, end))
        {
            return null;
        }

        var tag = text[start..end];
        var aspect = Attribute(tag, "preserveAspectRatio")?.Value;

        var width = Attribute(tag, "width")?.Value;
        var height = Attribute(tag, "height")?.Value;

        return new(
            Length(width),
            Length(height),
            ViewBox(Attribute(tag, "viewBox")?.Value),
            aspect?.Contains("none", StringComparison.Ordinal) == true,
            width?.Contains('%') == true || height?.Contains('%') == true);
    }

    /// <summary>
    /// The same document with its root given a size in pixels.
    /// </summary>
    /// <remarks>
    /// A browser gives the drawing the box it is drawn in as its viewport, and everything about how
    /// it fits follows from that: what <c>preserveAspectRatio</c> asks for, and that what lies
    /// outside the <c>viewBox</c> shows in the strips either side. usvg does all of it from the
    /// root's own size, so changing that is the whole of the job. <c>image/svg_fit</c> measures it.
    /// </remarks>
    public static byte[] Resize(byte[] data, float width, float height)
    {
        if (Text(data, mostBytes) is not {} text ||
            RootTag(text) is not var (start, end))
        {
            return data;
        }

        var rest = Without(Without(text[start..end], "width"), "height");
        var size = string.Create(CultureInfo.InvariantCulture, $" width=\"{width}\" height=\"{height}\"");

        return Encoding.UTF8.GetBytes(string.Concat(text.AsSpan(0, start), size, rest, text.AsSpan(end)));
    }

    static string Without(string tag, string name)
    {
        if (Attribute(tag, name) is not var (start, end, _))
        {
            return tag;
        }

        return tag.Remove(start, end - start);
    }

    /// <summary>
    /// A <c>viewBox</c>'s extent. Its first two numbers are the origin, which decides no size.
    /// </summary>
    static (float Width, float Height)? ViewBox(string? value)
    {
        var parts = (value ?? "").Split(
            [' ', ',', '\t', '\n', '\r'],
            StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 4 &&
            float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var width) &&
            float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var height) &&
            width > 0 &&
            height > 0)
        {
            return (width, height);
        }

        return null;
    }

    /// <summary>
    /// No more than <paramref name="most"/> leading bytes as text, decompressing an <c>.svgz</c>
    /// first, or null when the data cannot be one.
    /// </summary>
    static string? Text(byte[] data, int most)
    {
        if (data.Length < 4)
        {
            return null;
        }

        if (data[0] == 0x1F &&
            data[1] == 0x8B)
        {
            return Decompress(data, most);
        }

        return Encoding.UTF8.GetString(data, 0, Math.Min(data.Length, most));
    }

    /// <remarks>
    /// No further than it is asked for, so a compression bomb costs that much rather than whatever
    /// the file claims to expand to. A document cut short is no use to anyone but
    /// <see cref="Read"/>, so one that reaches the larger limit is refused.
    /// </remarks>
    static string? Decompress(byte[] data, int most)
    {
        try
        {
            using var source = new MemoryStream(data);
            using var gzip = new GZipStream(source, CompressionMode.Decompress);
            using var inflated = new MemoryStream();

            var buffer = new byte[headerBytes];
            int read;

            while (inflated.Length < most &&
                   (read = gzip.Read(buffer)) > 0)
            {
                inflated.Write(buffer, 0, read);
            }

            if (inflated.Length >= mostBytes)
            {
                return null;
            }

            return Encoding.UTF8.GetString(inflated.GetBuffer(), 0, (int) inflated.Length);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>
    /// Where the root <c>&lt;svg&gt;</c> start tag's attribute text is, or null when there is none.
    /// </summary>
    /// <remarks>
    /// The element name has to be matched with its delimiter, or an <c>&lt;svgfoo&gt;</c> — or
    /// the word inside a comment ahead of it — would be taken for the root.
    /// </remarks>
    static (int Start, int End)? RootTag(string text)
    {
        var index = 0;

        while (true)
        {
            index = text.IndexOf("<svg", index, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                return null;
            }

            var after = index + 4;
            if (after >= text.Length)
            {
                return null;
            }

            if (char.IsWhiteSpace(text[after]) || text[after] is '>' or '/')
            {
                var end = text.IndexOf('>', after);

                if (end < 0)
                {
                    return null;
                }

                return (after, end);
            }

            index = after;
        }
    }

    /// <summary>
    /// Where <paramref name="name"/> is within a start tag's attribute text, and its value.
    /// </summary>
    static (int Start, int End, string Value)? Attribute(string tag, string name)
    {
        var index = 0;

        while (true)
        {
            index = tag.IndexOf(name, index, StringComparison.Ordinal);
            if (index < 0)
            {
                return null;
            }

            var end = index + name.Length;

            // The name has to stand alone: `width` must not match inside `stroke-width`, and
            // must not match the `width` of `widths`.
            var boundedBefore = index == 0 || char.IsWhiteSpace(tag[index - 1]);
            var rest = tag.AsSpan(end).TrimStart();

            if (boundedBefore &&
                rest.Length > 0 && rest[0] == '=')
            {
                var value = rest[1..].TrimStart();

                if (value.Length > 0 &&
                    value[0] is '"' or '\'')
                {
                    var quote = value[0];
                    var close = value[1..].IndexOf(quote);

                    if (close >= 0)
                    {
                        // Everything past the closing quote, which is what the spans have trimmed.
                        var after = value.Length - close - 2;

                        return (index, tag.Length - after, value[1..(close + 1)].ToString());
                    }
                }

                return null;
            }

            index = end;
        }
    }

    /// <summary>
    /// A length in CSS pixels, or null when the value is a percentage or does not parse.
    /// </summary>
    /// <remarks>
    /// A percentage is not an intrinsic size — it is a share of a containing block the image
    /// does not have — so it counts as an attribute that is not there. Zero is a size.
    /// </remarks>
    static float? Length(string? value)
    {
        var text = (value ?? "").Trim();
        var (suffix, scale) = Unit(text);

        if (!float.TryParse(
                text.AsSpan(0, text.Length - suffix),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var number) ||
            number < 0)
        {
            return null;
        }

        return number * scale;
    }

    /// <summary>
    /// The unit's length in characters and its size in CSS pixels.
    /// </summary>
    /// <remarks>
    /// A font-relative one is of the 16px an SVG's root has, the document round it having no say in
    /// what is inside an image.
    /// </remarks>
    static (int Suffix, float Scale) Unit(string text) =>
        text switch
        {
            _ when text.EndsWith("px", StringComparison.OrdinalIgnoreCase) => (2, 1f),
            _ when text.EndsWith("pt", StringComparison.OrdinalIgnoreCase) => (2, 96f / 72),
            _ when text.EndsWith("pc", StringComparison.OrdinalIgnoreCase) => (2, 16f),
            _ when text.EndsWith("in", StringComparison.OrdinalIgnoreCase) => (2, 96f),
            _ when text.EndsWith("cm", StringComparison.OrdinalIgnoreCase) => (2, 96f / 2.54f),
            _ when text.EndsWith("mm", StringComparison.OrdinalIgnoreCase) => (2, 96f / 25.4f),
            _ when text.EndsWith("rem", StringComparison.OrdinalIgnoreCase) => (3, 16f),
            _ when text.EndsWith("em", StringComparison.OrdinalIgnoreCase) => (2, 16f),
            // Anything else is either unitless, which SVG reads as pixels, or a unit this does not
            // know, whose letters are left in front of the parse and fail it.
            _ => (0, 1f)
        };
}
