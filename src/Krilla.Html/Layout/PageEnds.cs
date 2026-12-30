/// <summary>
/// Where the pages of a document end, found while it is laid out.
/// </summary>
/// <remarks>
/// <para>
/// The document is still laid out as one long page. A page ends at the first line that has no room, though,
/// and the paper goes on below that, by a few pixels or by many. A float goes on to the end of the paper, and
/// so does a box that has a height of its own. What they have left overleaf is less than the document would
/// say, and what is beside them or after them there moves up.
/// </para>
/// <para>
/// So there are two ways to say how far down something is. One is its place in the document. The other is
/// its place on PAPER, where every page is as tall as the paper whatever is on it.
/// <see cref="Down(float)"/> goes from the first to the second, and <see cref="Up(float)"/> goes back. Until a page has
/// ended the two run on together, as though it ended with the paper.
/// </para>
/// <para>
/// Only what is laid out where it belongs can be asked about: the blocks in flow and the lines in them. A
/// table, a flex container and a box that asks not to be broken are taken as they are once they are done.
/// A document that fits on one page never gets past the first question.
/// </para>
/// <para>
/// The items of a flex row are broken each by itself, as a float is, and the row ends where the last of them
/// does.
/// </para>
/// </remarks>
/// <param name="pageHeight">The height of a page's content box.</param>
/// <param name="constrainRuns">Whether <c>orphans</c> and <c>widows</c> count.</param>
sealed class PageEnds(float pageHeight, bool constrainRuns)
{
    const float tolerance = Paginator.Tolerance;

    readonly List<PageStart> pages = [PageStart.At(0)];

    // What a box asked for where each begins. That page began before anything in the box was laid out.
    readonly List<BreakKind> kinds = [BreakKind.Auto];

    readonly List<Paginator.PageUnit> units = [];
    readonly List<RepeatedRows> headers = [];
    readonly List<RepeatedRows> footers = [];
    readonly List<FloatContext> contexts = [];
    readonly BreakRequests requests = new();

    // The first of the units that can still count, those before it being on a page that has ended.
    int unit;
    int held;

    // The top of the outermost box that began with nothing before it, and whether there still is nothing.
    float lead;
    bool isLeading;

    /// <summary>How far this has got, for <see cref="Restore"/>.</summary>
    public readonly record struct State(
        int Pages,
        PageStart Page,
        int Units,
        int Headers,
        int Footers,
        int Contexts,
        int Unit,
        int Floats,
        float Lead,
        bool IsLeading,
        BreakRequests.State Requests);

    /// <summary>
    /// Whether this is inside a box that is not broken, where no page ends and nothing is on two.
    /// </summary>
    public bool IsHeld => held > 0;

    /// <summary>How many floats have been placed.</summary>
    public int Floats { get; private set; }

    /// <summary>Where the current page begins in the document.</summary>
    public float Top => pages[^1].Top;

    float Limit => Top + pageHeight - pages[^1].Reserved;

    /// <summary>Begins a box that is not broken.</summary>
    public void Hold() =>
        held++;

    /// <summary>Ends one.</summary>
    public void Release() =>
        held--;

    /// <summary>Where this is now.</summary>
    public State Save() =>
        new(
            pages.Count,
            pages[^1],
            units.Count,
            headers.Count,
            footers.Count,
            contexts.Count,
            unit,
            Floats,
            lead,
            isLeading,
            requests.Save());

    /// <summary>Forgets everything since, for laying it out again.</summary>
    public void Restore(State state)
    {
        Cut(pages, state.Pages);
        Cut(kinds, state.Pages);
        pages[^1] = state.Page;
        Cut(units, state.Units);
        Cut(headers, state.Headers);
        Cut(footers, state.Footers);
        Cut(contexts, state.Contexts);
        (unit, Floats, lead, isLeading) = (state.Unit, state.Floats, state.Lead, state.IsLeading);
        requests.Restore(state.Requests);

        static void Cut<T>(List<T> list, int count) =>
            list.RemoveRange(count, list.Count - count);
    }

    /// <summary>The pages that have begun since.</summary>
    public List<PageStart> Since(State state) =>
        pages.GetRange(state.Pages, pages.Count - state.Pages);

