/// <summary>
/// Where each page begins in one run of content that is broken over pages by itself: the document's own
/// flow, or that of a float or an absolute box.
/// </summary>
/// <param name="first">The first page it is on, counted without the blank ones.</param>
/// <param name="starts">What each of its pages begins at.</param>
/// <param name="pageHeight">The height of a page's content box.</param>
sealed class PageFlow(int first, List<PageStart> starts, float pageHeight)
{
    /// <summary>
    /// The boxes that begin on the first page whether anything in them has room there or not: an absolute
    /// box, and what it begins with. Null for any other flow.
    /// </summary>
    public HashSet<LayoutBox>? Held { get; init; }

    /// <summary>How far down everything in it was moved, by a relative position.</summary>
    public float Shift { get; private init; }

    /// <summary>
    /// The same pages for what was moved on each of them by so much.
    /// </summary>
    /// <param name="by">How far down.</param>
    /// <param name="top">How far the places are from there that the pages begin at now.</param>
    public PageFlow Shifted(float by, float top) =>
        new(first, [.. starts.Select(_ => _ with {Top = _.Top + top, Reserved = _.Reserved + by})], pageHeight)
        {
            Held = Held,
            Shift = Shift + by
        };

    /// <summary>One past the last page it is on.</summary>
    public int Until => first + starts.Count;

    /// <summary>What it has on a page, and where the page after that begins.</summary>
    /// <remarks>
    /// On a page before its first or after its last it goes on a page at a time, which leaves nothing of it
    /// to be seen there.
    /// </remarks>
    public (PageStart Start, float End) On(int page)
    {
        if (page < first)
        {
            var top = starts[0].Top - (first - page) * pageHeight;
            return (PageStart.At(top), top + pageHeight);
        }

        var index = page - first;

        if (index >= starts.Count)
        {
            return (PageStart.At(starts[^1].Top + ((float) index - starts.Count + 1) * pageHeight), float.PositiveInfinity);
        }

        if (index == starts.Count - 1)
        {
            return (starts[index], float.PositiveInfinity);
        }

        return (starts[index], starts[index + 1].Top);
    }

    /// <summary>The page a position in the document is on, and how far down it.</summary>
    public (int Page, float Offset) Locate(float y)
    {
        var (index, offset) = PageStart.Locate(starts, y);
        return (first + index, offset);
    }

    /// <summary>
    /// The page that content ending at a position ends on, and how far down it. That is the page before,
    /// where a page begins at the position.
    /// </summary>
    public (int Page, float Offset) LocateEnd(float y)
    {
        var (page, offset) = Locate(y);

        if (page == first ||
            y > On(page).Start.Top + Paginator.Tolerance)
        {
            return (page, offset);
        }

        var before = On(page - 1).Start;
        return (page - 1, before.Reserved + y - before.Top);
    }

    /// <summary>
    /// How far down on paper a box ends, from the top of the first page.
    /// </summary>
    public float Reach(LayoutBox box)
    {
        var bottom = box.BorderBox.Bottom;
        var given = starts[0].Reserved + bottom - starts[0].Top;

        if (box.HeightSource == HeightSource.Given)
        {
            return given;
        }

        if (box.HeightSource == HeightSource.Least)
        {
            bottom -= box.ContentBox.Height - box.FlowHeight;
        }

        var (page, offset) = LocateEnd(bottom);
        var reach = (page - first) * pageHeight + offset;

        if (box.HeightSource == HeightSource.Least)
        {
            return Math.Max(given, reach);
        }

        return reach;
    }

    /// <summary>
    /// How far down a box with a height of its own reaches when it has that height on all its pages together.
    /// </summary>
    /// <remarks>
    /// It goes on to the end of the paper on each, and what it has overleaf is the rest. The next page begins
    /// at a line above that, so as it was laid out it is taller by the room under the last line.
    /// </remarks>
    public float Shortened(float bottom)
    {
        for (var index = 0; index < starts.Count - 1; index++)
        {
            var paper = starts[index].Top + pageHeight - starts[index].Reserved;

            if (bottom <= paper)
            {
                break;
            }

            bottom -= paper - starts[index + 1].Top;
        }

        return bottom;
    }

    /// <summary>
    /// Whether everything from <paramref name="y"/> down to <paramref name="bottom"/> is on one page.
    /// </summary>
    public bool Holds(float y, float bottom)
    {
        var (start, end) = On(Locate(y).Page);

        return bottom <= Math.Min(end, start.Top + pageHeight - start.Reserved) + Paginator.Tolerance;
    }
}
