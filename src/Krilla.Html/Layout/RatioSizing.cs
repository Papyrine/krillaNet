/// <summary>
/// What an <c>aspect-ratio</c> makes of the dimension a box was not given.
/// </summary>
/// <remarks>
/// For every box but an image, which has a ratio whether or not a stylesheet gives it one and is
/// sized by <see cref="ReplacedSizing"/>. A table and a cell ignore the property.
/// <c>block/aspect_ratio</c> measures the height and <c>block/aspect_ratio_width</c> the width.
/// </remarks>
static class RatioSizing
{
    /// <summary>
    /// The content height the ratio gives a box <paramref name="contentWidth"/> wide, or null when
    /// it has none.
    /// </summary>
    /// <remarks>
    /// Only for a height that is AUTO. A declared one wins outright, the ratio supplying what was
    /// not given — which is what makes <c>aspect-ratio</c> safe to put on a rule that some elements
    /// also size explicitly.
    /// </remarks>
    public static float? Height(ComputedStyle style, float contentWidth, float surroundX, float surroundY)
    {
        if (style.AspectRatio <= 0)
        {
            return null;
        }

        var (x, y) = Outside(style, surroundX, surroundY);

        return Math.Max(0, (contentWidth + x) / style.AspectRatio - y);
    }

    /// <summary>
    /// The narrowest and the widest an auto content width may be, which is anything at all for a box
    /// with no ratio.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A definite height leaves one answer, that height times the ratio. It is still no narrower
    /// than the longest word in the box, which is the same automatic minimum the height has and is
    /// turned off the same way: by an <c>overflow</c>, or by any <c>min-width</c> an author writes.
    /// </para>
    /// <para>
    /// Without one, <c>min-height</c> and <c>max-height</c> still bound the width through the ratio,
    /// so <c>max-height: 40px</c> at <c>2 / 1</c> stops a block at 80px where it would have filled
    /// its container. The caller's own <c>min-width</c> and <c>max-width</c> come after either.
    /// </para>
    /// </remarks>
    /// <param name="box">The box being sized.</param>
    /// <param name="fonts">The faces available for measuring its longest word.</param>
    /// <param name="height">Its content height where that is definite, before its limits.</param>
    /// <param name="containingHeight">What a percentage limit is of, or null.</param>
    /// <param name="surroundX">Its horizontal padding and border.</param>
    /// <param name="surroundY">Its vertical padding and border.</param>
    /// <param name="content">Its min-content width, for a caller that has already measured it.</param>
    public static (float Least, float Most) Widths(
        LayoutBox box,
        FontSet fonts,
        float? height,
        float? containingHeight,
        float surroundX,
        float surroundY,
        float? content = null)
    {
        var style = box.Style;

        if (style.AspectRatio <= 0 ||
            !style.Width.IsAuto ||
            box.Image is not null ||
            style.Display is DisplayKind.Table or DisplayKind.TableCell)
        {
            return (0, float.PositiveInfinity);
        }

        var least = Width(BlockLayout.Definite(style.MinHeight, containingHeight, style, surroundY)) ?? 0;
        var most = Width(BlockLayout.Definite(style.MaxHeight, containingHeight, style, surroundY)) ?? float.PositiveInfinity;

        most = Math.Max(least, most);

        if (height is not {} definite)
        {
            return (least, most);
        }

        var width = Width(BlockLayout.ClampHeight(definite, style, surroundY, containingHeight))!.Value;

        if (style is {MinWidth.IsAuto: true, Overflow: OverflowKind.Visible})
        {
            width = Math.Max(width, Math.Min(most, content ?? IntrinsicWidths.Content(box, fonts, height).Min));
        }

        return (width, width);

        float? Width(float? of)
        {
            if (of is not {} value)
            {
                return null;
            }

            var (x, y) = Outside(style, surroundX, surroundY);

            return Math.Max(0, (value + y) * style.AspectRatio - x);
        }
    }

    /// <summary>
    /// How much bigger than the content box the box the ratio describes is: by the padding and
    /// border under <c>border-box</c>, and by nothing otherwise.
    /// </summary>
    public static (float X, float Y) Outside(ComputedStyle style, float surroundX, float surroundY)
    {
        if (style.BoxSizing == BoxSizingKind.BorderBox)
        {
            return (surroundX, surroundY);
        }

        return (0, 0);
    }
}