    /// <summary>
    /// The pages that have begun since until one began at <paramref name="y"/>, for want of room for what is
    /// there. Null where none did.
    /// </summary>
    public List<PageStart>? Moved(State state, float y)
    {
        for (var index = state.Pages; index < pages.Count; index++)
        {
            if (kinds[index] == BreakKind.Auto &&
                Math.Abs(pages[index].Top - y) < tolerance)
            {
                return pages.GetRange(state.Pages, index + 1 - state.Pages);
            }
        }

        return null;
    }

    /// <summary>
    /// Begins pages where they are known to, having been found the first time something was laid out.
    /// </summary>
    public void Begin(IEnumerable<PageStart> known)
    {
        foreach (var page in known)
        {
            Begin(page, BreakKind.Auto);
        }
    }

    void Begin(PageStart page, BreakKind kind)
    {
        pages.Add(page);
        kinds.Add(kind);
        requests.Begin(page.Top);

        while (unit < units.Count &&
               units[unit].Bounds.Bottom <= page.Top + tolerance)
        {
            unit++;
        }
    }

    /// <summary>Meets a box in flow, before what is in it.</summary>
    public void Enter(ComputedStyle style, float y)
    {
        if (IsHeld)
        {
            return;
        }

        if (!isLeading)
        {
            lead = y;
            isLeading = true;
        }

        if (requests.Enter(style, y))
        {
            End();
        }
    }

    /// <summary>Meets the end of one.</summary>
    public void Leave(ComputedStyle style, float y)
    {
        if (!IsHeld)
        {
            isLeading = false;
            requests.Leave(style, y);
        }
    }

    /// <summary>
    /// Meets the lines of a block, and ends every page that they do not fit on.
    /// </summary>
    public void TakeLines(LayoutBox box)
    {
        if (!IsHeld)
        {
            units.AddRange(Paginator.Unbreakable(box, lead: lead));
            End();
        }
    }

    /// <summary>
    /// Meets a box with nothing in it. It can be on two pages, but not begin below the end of one with the
    /// padding round it above.
    /// </summary>
    public void TakeEmpty(float y)
    {
        if (!IsHeld &&
            isLeading &&
            lead < y)
        {
            units.Add(new(new(0, y, 0, 0), lead));
            End();
        }
    }

    /// <summary>
    /// Meets a box that was laid out without asking about pages, and ends every page it does not fit on.
    /// </summary>
    public void Take(LayoutBox box)
    {
        if (IsHeld)
        {
            return;
        }

        var (above, below) = Paginator.RepeatedGroups(box);
        headers.AddRange(above);
        footers.AddRange(below);
        units.AddRange(Paginator.Unbreakable(box, lead: lead));

        foreach (var child in box.Children)
        {
            if (!child.IsPaged)
            {
                requests.Read(child);
            }
        }

        End();
    }

