/// <summary>
/// Where a box puts its baseline, for whatever aligns it with something beside it.
/// </summary>
/// <remarks>
/// In-flow content only. A float offers no baseline, and neither does an absolutely positioned box. A
/// box on a line sits in one that has been counted already.
/// </remarks>
static class BoxBaseline
{
    /// <summary>
    /// The first baseline in <paramref name="box"/>, which is what a table cell and a flex item are
    /// aligned by, or null when it has none.
    /// </summary>
    /// <remarks>
    /// That of a table is its first row's, which is not always a line's: with no cell aligned on it, it
    /// is under the text.
    /// </remarks>
    public static float? First(LayoutBox box)
    {
        if (box.Style.Display == DisplayKind.Table)
        {
            return box.BorderBox.Y + box.RowBaseline;
        }

        if (box.Lines is [var line, ..])
        {
            return line.Bounds.Y + line.Baseline;
        }

        foreach (var child in box.Children)
        {
            if (First(child) is {} baseline)
            {
                return baseline;
            }
        }

        return null;
    }

    /// <summary>
    /// The last baseline in <paramref name="box"/>, which is what an <c>inline-block</c> is aligned by,
    /// or null when it has none.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The LAST line box, not the first: a two-line inline-block sits with its second line on the text
    /// baseline beside it, which is why one in a sentence pushes the line's top up rather than hanging
    /// below.
    /// </para>
    /// <para>
    /// An <c>inline-table</c> is the exception, and has its first row on it. A table that is only part of
    /// the box offers nothing. Measured.
    /// </para>
    /// </remarks>
    public static float? Last(LayoutBox box)
    {
        if (box.Style.Display == DisplayKind.Table)
        {
            return First(box);
        }

        float? baseline = null;
        var lowest = float.NegativeInfinity;

        Walk(box);
        return baseline;

        void Walk(LayoutBox current)
        {
            foreach (var line in current.Lines)
            {
                if (line.Bounds.Bottom >= lowest)
                {
                    lowest = line.Bounds.Bottom;
                    baseline = line.Bounds.Y + line.Baseline;
                }
            }

            foreach (var child in current.Children)
            {
                if (child.Style.Display != DisplayKind.Table)
                {
                    Walk(child);
                }
            }
        }
    }
}
