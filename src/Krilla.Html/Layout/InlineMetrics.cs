/// <summary>
/// The vertical span of an inline element's border box around a baseline.
/// </summary>
/// <remarks>
/// Shared between the painter and the box dump so the rectangle drawn and the rectangle reported
/// cannot drift apart. The font box grown by the element's own padding and border — which
/// OVERFLOWS the line box rather than growing it, CSS's rule for an inline element, and why
/// vertical padding here moves nothing on the page.
/// </remarks>
static class InlineMetrics
{
    public static (float Top, float Bottom) Extent(ComputedStyle style, FontFace face, float baseline)
    {
        var size = style.FontSize;

        return (
            baseline - face.Ascent(size) - style.PaddingTop.Resolve(0) - style.BorderTop,
            baseline + face.Descent(size) + style.PaddingBottom.Resolve(0) + style.BorderBottom);
    }

    /// <summary>
    /// The rectangle round a run of text, which reaches the font's whole-pixel ascent above the baseline
    /// and its whole-pixel descent below it.
    /// </summary>
    /// <remarks>
    /// 17px tall for 16px Liberation Sans and 14px for the same face at 12px, neither of which is a
    /// fixed ratio of the size. It is not the leading box: <c>line-height</c> moves the fragments apart
    /// without making any of them taller.
    /// </remarks>
    public static Rect Bounds(TextRun run)
    {
        var size = run.Style.FontSize;
        var ascent = run.Measured.Ascent(size);

        return new(run.X, run.Y - ascent, run.Width, ascent + run.Measured.Descent(size));
    }

    /// <summary>The same rectangle horizontally, at <paramref name="style"/>'s own extent.</summary>
    public static Rect Reframe(Rect bounds, ComputedStyle style, FontFace face, float baseline)
    {
        var (top, bottom) = Extent(style, face, baseline);
        return new(bounds.X, top, bounds.Width, bottom - top);
    }
}