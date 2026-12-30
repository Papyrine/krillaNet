/// <summary>
/// How narrow and how wide a box wants to be, without laying it out.
/// </summary>
/// <remarks>
/// <para>
/// The min-content width is the widest thing that cannot be broken — the longest word, in
/// practice. The max-content width is what the content would occupy given unlimited room, so no
/// wrapping at all. Every other width a box can take sits between them.
/// </para>
/// <para>
/// Only tables need these, and they need them badly: a column's width is decided before any cell
/// is laid out, so the decision has to be made from measurements rather than from results. That
/// ordering is the whole reason this exists as a separate pass rather than falling out of layout.
/// </para>
/// <para>
/// Percentages resolve to zero here, because the containing block they resolve against is exactly
/// what is being computed. That is the conventional answer — a percentage contributes nothing to
/// an intrinsic size — rather than an approximation.
/// </para>
/// </remarks>
static class IntrinsicWidths
{
    /// <summary>
    /// The min-content and max-content widths of <paramref name="box"/>'s BORDER box.
    /// </summary>
    /// <remarks>
    /// Border box rather than content box, because every caller is deciding how much room the box
    /// needs on a line or in a column, and the border and padding occupy that room too.
    /// </remarks>
    /// <param name="box">The box to measure.</param>
    /// <param name="fonts">The faces available for measuring text.</param>
    /// <param name="containingHeight">
    /// The containing block's content height where that is definite. A height decides a width through
    /// an aspect ratio, so a percentage one has to be resolved here as it is in layout.
    /// </param>
    /// <param name="height">
    /// The content height the box will be given if it declares none, by a flex container that
    /// stretches it or by an offset at each end.
    /// </param>
    /// <param name="containingWidth">
    /// The containing block's content width where the caller has it, which the box's own percentage
    /// padding is of. Zero where that is what is being worked out.
    /// </param>
    public static (float Min, float Max) Measure(
        LayoutBox box,
        FontSet fonts,
        float? containingHeight = null,
        float? height = null,
        float containingWidth = 0)
    {
        var style = box.Style;
        var surround = style.SurroundX(containingWidth);

        // A definite width settles both: the box wants exactly that, whatever is inside it, unless
        // its own `min-width` or `max-width` says otherwise. Under
        // `border-box` the declaration already covers the surround, so a cell declaring 100px with
        // 10px of padding wants a 100px column rather than a 120px one.
        if (style.Width.Kind == LengthKind.Absolute)
        {
            var declared = Limit(style.ContentSize(style.Width.Value, surround)) + surround;
            return (declared, declared);
        }

        var (min, max) = Proportioned(box, fonts, containingHeight, height, containingWidth);

        return (Limit(min) + surround, Limit(max) + surround);

        // The limits that are lengths. A percentage one is no limit while what it is a part of is
        // being worked out. The minimum comes second, so that it wins.
        float Limit(float width)
        {
            if (style.MaxWidth.Kind == LengthKind.Absolute)
            {
                width = Math.Min(width, style.ContentSize(style.MaxWidth.Value, surround));
            }

            if (style.MinWidth.Kind == LengthKind.Absolute)
            {
                width = Math.Max(width, style.ContentSize(style.MinWidth.Value, surround));
            }

            return width;
        }
    }

    /// <summary>
    /// The min-content width of <paramref name="box"/>'s border box, with a declared
    /// <c>width</c> ignored.
    /// </summary>
    /// <remarks>
    /// What a table column needs, and only a table column. A declared cell width is a PREFERENCE
    /// rather than a floor: measured, a cell asking for 700px in a table declaring 300px comes out
    /// at 232, so the declaration is squeezed and the column still may not go below what its
    /// content needs. <see cref="Measure"/> answers the other question — how much room the box
    /// wants — and returning the declaration for both is right everywhere else.
    ///
    /// <c>min-width</c> is honoured here where <c>width</c> is not, which is the difference
    /// between the two properties: one is a request and the other is a bound.
    /// </remarks>
    public static float ContentMinimum(
        LayoutBox box,
        FontSet fonts,
        float? containingHeight = null,
        float? height = null,
        float containingWidth = 0)
    {
        var style = box.Style;
        var surround = style.SurroundX(containingWidth);
        var (min, max) = Proportioned(box, fonts, containingHeight, height, containingWidth);

        if (style.MaxWidth.Kind == LengthKind.Absolute)
        {
            min = Math.Min(min, Math.Min(max, style.ContentSize(style.MaxWidth.Value, surround)));
        }

        if (style.MinWidth.Kind == LengthKind.Absolute)
        {
            min = Math.Max(min, style.ContentSize(style.MinWidth.Value, surround));
        }

        return min + surround;
    }

    /// <summary>
    /// <see cref="Content"/>, held to the widths an <c>aspect-ratio</c> allows.
    /// </summary>
    static (float Min, float Max) Proportioned(
        LayoutBox box,
        FontSet fonts,
        float? containingHeight,
        float? height,
        float containingWidth)
    {
        var style = box.Style;
        var surround = style.SurroundX(containingWidth);
        var surroundY = style.SurroundY(containingWidth);

        // A picture's height decides its width the same way, by its own ratio where the stylesheet
        // gave none.
        if (box.Image is {} image)
        {
            return ReplacedSizing.Intrinsic(style, image, containingHeight, height);
        }

        var settled = BlockLayout.Definite(style.Height, containingHeight, style, surroundY) ?? height;

        var (min, max) = Content(box, fonts, settled);
        var (least, most) = RatioSizing.Widths(box, fonts, settled, containingHeight, surround, surroundY, min);

        return (Math.Clamp(min, least, most), Math.Clamp(max, least, most));
    }

