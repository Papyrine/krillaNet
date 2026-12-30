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
/// The rules below were measured out of Chrome rather than read off the specification, because
/// several of them are stated loosely enough to admit more than one reading. Where a case pinned
/// one down, it is named.
/// </para>
/// </remarks>
sealed class FloatContext
{
    readonly List<(Rect Margin, FloatKind Side)> placed = [];

    /// <summary>
    /// The bottom edge of the lowest float, or <paramref name="fallback"/> when there are none.
    /// </summary>
    public float Bottom(float fallback)
    {
        var bottom = fallback;

        foreach (var (margin, _) in placed)
        {
            bottom = Math.Max(bottom, margin.Bottom);
        }

        return bottom;
    }

    /// <summary>
    /// Records a float whose margin box has already been positioned.
    /// </summary>
    public void Add(Rect margin, FloatKind side) =>
        placed.Add((margin, side));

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
    public (float Left, float Right) Band(float top, float bottom, float left, float right)
    {
        foreach (var (margin, side) in placed)
        {
            if (margin.Y >= bottom ||
                top >= margin.Bottom)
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
    public float Intrusion(int count, float top, float left) =>
        placed
            .Take(count)
            .Where(_ => _.Side == FloatKind.Left && _.Margin.Y <= top && _.Margin.Bottom > top)
            .Select(_ => _.Margin.Right - left)
            .Append(0)
            .Max();

    /// <summary>
    /// Places a float of the given size no higher than <paramref name="top"/>, as far towards
    /// <paramref name="side"/> as it will go, and records it. Returns the margin box.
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
    /// </remarks>
    public Rect Place(
        FloatKind side,
        float top,
        float width,
        float height,
        float left,
        float right)
    {
        foreach (var (margin, _) in placed)
        {
            top = Math.Max(top, margin.Y);
        }

        foreach (var candidate in Candidates(top))
        {
            var (bandLeft, bandRight) = Band(candidate, Below(candidate), left, right);

            if (bandRight - bandLeft < width)
            {
                continue;
            }

            return Record(side, candidate, width, height, bandLeft, bandRight);
        }

        var (fallbackLeft, fallbackRight) = Band(top, Below(top), left, right);
        return Record(side, top, width, height, fallbackLeft, fallbackRight);

        float Below(float y) =>
            Math.Max(y + height, MathF.BitIncrement(y));
    }

    /// <summary>
    /// Records a float of the given size at exactly <paramref name="top"/>, for a caller that has found
    /// there is room for it there, and returns the margin box.
    /// </summary>
    public Rect Put(FloatKind side, float top, float width, float height, float left, float right)
    {
        var (bandLeft, bandRight) = Band(top, Math.Max(top + height, MathF.BitIncrement(top)), left, right);
        return Record(side, top, width, height, bandLeft, bandRight);
    }

    /// <summary>Whether a float starts lower than <paramref name="top"/>, where no later one can.</summary>
    public bool StartsBelow(float top) =>
        placed.Exists(_ => _.Margin.Y > top);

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
        foreach (var candidate in Candidates(top))
        {
            Opening? widest = null;

            foreach (var end in Tops(candidate).Append(float.PositiveInfinity))
            {
                var (bandLeft, bandRight) = Band(candidate, end, left, right);

                // The same room further down, the float between the two being out of its way.
                if (widest is {} above &&
                    (above.Left != bandLeft || above.Right != bandRight))
                {
                    yield return above;
                }

                widest = new(candidate, end, bandLeft, bandRight, bandLeft <= left && bandRight >= right);
            }

            yield return widest!.Value;
        }
    }

    /// <summary>The top edges of the floats that start below <paramref name="top"/>, in order.</summary>
    IEnumerable<float> Tops(float top) =>
        placed
            .Select(_ => _.Margin.Y)
            .Where(_ => _ > top)
            .Distinct()
            .OrderBy(_ => _);

    Rect Record(FloatKind side, float y, float width, float height, float left, float right)
    {
        var x = side == FloatKind.Left ? left : right - width;
        var margin = new Rect(x, y, width, height);
        placed.Add((margin, side));
        return margin;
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
            .Where(_ => _ > top)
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

        foreach (var (margin, side) in placed)
        {
            var applies = clear switch
            {
                ClearKind.Left => side == FloatKind.Left,
                ClearKind.Right => side == FloatKind.Right,
                _ => true
            };

            if (applies)
            {
                y = Math.Max(y, margin.Bottom);
            }
        }

        return y;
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
