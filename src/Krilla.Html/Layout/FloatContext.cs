/// <summary>
/// The floats placed in one block formatting context, and the queries layout makes of them.
/// </summary>
/// <remarks>
/// <para>
/// Every rectangle here is a <b>margin box</b>, in absolute document coordinates. Both choices are
/// load-bearing. Margin box, because that is what CSS excludes line boxes from, what a later float
/// is placed clear of, and what <c>clear</c> measures to — a float with
/// <c>margin-right: 20px</c> holds text 20px further away, and using the border box would sit the
/// text on top of the margin. Absolute coordinates, because a float placed in one block is queried
/// by lines in a later sibling, and the two share no local origin.
/// </para>
/// <para>
/// One context per block formatting context. A float and a table cell each establish their own, so
/// their contents neither see the outer floats nor leak into them; everything else shares its
/// parent's. Since nothing else here establishes one, in practice a document has a single context
/// rooted at the page.
/// </para>
/// <para>
/// Where the document is put on pages while it is laid out, the heights are kept as they are on paper, since
/// a float goes on there while the lines beside it do not. Everything here is asked and answered in the
/// document's own all the same.
/// </para>
/// <para>
/// The rules below were measured out of Chrome rather than read off the specification, because
/// several of them are stated loosely enough to admit more than one reading. Where a case pinned
/// one down, it is named.
/// </para>
/// </remarks>
sealed class FloatContext
{
    readonly List<Placed> placed = [];

    // How far apart two heights may be on paper and be the same, having been worked out by way of a page.
    readonly float slack;

    /// <param name="pages">
    /// Where the pages of the document end, or null where this is not in its flow or there are none.
    /// </param>
    public FloatContext(PageEnds? pages = null)
    {
        Pages = pages;
        slack = pages is null ? 0 : Opening.Slop;
        pages?.Add(this);
    }

    /// <summary>Where the pages of the document end, for what is laid out among its lines.</summary>
    public PageEnds? Pages { get; }

    /// <summary>One float.</summary>
    /// <param name="Margin">Its margin box, at its place on paper and as tall as it is there.</param>
    /// <param name="Side">The side it is on.</param>
    /// <param name="Box">What it is, for moving it.</param>
    /// <param name="Top">Where in the document its margin box was put.</param>
    readonly record struct Placed(Rect Margin, FloatKind Side, LayoutBox Box, float Top);

    float Down(float y) =>
        Pages?.Down(y) ?? y;

    float DownEnd(float y) =>
        Pages?.DownEnd(y) ?? y;

    float Up(float paper) =>
        Pages?.Up(paper) ?? paper;

    float UpEnd(float paper) =>
        Pages?.UpEnd(paper) ?? paper;

    /// <summary>
    /// The bottom edge of the lowest float, or <paramref name="fallback"/> when there are none.
    /// </summary>
    public float Bottom(float fallback)
    {
        var bottom = fallback;

        foreach (var item in placed)
        {
            bottom = Math.Max(bottom, UpEnd(item.Margin.Bottom));
        }

        return bottom;
    }

    /// <summary>
    /// The horizontal band left free between <paramref name="left"/> and <paramref name="right"/>
    /// for a box spanning vertically from <paramref name="top"/> to <paramref name="bottom"/>.
    /// </summary>
    /// <remarks>
    /// A float counts when its margin box <b>vertically overlaps the span</b>, not merely when it
    /// contains the span's top. The difference is real and was measured: a line whose top clears a
    /// narrow float but whose body reaches into a wider one below is shortened by the wider one.
    /// Sampling at the top alone would have put that line 150px too far left.
    /// </remarks>
    public (float Left, float Right) Band(float top, float bottom, float left, float right) =>
        Between(Down(top), DownEnd(bottom), left, right);

    (float Left, float Right) Between(float top, float bottom, float left, float right)
    {
        foreach (var (margin, side, _, _) in placed)
        {
            if (margin.Y >= bottom - slack ||
                top >= margin.Bottom - slack)
            {
                continue;
            }

            if (side == FloatKind.Left)
            {
                left = Math.Max(left, margin.Right);
            }
            else
            {
                right = Math.Min(right, margin.X);
            }
        }

        return (left, right);
    }