    /// <summary>
    /// The intrinsic widths of what is inside <paramref name="box"/>, excluding its own box model.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Floats count, and how they add up is the part CSS leaves open, so it was measured in
    /// <c>table/float_columns</c>. Floats one after another go side by side and their widths add,
    /// along with the text that follows them in the same box, up to its first line break. So do they
    /// and a box with a formatting context of its own, which goes beside them. An ordinary block
    /// does not: it overlaps a float rather than going beside it, so it counts alone and the next
    /// float starts again. A <c>clear</c> starts its side again.
    /// </para>
    /// <para>
    /// None of that reaches the least width, where each float is on a row of its own.
    /// </para>
    /// </remarks>
    /// <param name="box">The box whose content to measure.</param>
    /// <param name="fonts">The faces available for measuring text.</param>
    /// <param name="height">Its content height, where that is definite.</param>
    public static (float Min, float Max) Content(LayoutBox box, FontSet fonts, float? height)
    {
        if (box.Intrinsic is not {} known ||
            known.Height != height)
        {
            var (min, max) = Measured(box, fonts, height);
            box.Intrinsic = known = (height, min, max);
        }

        return (known.Min, known.Max);
    }

    static (float Min, float Max) Measured(LayoutBox box, FontSet fonts, float? height)
    {
        // A nested table decides its own widths by its own algorithm, so it answers for itself
        // rather than being treated as a block full of rows.
        if (box.Style.Display == DisplayKind.Table)
        {
            return TableLayout.Intrinsic(box, fonts);
        }

        // And so does a flex container, for the same reason and with the opposite arithmetic: a
        // row of items wants the SUM of what its children want where a block wants the largest of
        // them. Reading one as the other is how a flex container inside a table cell or a float
        // comes out exactly one item wide.
        if (box.Style.IsFlexContainer)
        {
            return FlexLayout.Intrinsic(box, fonts, height);
        }

        var min = 0f;
        var max = 0f;

        // How far in from each side the floats of the current row reach.
        var left = 0f;
        var right = 0f;
        var placed = 0;

        for (var index = 0; index < box.Children.Count; index++)
        {
            Floats(index);

            var child = box.Children[index];

            // Text beside a block sibling, which is in a box of its own only so that this one holds
            // nothing but blocks. It is still this box's text, and goes beside this box's floats.
            // In a table it has floats of its own.
            if (child is {IsAnonymous: true, Style.Display: DisplayKind.Block})
            {
                foreach (var floated in child.Floats)
                {
                    Float(floated.Box);
                }

                Text(child);
                continue;
            }

            var (childMin, childMax) = Measure(child, fonts, height);

            // Horizontal margins hold a child away from the edges, so they are part of how much
            // room it needs — unlike the vertical ones, which collapse and belong to layout.
            var marginLeft = child.Style.MarginLeft.Resolve(0);
            var marginRight = child.Style.MarginRight.Resolve(0);

            min = Math.Max(min, childMin + marginLeft + marginRight);

            if (child.AvoidsFloats)
            {
                // A margin on the side of a float is the room the float is in.
                Clear(child.Style.Clear);
                max = Math.Max(max, childMax + Math.Max(left, marginLeft) + Math.Max(right, marginRight));
            }
            else
            {
                max = Math.Max(max, childMax + marginLeft + marginRight);
            }

            left = 0;
            right = 0;
        }

        Floats(box.Children.Count);

        if (box.IsInlineContainer)
        {
            Text(box);
        }

        return (min, max);

        void Floats(int until)
        {
            for (; placed < box.Floats.Count && box.Floats[placed].Index <= until; placed++)
            {
                Float(box.Floats[placed].Box);
            }
        }

        void Float(LayoutBox child)
        {
            // One written among words is measured with them.
            if (child.IsOnLine)
            {
                return;
            }

            var margins = child.Style.MarginLeft.Resolve(0) + child.Style.MarginRight.Resolve(0);
            var (childMin, childMax) = Measure(child, fonts, height);

            Clear(child.Style.Clear);

            if (child.Style.Float == FloatKind.Right)
            {
                right += childMax + margins;
            }
            else
            {
                left += childMax + margins;
            }

            min = Math.Max(min, childMin + margins);
            max = Math.Max(max, left + right);
        }

        void Text(LayoutBox of)
        {
            var (textMin, textMax) = InlineLayout.Intrinsic(of.Inlines, fonts, (left, right), height);

            // The first line starts that far in, so both widths need room for it or a column sized
            // from them wraps a cell that was supposed to fit. A hanging indent asks for no extra
            // room, and a percentage resolves to zero for the reason the class header gives.
            var indent = of.Style.TextIndent.Kind == LengthKind.Absolute
                ? Math.Max(0, of.Style.TextIndent.Value)
                : 0;

            min = Math.Max(min, textMin + indent);
            max = Math.Max(max, textMax + indent);
            left = 0;
            right = 0;
        }

        void Clear(ClearKind clear)
        {
            if (clear is ClearKind.Left or ClearKind.Both)
            {
                left = 0;
            }

            if (clear is ClearKind.Right or ClearKind.Both)
            {
                right = 0;
            }
        }
    }
}
