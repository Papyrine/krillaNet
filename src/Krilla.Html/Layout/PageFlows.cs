/// <summary>
/// The pages of a document, and those of each float and each absolute box that is broken by itself.
/// </summary>
/// <remarks>
/// <para>
/// A page ends where the next one begins, which is at the first line that has no room, and that is often a
/// few pixels above the end of the paper. What lies beside that line goes on to the end of the paper, and
/// overleaf it goes on from there. So the next page does not begin at one place for everything. One place
/// for all showed the same strip of a float at the foot of one page and at the head of the next, and an
/// absolute picture that did not fit took the lines beside it overleaf with it.
/// </para>
/// <para>
/// An absolute box is as far from its containing block as its offsets say, and that is counted in whole
/// pages. A page that ends early therefore does not bring the box nearer to the top of the next one.
/// </para>
/// <para>
/// A box moved by a relative position is moved on each page it is on, and no page ends any sooner or later
/// for it.
/// </para>
/// <para>
/// This is about what is painted. <see cref="PageEnds"/> has moved what is beside all these, or after them.
/// </para>
/// </remarks>
sealed class PageFlows
{
    readonly Dictionary<LayoutBox, PageFlow> apart = [];
    readonly PageFlow main;
    readonly float pageHeight;
    readonly bool constrainRuns;

    /// <summary>The number each page has with the blank ones left out, and null for those.</summary>
    readonly List<int?> numbers = [];

    PageFlows(LayoutBox root, List<PageStart> pages, float pageHeight, bool constrainRuns)
    {
        this.pageHeight = pageHeight;
        this.constrainRuns = constrainRuns;

        Pages = pages;

        var filled = new List<PageStart>();

        for (var index = 0; index < Pages.Count; index++)
        {
            if (index + 1 < Pages.Count &&
                Pages[index + 1].Top <= Pages[index].Top)
            {
                numbers.Add(null);
                continue;
            }

            numbers.Add(filled.Count);
            filled.Add(Pages[index]);
        }

        main = new(0, filled, pageHeight);

        if (pageHeight <= 0)
        {
            return;
        }

        Walk(root, main, isWhole: false, moved: null);

        // An absolute box can reach further than the document does.
        for (var last = apart.Values.Select(_ => _.Until).Append(0).Max(); numbers[^1] < last - 1;)
        {
            var number = numbers[^1]!.Value + 1;
            numbers.Add(number);
            Pages.Add(main.On(number).Start);
        }
    }

    /// <summary>Every page of the document, blank ones included.</summary>
    public List<PageStart> Pages { get; }

    public static PageFlows Build(LayoutBox root, List<PageStart> pages, float pageHeight, bool constrainRuns) =>
        new(root, pages, pageHeight, constrainRuns);

    /// <summary>What a box is broken over pages with.</summary>
    public PageFlow Of(LayoutBox box) =>
        apart.GetValueOrDefault(box, main);

    /// <summary>
    /// What a flow has on a page, and where its next page begins. Null on a blank page for all but the
    /// document's own.
    /// </summary>
    public (PageStart Start, float End)? On(PageFlow flow, int page)
    {
        if (numbers[page] is {} number)
        {
            return flow.On(number);
        }

        return null;
    }

    /// <summary>The page that a position in a box is on, and how far down it.</summary>
    public (int Page, float Offset) Locate(LayoutBox box, float y)
    {
        var (number, offset) = Of(box).Locate(y);
        return (numbers.IndexOf(number), offset);
    }