    /// <summary>
    /// How far the first <paramref name="count"/> floats reach past <paramref name="left"/> at
    /// <paramref name="top"/>.
    /// </summary>
    public float Intrusion(int count, float top, float left)
    {
        top = Down(top);

        return placed
            .Take(count)
            .Where(_ => _.Side == FloatKind.Left && _.Margin.Y <= top + slack && _.Margin.Bottom > top + slack)
            .Select(_ => _.Margin.Right - left)
            .Append(0)
            .Max();
    }

    /// <summary>
    /// Places a float of the given size no higher than <paramref name="top"/>, as far towards its
    /// side as it will go, and records it. Returns the margin box.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Descends through the candidate positions in order — the requested top first, then the
    /// bottom edge of each float that could be in the way — and takes the first where the box
    /// fits. That is CSS 2.1 §9.5.1 rules 1 through 7 in one loop, and the descent is what makes a
    /// second float drop below the first rather than overlap it.
    /// </para>
    /// <para>
    /// A float too wide to fit anywhere is placed at the top candidate and allowed to overflow,
    /// rather than descending forever looking for room that does not exist. Chrome does the same:
    /// a 500px float in a 400px container sits at the top and hangs out of it.
    /// </para>
    /// <para>
    /// Nor does it start any higher than a float before it, whichever side that is on, which is
    /// rule 5. One that dropped below another takes with it those declared after it.
    /// </para>
    /// <para>
    /// A float with no height is looked up as the thinnest slice there is rather than as nothing.
    /// <see cref="Band"/> is half-open, so an empty range overlaps no float at all and such a box
    /// went to the edge, over the float it belongs beside.
    /// </para>
    /// <para>
    /// One that a page has no room for goes to the next, and is placed again there. So do those after it,
    /// by rule 5.
    /// </para>
    /// </remarks>
    /// <param name="box">The float.</param>
    /// <param name="top">Where its margin box can begin.</param>
    /// <param name="size">How large that is.</param>
    /// <param name="left">The left edge of its container.</param>
    /// <param name="right">The right one.</param>
    /// <param name="marginTop">How much of the margin box is margin at the top.</param>
    public Rect Place(
        LayoutBox box,
        float top,
        (float Width, float Height) size,
        float left,
        float right,
        float marginTop)
    {
        var from = Down(top);

        foreach (var item in placed)
        {
            from = Math.Max(from, item.Margin.Y);
        }

        while (true)
        {
            var (at, bandLeft, bandRight) = Find(from, size.Width, size.Height, left, right);

            if (Extent(box, at, size.Height, marginTop) is {} height)
            {
                return Record(box, at, at == Down(top) ? top : Up(at), size, height, bandLeft, bandRight);
            }

            from = Pages!.Next(at);
        }
    }

    // How tall it is on paper, or null where it goes to the next page.
    float? Extent(LayoutBox box, float at, float height, float marginTop)
    {
        if (Pages is null)
        {
            return height;
        }

        return Pages.Extent(box, at, marginTop, height);
    }

    (float Top, float Left, float Right) Find(float top, float width, float height, float left, float right)
    {
        foreach (var candidate in Candidates(top))
        {
            var (bandLeft, bandRight) = Between(candidate, Below(candidate, height), left, right);

            if (bandRight - bandLeft >= width)
            {
                return (candidate, bandLeft, bandRight);
            }
        }

        var (fallbackLeft, fallbackRight) = Between(top, Below(top, height), left, right);
        return (top, fallbackLeft, fallbackRight);
    }

    float Below(float y, float height) =>
        Math.Max(y + height, MathF.BitIncrement(y) + 2 * slack);

    /// <summary>
    /// Records a float at exactly <paramref name="top"/>, for a caller that has found there is room for it
    /// there, and returns the margin box. That is on the next page where there is none on this.
    /// </summary>
    public Rect Put(
        LayoutBox box,
        float top,
        (float Width, float Height) size,
        float left,
        float right,
        float marginTop)
    {
        var at = Down(top);

        if (Extent(box, at, size.Height, marginTop) is not {} height)
        {
            return Place(box, top, size, left, right, marginTop);
        }

        var (bandLeft, bandRight) = Between(at, Below(at, size.Height), left, right);
        return Record(box, at, top, size, height, bandLeft, bandRight);
    }

