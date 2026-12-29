/// <summary>
/// Draws the rules of <c>text-decoration</c> through the text on a line.
/// </summary>
/// <remarks>
/// <para>
/// Each belongs to the element that declares it, and goes by that element's font size, thickness and
/// colour whatever the text is. So an underline runs straight on under a <c>&lt;sup&gt;</c> and is no
/// thicker under a larger word: it is measured from the baseline of the element and not of the text.
/// </para>
/// <para>
/// The other two are measured from the TOP of the text they cross, by the ascent of the element. Over
/// text of another size a strike is therefore too high or too low, and can miss it altogether. That is
/// what Chromium does.
/// </para>
/// <para>
/// None of the numbers is specified. All were measured, at sizes from 10px to 40px.
/// <c>text/decoration_nested</c> and <c>text/decoration_sizes</c> hold them.
/// </para>
/// </remarks>
static class DecorationPainter
{
    /// <summary>What goes under the text of <paramref name="piece"/>, which is all but a strike.</summary>
    public static void Under(Surface surface, LineBox line, TextRun piece) =>
        Paint(surface, line, piece, TextDecorations.Underline | TextDecorations.Overline);

    /// <summary>What goes over it.</summary>
    public static void Over(Surface surface, LineBox line, TextRun piece) =>
        Paint(surface, line, piece, TextDecorations.LineThrough);

    /// <summary>
    /// The first run of a piece of text, as wide as all of the piece, and where in
    /// <paramref name="runs"/> the piece ends.
    /// </summary>
    /// <param name="runs">What is on the line.</param>
    /// <param name="start">Where in it the piece starts.</param>
    public static (TextRun Piece, int End) Piece(IReadOnlyList<TextRun> runs, int start)
    {
        var end = start;

        while (end + 1 < runs.Count &&
               runs[end + 1].GoesOn)
        {
            end++;
        }

        var last = runs[end];
        return (runs[start] with {Width = last.X + last.Width - runs[start].X}, end);
    }

    static void Paint(Surface surface, LineBox line, TextRun run, TextDecorations lines)
    {
        if (run.Glyphs is not {Count: > 0})
        {
            return;
        }

        foreach (var decoration in run.Style.Decorations)
        {
            Paint(surface, line, run, decoration, decoration.Lines & lines);
        }
    }

    static void Paint(Surface surface, LineBox line, TextRun run, TextDecoration decoration, TextDecorations lines)
    {
        if (lines == TextDecorations.None)
        {
            return;
        }

        var thickness = decoration.Thickness ?? MathF.Max(1, decoration.FontSize / 10);

        // The line starts on a whole pixel, and so does the element with the decoration. What the rule
        // crosses is moved by as much as the element is.
        var own = PdfPainter.Snap(line.Bounds.Y) + run.Y - line.Bounds.Y;
        var exact = own + Below(line, run, decoration);
        var baseline = PdfPainter.Snap(exact);
        var top = own - run.Measured.Ascent(run.Style.FontSize) + baseline - exact;

        if (lines.HasFlag(TextDecorations.Underline))
        {
            // A declared `text-underline-offset` REPLACES the resolved position rather than adding
            // to it. CSS describes the property as an offset from the initial position, which reads as
            // additive and is not what the browser draws.
            var offset = decoration.UnderlineOffset is {} declared
                ? MathF.Round(declared, MidpointRounding.AwayFromZero)
                : MathF.Max(1, MathF.Ceiling(thickness / 2));

            Rule(baseline + offset, thickness + 1);
        }

        if (lines.HasFlag(TextDecorations.Overline))
        {
            Rule(top - Whole(thickness), -thickness - 1);
        }

        if (lines.HasFlag(TextDecorations.LineThrough))
        {
            var ascent = (decoration.Face ?? run.Measured).Ascent(decoration.FontSize);
            Rule(top + ascent * 2 / 3 - thickness / 2, MathF.Floor(thickness + 1));
        }

        // `second` is where the other rule of a double one goes.
        void Rule(float y, float second)
        {
            switch (decoration.Style)
            {
                case BorderStyleKind.Dashed:
                case BorderStyleKind.Dotted:
                    Pattern(surface, run, decoration, y, thickness);
                    return;

                case BorderStyleKind.Double:
                    Solid(y);
                    Solid(y + second);
                    return;

                default:
                    Solid(y);
                    return;
            }
        }

        void Solid(float y) =>
            Fill(surface, decoration, run.X, PdfPainter.Snap(y), run.Width, Whole(thickness));
    }

    /// <summary>
    /// How far the baseline of the element with the decoration is below that of <paramref name="run"/>.
    /// </summary>
    static float Below(LineBox line, TextRun run, TextDecoration decoration)
    {
        if (ReferenceEquals(run.Style.Decoration, decoration))
        {
            return 0;
        }

        foreach (var (style, _, offset) in run.Backdrops ?? [])
        {
            if (ReferenceEquals(style.Decoration, decoration))
            {
                return offset;
            }
        }

        // It is the block's, or of something round the block, so its baseline is the line's.
        return line.Bounds.Y + line.Baseline - run.Y;
    }

    /// <summary>
    /// A dashed or a dotted rule, which is centred on a whole pixel, or between two where its width in
    /// whole pixels is even.
    /// </summary>
    /// <remarks>
    /// The pattern starts again with each piece of text, whose ends are cut to whole pixels for it. Dashes
    /// are fitted to that and small dots are not, the last of them being cut short. Small dots are
    /// squares, as they are on a border.
    /// </remarks>
    static void Pattern(Surface surface, TextRun run, TextDecoration decoration, float y, float thickness)
    {
        var left = MathF.Floor(run.X);
        var right = MathF.Floor(run.X + run.Width);
        var width = PdfPainter.Snap(thickness);
        var centre = MathF.Floor(y + MathF.Max(thickness / 2, 0.5f));

        if (width % 2 != 0)
        {
            centre += 0.5f;
        }

        using var paint = Krilla.Paint.Solid(decoration.Color);
        using var builder = new PathBuilder();

        if (decoration.Style == BorderStyleKind.Dashed)
        {
            builder.MoveTo(left, centre).LineTo(right, centre);
            using var side = builder.Build();

            surface.SetFill(null);
            surface.SetStroke(new Stroke(
                paint,
                thickness,
                decoration.Alpha,
                DashArray: PdfPainter.Dashes(right - left, width)));
            surface.DrawPath(side);
            surface.SetStroke(null);
            return;
        }

        if (width <= PdfPainter.SquareDot)
        {
            for (var x = left; x < right; x += 2 * width)
            {
                Fill(surface, decoration, x, centre - width / 2, MathF.Min(width, right - x), width);
            }

            return;
        }

        var (count, gap) = PdfPainter.FlushPattern(right - left, width, width);

        for (var index = 0; index < count; index++)
        {
            PdfPainter.AddDot(
                builder,
                left + width / 2 + index * (width + gap - PdfPainter.DotSlack),
                centre,
                thickness / 2);
        }

        using var dots = builder.Build();
        surface.SetFill(new Fill(paint, decoration.Alpha)).DrawPath(dots);
    }

    static void Fill(Surface surface, TextDecoration decoration, float x, float y, float width, float height)
    {
        using var paint = Krilla.Paint.Solid(decoration.Color);
        using var path = PdfPath.Rectangle(Rectangle.FromSize(x, y, width, height));
        surface.SetFill(new Fill(paint, decoration.Alpha)).DrawPath(path);
    }

    /// <summary>What a thickness comes to in whole pixels, for a rule with no pattern.</summary>
    static float Whole(float thickness) =>
        MathF.Max(1, MathF.Floor(thickness));
}