    /// <summary>
    /// Breaks the items of a flex row that a page ends in, each by itself, and returns how far down its content
    /// goes then.
    /// </summary>
    /// <remarks>
    /// An item that begins where its line does takes the whole line to the next page when what it begins with
    /// has no room, and the container with the first line. One further down in its line goes by itself.
    /// Measured.
    /// </remarks>
    /// <param name="box">The container.</param>
    /// <param name="width">How wide its content is.</param>
    /// <param name="height">How tall that is on one page.</param>
    public float Break(LayoutBox box, float width, float height)
    {
        var rows = box.Rows;

        if (IsHeld ||
            rows.Count == 0 ||
            rows[^1].Bottom <= Limit + tolerance ||
            rows.Exists(_ => _.Items.Exists(_ => _.Style.BreakBefore.Forces() || _.Style.BreakAfter.Forces())))
        {
            return height;
        }

        for (var first = rows[0]; Goes(first, Down(first.Top));)
        {
            var top = Top;
            units.Add(new(new(0, first.Top, 0, Limit + 1 - first.Top), lead));
            End();

            if (Top <= top)
            {
                break;
            }
        }

        if (rows[^1].Bottom <= Limit + tolerance)
        {
            return height;
        }

        var added = 0f;

        foreach (var row in rows)
        {
            var from = Down(row.Top);
            var at = from + added;

            if (Goes(row, at))
            {
                at = Next(at);
            }

            var end = at + row.Bottom - row.Top;

            foreach (var item in row.Items)
            {
                var paper = at + item.BorderBox.Y - row.Top;
                var tall = Extent(item, paper, 0, item.BorderBox.Height);

                if (tall is null)
                {
                    paper = Next(paper);
                    tall = Extent(item, paper, 0, item.BorderBox.Height);
                }

                end = Math.Max(end, paper + tall!.Value + item.Style.MarginBottom.Resolve(width));
                item.Translate(0, Up(paper) - item.BorderBox.Y);
                item.IsPaged = true;
            }

            foreach (var item in row.Items)
            {
                Stretch(item, end - at - row.Bottom + row.Top);
            }

            added = end - from - row.Bottom + row.Top;
        }

        return height + added;

        // Whether it begins with something that has no room.
        bool Goes(FlexRow row, float at) =>
            row.Items.Exists(_ =>
                _.BorderBox.Y <= row.Top + tolerance &&
                Extent(_, at + _.BorderBox.Y - row.Top, 0, _.BorderBox.Height) is null);

        // One that is as tall as its line gets what the line does.
        static void Stretch(LayoutBox item, float more)
        {
            if (item.HeightSource == HeightSource.Least)
            {
                item.BorderBox = item.BorderBox with {Height = item.BorderBox.Height + more};
                item.ContentBox = item.ContentBox with {Height = item.ContentBox.Height + more};
            }
        }
    }

    /// <summary>Ends pages until everything met so far is on one.</summary>
    void End()
    {
        while (requests.IsForced || Overflows())
        {
            var (page, end) = Paginator.Close(
                pages[^1],
                [.. units.Skip(unit).OrderBy(_ => _.Bounds.Y)],
                [.. requests.Forced().Keys],
                requests.Avoided(),
                footers,
                pageHeight,
                constrainRuns);

            if (end <= Top)
            {
                return;
            }

            var kind = requests.Forced().GetValueOrDefault(end);
            pages[^1] = page;
            Begin(Paginator.Open(end, headers, pageHeight), kind);
        }
    }