    /// <summary>Whether a float starts lower than <paramref name="top"/>, where no later one can.</summary>
    public bool StartsBelow(float top)
    {
        var at = Down(top) + slack;
        return placed.Exists(_ => _.Margin.Y > at);
    }

    /// <summary>
    /// The places a box or a line could go at or below <paramref name="top"/>, in the order to try
    /// them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each is as much room as there is at one height. The room at one height narrows where a float
    /// further down reaches in, so there are several there: the widest first, which ends at that
    /// float, and then the ones beside it. After those come the ones that start where a float ends.
    /// Whatever is being placed goes into the first that is wide enough and tall enough for it, and
    /// that is the whole of how Chromium moves anything clear of a float.
    /// </para>
    /// <para>
    /// The last is below every float, so it has no end and nothing beside it. Without floats it is
    /// the only one.
    /// </para>
    /// </remarks>
    public IEnumerable<Opening> Openings(float top, float left, float right)
    {
        var from = Down(top);

        foreach (var candidate in Candidates(from))
        {
            var start = candidate == from ? top : UpEnd(candidate);
            Opening? widest = null;

            foreach (var end in Tops(candidate).Append(float.PositiveInfinity))
            {
                var (bandLeft, bandRight) = Between(candidate, end, left, right);

                // The same room further down, the float between the two being out of its way.
                if (widest is {} above &&
                    (above.Left != bandLeft || above.Right != bandRight))
                {
                    yield return above;
                }

                widest = new(start, Up(end), bandLeft, bandRight, bandLeft <= left && bandRight >= right);
            }

            yield return widest!.Value;
        }
    }

    /// <summary>The top edges of the floats that start below <paramref name="top"/>, in order.</summary>
    IEnumerable<float> Tops(float top) =>
        placed
            .Select(_ => _.Margin.Y)
            .Where(_ => _ > top + slack)
            .Distinct()
            .OrderBy(_ => _);

    Rect Record(
        LayoutBox box,
        float at,
        float top,
        (float Width, float Height) size,
        float height,
        float left,
        float right)
    {
        var side = box.Style.Float;
        var x = side == FloatKind.Left ? left : right - size.Width;

        placed.Add(new(new(x, at, size.Width, height), side, box, top));
        Pages?.Add(box);
        return new(x, top, size.Width, size.Height);
    }

    /// <summary>
    /// The vertical positions worth trying, in order: the requested top, then each float bottom
    /// below it.
    /// </summary>
    /// <remarks>
    /// Sorted and de-duplicated so the descent is monotonic. Without the sort a float placed
    /// earlier but sitting lower would send the search back upward, and the first fit found would
    /// not be the highest one.
    /// </remarks>
    IEnumerable<float> Candidates(float top)
    {
        var bottoms = placed
            .Select(_ => _.Margin.Bottom)
            .Where(_ => _ > top + slack)
            .Distinct()
            .OrderBy(_ => _);

        return new[] {top}.Concat(bottoms);
    }

    /// <summary>
    /// The lowest of <paramref name="y"/> and the bottom edges of the floats
    /// <paramref name="clear"/> names.
    /// </summary>
    /// <remarks>
    /// Measured to the margin box, so a float with a bottom margin holds the cleared box that much
    /// further down. Applies to floats as much as to blocks: a float carrying <c>clear</c> starts
    /// below the ones it clears before being pushed sideways.
    /// </remarks>
    public float ClearTo(ClearKind clear, float y)
    {
        if (clear == ClearKind.None)
        {
            return y;
        }

        foreach (var (margin, side, _, _) in placed)
        {
            var applies = clear switch
            {
                ClearKind.Left => side == FloatKind.Left,
                ClearKind.Right => side == FloatKind.Right,
                _ => true
            };

            if (applies)
            {
                y = Math.Max(y, UpEnd(margin.Bottom));
            }
        }

        return y;
    }