    /// <param name="box">The box to look in.</param>
    /// <param name="flow">What it is broken over pages with.</param>
    /// <param name="isWhole">Whether it is in something that is not broken.</param>
    /// <param name="moved">Where what it is in begins, if that was moved to the page beginning there.</param>
    void Walk(LayoutBox box, PageFlow flow, bool isWhole, float? moved)
    {
        Add(box, flow);
        isWhole |= Paginator.IsWhole(box);

        var top = box.BorderBox.Y;

        // It was, if the first thing in it is what had no room.
        if (!(moved is {} known && IsAt(known, top)) &&
            flow.Locate(top) != flow.LocateEnd(top) &&
            Paginator.First(box) is {Lead: {} lead} &&
            IsAt(lead, top))
        {
            moved = top;
        }

        foreach (var child in box.Children)
        {
            var own = child.IsPaged ? Float(child, flow, stays: false) : null;
            Walk(child, own ?? Moved(child, flow), isWhole, moved);
        }

        foreach (var line in box.Lines)
        {
            foreach (var atomic in line.AllBoxes())
            {
                Walk(atomic, Moved(atomic, flow), isWhole: true, moved);
            }
        }

        foreach (var (floated, _) in box.Floats)
        {
            var own = isWhole ? null : Float(floated, flow, Stays(floated, box, moved));
            Walk(floated, own ?? Moved(floated, flow), isWhole, moved);
        }

        foreach (var (positioned, _) in box.Positioned)
        {
            // What is drawn on every page is not at a place in the document.
            if (!positioned.Style.RepeatsOnEveryPage)
            {
                var own = Absolute(positioned, flow, Stays(positioned, box, moved));
                Walk(positioned, own ?? flow, isWhole: false, moved);
            }
        }
    }

    void Add(LayoutBox box, PageFlow flow)
    {
        if (!ReferenceEquals(flow, main))
        {
            apart[box] = flow;
        }

        foreach (var inline in box.Apart)
        {
            Add(inline, Moved(inline, flow));
        }
    }

    /// <summary>
    /// The pages of a box that a relative position has moved, or <paramref name="flow"/> where they are the
    /// same.
    /// </summary>
    /// <remarks>
    /// It is moved on paper, from where it was there. So one that goes up past the top of a page is at the end
    /// of the page before, whatever is left empty there. Measured. Where a page ends in it and that takes a line
    /// over the edge of either, a browser cuts the line in two. Here such a box is broken where it went.
    /// </remarks>
    PageFlow Moved(LayoutBox box, PageFlow flow)
    {
        var by = box.RelativeOffset.Y;

        if (by == 0)
        {
            return flow;
        }

        var y = box.BorderBox.Y;
        var bottom = Paginator.Depth(box);
        var (page, offset) = flow.Locate(y - by);

        var down = page * pageHeight + offset + by;

        if (page != flow.LocateEnd(bottom - by).Page)
        {
            if (Paginator.Unbreakable(box).TrueForAll(Fits))
            {
                return flow.Shifted(by, by);
            }

            page = Math.Max(0, (int) MathF.Floor((down + Paginator.Tolerance) / pageHeight));

            return new(
                page,
                Paginator.Paginate(box, pageHeight, constrainRuns, y - down + page * pageHeight, isApart: true, isHeld: true),
                pageHeight);
        }

        page = Math.Max(0, (int) MathF.Floor((down + Paginator.Tolerance) / pageHeight));
        offset = down - page * pageHeight;

        var at = flow.Locate(y);

        if (at.Page == page &&
            Math.Abs(at.Offset - offset) < Paginator.Tolerance &&
            flow.Holds(y, bottom))
        {
            return flow;
        }

        return new(page, [PageStart.At(y - offset)], pageHeight);

        bool Fits(Paginator.PageUnit unit)
        {
            var at = flow.Locate(unit.Bounds.Y - by).Offset + by;

            return at >= -Paginator.Tolerance &&
                   at + unit.Bounds.Height <= pageHeight + Paginator.Tolerance;
        }
    }

    /// <summary>
    /// The pages of a float or a flex item, or null where it is on the same ones as what is round it.
    /// </summary>
    /// <remarks>
    /// It never begins a page earlier than the lines beside it do, their own page beginning at the first of
    /// all that has no room, those in the float included. So what is left of it overleaf is no taller than
    /// the room they leave for it. One with a table that repeats its header is left as it is, for that would
    /// be taller.
    /// </remarks>
    PageFlow? Float(LayoutBox box, PageFlow flow, bool stays)
    {
        var by = box.RelativeOffset.Y;
        var y = box.BorderBox.Y - by;
        var bottom = Paginator.Depth(box) - by;

        if (flow.Holds(y, bottom) &&
            flow.Locate(y) == flow.LocateEnd(y) &&
            box.Foot is null)
        {
            return null;
        }

        var at = flow.Locate(y);

        if (box.IsPaged)
        {
            // Layout has said where it is.
            if (box.Foot is {} foot)
            {
                at = (at.Page - 1, foot + flow.Shift + y - flow.On(at.Page).Start.Top);
            }
        }
        // It can be moved overleaf whole, and is where its first line has no room.
        else if (stays &&
                 flow.LocateEnd(y) is var before &&
                 (Paginator.First(box) is not {} line || before.Offset + line.Bounds.Bottom - y <= pageHeight))
        {
            at = before;
        }
        else if (Paginator.RepeatsRows(box))
        {
            return null;
        }

        return Apart(box, at.Page * pageHeight + at.Offset, bottom, flow);
    }