    bool Overflows()
    {
        var limit = Limit;

        for (var index = unit; index < units.Count; index++)
        {
            if (units[index].Bounds.Bottom > limit)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The page that something beginning at a place in the document is on.</summary>
    int Page(float y)
    {
        var page = pages.Count - 1;

        while (page > 0 &&
               y <= pages[page].Top - tolerance)
        {
            page--;
        }

        return page;
    }

    float Down(int page, float y)
    {
        if (page == 0)
        {
            return y;
        }

        return page * pageHeight + pages[page].Reserved + y - pages[page].Top;
    }

    /// <summary>
    /// How far down on paper something is that begins at a place in the document. Where a page begins there
    /// it is on that.
    /// </summary>
    public float Down(float y) =>
        Down(Page(y), y);

    /// <summary>
    /// The same for something that ends there, which is then on the page before.
    /// </summary>
    public float DownEnd(float y)
    {
        var page = Page(y);

        if (page > 0 &&
            y <= pages[page].Top + tolerance)
        {
            page--;
        }

        return Down(page, y);
    }

    float Up(int page, float paper)
    {
        page = Math.Clamp(page, 0, pages.Count - 1);

        if (page > 0)
        {
            paper = pages[page].Top + Math.Max(0, paper - page * pageHeight - pages[page].Reserved);
        }

        if (page < pages.Count - 1)
        {
            return Math.Min(paper, pages[page + 1].Top);
        }

        return paper;
    }

    /// <summary>
    /// The place in the document of something that begins so far down on paper.
    /// </summary>
    /// <remarks>
    /// Below the last line of a page there is nothing of the document, so what begins there is where the
    /// next page does.
    /// </remarks>
    public float Up(float paper) =>
        Up((int) MathF.Floor((paper + tolerance) / pageHeight), paper);

    /// <summary>The same for something that ends there.</summary>
    public float UpEnd(float paper) =>
        Up((int) MathF.Ceiling((paper - tolerance) / pageHeight) - 1, paper);

    /// <summary>Where the page after the one that something begins on begins, on paper.</summary>
    public float Next(float paper) =>
        Start(paper) + pageHeight;

    /// <summary>
    /// Where the page that something ends on begins in the document, or null where it is the one that
    /// <paramref name="from"/> is on.
    /// </summary>
    /// <param name="from">What ends before it.</param>
    /// <param name="to">Where it ends itself.</param>
    public float? Head(float from, float to)
    {
        var page = End(DownEnd(to));

        if (page <= End(DownEnd(from)))
        {
            return null;
        }

        return Up(page, page * pageHeight);

        int End(float paper) =>
            (int) MathF.Ceiling((paper - tolerance) / pageHeight) - 1;
    }

    float Start(float paper) =>
        MathF.Floor((paper + tolerance) / pageHeight) * pageHeight;

    /// <summary>
    /// Where a box with a height of its own ends in the document, having that height on all its pages
    /// together.
    /// </summary>
    /// <param name="y">Where it begins.</param>
    /// <param name="bottom">Where it would end if it were all on one page.</param>
    /// <param name="under">How much further down than that it goes on the page it ends on.</param>
    public float Reach(float y, float bottom, out float under)
    {
        under = 0;

        if (IsHeld ||
            pages.Count == 1 ||
            Page(y) is var page &&
            page == pages.Count - 1)
        {
            return bottom;
        }

        var paper = Down(page, y) + bottom - y;
        var end = UpEnd(paper);
        under = Math.Max(0, paper - DownEnd(end));

        return end;
    }

    /// <summary>
    /// How tall the margin box of a float is on paper when it begins at a place there, or null where it goes
    /// to the next page.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It does where nothing in it may be on two pages, and where what it begins with has no room. So does one
    /// that has room itself where its bottom margin has none, but not one that has neither. Measured.
    /// </para>
    /// <para>
    /// One that is broken is taller by what is left empty under its lines, unless it has a height of its own.
    /// </para>
    /// </remarks>
    public float? Extent(LayoutBox box, float paper, float marginTop, float height)
    {
        var start = Start(paper);
        var end = start + pageHeight + tolerance;

        if (IsHeld ||
            paper + height <= end)
        {
            return height;
        }

        var isFirst = paper - start <= tolerance;
        var border = box.BorderBox;
        var offset = paper + marginTop - start;

        if (Paginator.IsWhole(box) ||
            start + offset + border.Height <= end ||
            offset >= pageHeight)
        {
            if (isFirst)
            {
                return height;
            }

            return null;
        }

        var flow = new PageFlow(
            0,
            Paginator.Paginate(box, pageHeight, constrainRuns, border.Y - offset, isApart: true),
            pageHeight);

        if (flow.LocateEnd(border.Y) != flow.Locate(border.Y) &&
            !isFirst)
        {
            return null;
        }

        return flow.Reach(box) - offset + height - border.Height;
    }

    /// <summary>Adds floats that are among the document's own lines.</summary>
    public void Add(FloatContext context) =>
        contexts.Add(context);

    /// <summary>Counts a float, and says that it has pages of its own.</summary>
    public void Add(LayoutBox box)
    {
        Floats++;
        box.IsPaged = !IsHeld;
    }

    /// <summary>
    /// Ends the last pages, and moves every float to where it is then.
    /// </summary>
    public void Settle(LayoutBox root)
    {
        Paginator.Finish(root, pages, kinds, pageHeight, constrainRuns);

        foreach (var context in contexts)
        {
            context.Settle();
        }
    }

    /// <summary>Where each page begins, blank ones included.</summary>
    public List<PageStart> Starts =>
        Paginator.WithBlanks(pages, kinds);

    /// <summary>
    /// How far down the page it begins on something is, where in the document it is at the start of the next.
    /// </summary>
    public float? Foot(float paper)
    {
        var page = (int) MathF.Floor((paper + tolerance) / pageHeight);

        if (page < pages.Count - 1 &&
            Up(page, paper) >= pages[page + 1].Top - tolerance)
        {
            return paper - page * pageHeight;
        }

        return null;
    }
}