    /// <summary>
    /// The same for what comes after a line, where the floats can go on to another page. Chromium begins that
    /// page with an empty line, and clears them after it. Measured.
    /// </summary>
    /// <param name="clear">What is cleared.</param>
    /// <param name="y">Where the line ends.</param>
    /// <param name="height">How tall an empty line is.</param>
    public float ClearLine(ClearKind clear, float y, float height)
    {
        var below = ClearTo(clear, y);

        if (Pages is {IsHeld: false} pages &&
            pages.Head(y, below) is {} head)
        {
            return Math.Max(below, head + height);
        }

        return below;
    }

    /// <summary>How many floats there are, for <see cref="Rewind"/>.</summary>
    public int Count => placed.Count;

    /// <summary>
    /// Forgets the floats placed since there were <paramref name="count"/>, for laying out again
    /// what declared them.
    /// </summary>
    public void Rewind(int count) =>
        placed.RemoveRange(count, placed.Count - count);

    /// <summary>
    /// Whether a float went past <paramref name="top"/> before a page began there, or one of those since there
    /// were <paramref name="count"/> begins there or below, so that what is laid out there is not as it was.
    /// </summary>
    public bool Reaches(float top, int count)
    {
        var at = DownEnd(top);

        for (var index = 0; index < placed.Count; index++)
        {
            if (placed[index].Margin.Bottom > at + slack ||
                (index >= count && placed[index].Top >= top - slack))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Moves every float to where it is now that every page has ended.
    /// </summary>
    public void Settle()
    {
        foreach (var (margin, _, box, top) in placed)
        {
            box.Translate(0, Up(margin.Y) - top);
            box.Foot = Pages?.Foot(margin.Y);
        }
    }

    /// <summary>
    /// The boxes that were moved below a float, so that their top margin adjoins nothing.
    /// </summary>
    readonly HashSet<LayoutBox> pushed = [];

    /// <summary>
    /// Whether a box has been added to <see cref="pushed"/> whose margin an ancestor had already
    /// applied, so that the ancestor has to be laid out again without it.
    /// </summary>
    public bool Unsettled { get; set; }

    /// <summary>
    /// Records that <paramref name="box"/> did not fit beside the floats where its top margin,
    /// collapsing out through its ancestors, had put them all.
    /// </summary>
    /// <remarks>
    /// Kept here rather than on the box, which can be laid out more than once and in different
    /// widths. This lasts exactly as long as the formatting context the answer is true in.
    /// </remarks>
    public void Push(LayoutBox box)
    {
        pushed.Add(box);
        Unsettled = true;
    }

    /// <summary>Whether <paramref name="box"/> was moved below a float.</summary>
    public bool WasPushed(LayoutBox box) =>
        pushed.Contains(box);
}

/// <summary>Room beside the floats, between two heights.</summary>
/// <param name="Top">Where it starts.</param>
/// <param name="Bottom">Where a float reaches into it, or infinity.</param>
/// <param name="Left">Its left edge.</param>
/// <param name="Right">Its right edge, which can be to the left of that where floats overlap.</param>
/// <param name="IsFree">Whether there is no float on either side of it.</param>
readonly record struct Opening(float Top, float Bottom, float Left, float Right, bool IsFree)
{
    /// <summary>How wide it is.</summary>
    public float Width => Math.Max(0, Right - Left);

    /// <summary>How tall it is.</summary>
    public float Height => Bottom - Top;

    /// <summary>
    /// How far past its edges something may reach and still be taken to fit, which is only what
    /// adding widths up in a different order can come to.
    /// </summary>
    public const float Slop = 0.01f;

    /// <summary>Whether something this wide goes between the floats, or there are none to go between.</summary>
    public bool IsWideEnough(float width) =>
        IsFree || width <= Width + Slop;

    /// <summary>Whether something this tall ends before the next float reaches in.</summary>
    public bool IsTallEnough(float height) =>
        height <= Height + Slop;

    /// <summary>Whether it is below every float, so that whatever is put there stays there.</summary>
    public bool IsOpen => IsFree && float.IsPositiveInfinity(Bottom);
}