    /// <summary>
    /// The pages of an absolute box, or null where it is on the same ones as what is round it.
    /// </summary>
    PageFlow? Absolute(LayoutBox box, PageFlow flow, bool stays)
    {
        var y = box.BorderBox.Y;
        var down = y;

        if (box.Against is not {} against ||
            box.Style is {Top.IsAuto: true, Bottom.IsAuto: true})
        {
            var (page, offset) = stays ? flow.LocateEnd(y) : flow.Locate(y);
            down = page * pageHeight + offset;
        }
        else if (against.Box is {} block)
        {
            if (box.Style.Top.IsAuto)
            {
                var (page, offset) = Of(block).LocateEnd(against.End);
                down = page * pageHeight + offset + y - against.Area.Bottom;
            }
            else
            {
                var (page, offset) = Of(block).Locate(against.Area.Y);
                down = page * pageHeight + offset + y - against.Area.Y;
            }
        }

        return Apart(box, down, Paginator.Depth(box), flow, isHeld: true);
    }

    /// <summary>
    /// Whether something out of flow at the place where a page begins is at the end of the page before,
    /// which it is where it follows something there and is not on the line that was moved.
    /// </summary>
    static bool Stays(LayoutBox box, LayoutBox holder, float? moved)
    {
        var y = box.BorderBox.Y;

        return !(moved is {} top && IsAt(top, y)) &&
               !holder.Lines.Exists(_ => IsAt(_.Bounds.Y, y));
    }

    static bool IsAt(float position, float other) =>
        Math.Abs(position - other) < Paginator.Tolerance;

    /// <summary>
    /// The pages of a box that begins <paramref name="down"/> from the top of the first page, or null where
    /// they are those of <paramref name="flow"/>.
    /// </summary>
    PageFlow? Apart(LayoutBox box, float down, float bottom, PageFlow flow, bool isHeld = false)
    {
        var by = isHeld ? 0 : box.RelativeOffset.Y;
        var y = box.BorderBox.Y - by;
        var page = Math.Max(0, (int) MathF.Floor((down + Paginator.Tolerance) / pageHeight));
        var offset = down - page * pageHeight;
        var at = flow.Locate(y);

        if (at.Page == page &&
            Math.Abs(at.Offset - offset) < Paginator.Tolerance &&
            flow.Holds(y, bottom))
        {
            return null;
        }

        var starts = Paginator.Paginate(box, pageHeight, constrainRuns, y + by - offset, isApart: true, isHeld);

        var own = new PageFlow(page, starts, pageHeight)
        {
            Held = isHeld ? Opening(box) : null
        };

        if (box.HeightSource != HeightSource.Content)
        {
            var border = box.BorderBox;
            var end = own.Shortened(border.Bottom);

            if (box.HeightSource == HeightSource.Least)
            {
                end = Math.Max(end, border.Bottom - box.ContentBox.Height + box.FlowHeight);
            }

            box.BorderBox = border with {Height = end - border.Y};
        }

        if (by == 0)
        {
            return own;
        }

        // Its pages were found with it moved already.
        return own.Shifted(by, 0);
    }

    /// <summary>A box, and what is in it with nothing before it.</summary>
    static HashSet<LayoutBox> Opening(LayoutBox box)
    {
        var opening = new HashSet<LayoutBox>();
        Open(box);
        return opening;

        void Open(LayoutBox inner)
        {
            // What has no room in it is what is moved.
            if (inner.Image is not null)
            {
                return;
            }

            opening.Add(inner);

            for (var index = 0; index < inner.Children.Count && Paginator.Opens(inner, index); index++)
            {
                Open(inner.Children[index]);
            }
        }
    }
}
