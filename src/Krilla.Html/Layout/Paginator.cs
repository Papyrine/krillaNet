/// <summary>
/// Decides where the laid-out document is cut into pages.
/// </summary>
/// <remarks>
/// <para>
/// The document is laid out as a single column of unbounded height, and then sliced. What a page that ends
/// moves is moved by <see cref="PageEnds"/>, which asks here for one page at a time while the document is laid
/// out. Two things depend on their page and move nothing: a <c>position: fixed</c> box is drawn again through
/// a translate, and a repeating table header takes a band at the top of a continuation page, which shortens
/// the slice.
/// </para>
/// <para>
/// Lines are the unbreakable unit, and a box is one where it asks to be: a table ROW always, and
/// anything carrying <c>break-inside: avoid</c>. Boxes are otherwise not, so a background or
/// border spanning a break is clipped at the page edge and resumes on the next page, which is what
/// paged media does with overflow.
/// </para>
/// <para>
/// A forced break — <c>break-before</c> or <c>break-after</c> — is the one thing here that adds
/// a page rather than choosing where an existing one ends, so the page count no longer follows
/// from the document height alone.
/// </para>
/// </remarks>
static class Paginator
{
    /// <summary>
    /// How far apart two document positions may be and still name the same place.
    /// </summary>
    /// <remarks>
    /// A browser's own unit, 1/64 of a pixel. The bottom of one row and the top of the next are
    /// one position reached by two sums, and in single precision those need not agree exactly.
    /// </remarks>
    public const float Tolerance = 1 / 64f;

    /// <summary>
    /// Where each page's content starts, and what is re-drawn above it.
    /// </summary>
    /// <remarks>
    /// Always at least one entry, at zero, so an empty document still produces one page rather
    /// than none — an empty PDF is not a valid document, and a blank page is the honest render of
    /// blank input.
    /// </remarks>
    /// <param name="root">The document, or a box out of flow that is broken by itself.</param>
    /// <param name="pageHeight">The height of a page's content box.</param>
    /// <param name="constrainRuns">Whether <c>orphans</c> and <c>widows</c> count.</param>
    /// <param name="top">Where the first page begins, which is above a box that does not begin a page.</param>
    /// <param name="isApart">Whether this is a box that is broken by itself.</param>
    /// <param name="isHeld">Whether it is one that is where it is, and so not moved overleaf whole.</param>
    public static List<PageStart> Paginate(
        LayoutBox root,
        float pageHeight,
        bool constrainRuns = false,
        float top = 0,
        bool isApart = false,
        bool isHeld = false)
    {
        var pages = new List<PageStart> {PageStart.At(top)};

        if (pageHeight > 0)
        {
            Finish(root, pages, [BreakKind.Auto], pageHeight, constrainRuns, isApart, isHeld);
        }

        return pages;
    }

    /// <summary>
    /// Goes on from the last page that is known until the document ends.
    /// </summary>
    /// <param name="root">The document, or a box that is broken by itself.</param>
    /// <param name="pages">The pages there are so far, which this adds to.</param>
    /// <param name="kinds">What asked for each to begin, for <see cref="WithBlanks"/>.</param>
    /// <param name="pageHeight">The height of a page's content box.</param>
    /// <param name="constrainRuns">Whether <c>orphans</c> and <c>widows</c> count.</param>
    /// <param name="isApart">Whether this is a box that is broken by itself.</param>
    /// <param name="isHeld">Whether it is one that is where it is, and so not moved overleaf whole.</param>
    public static void Finish(
        LayoutBox root,
        List<PageStart> pages,
        List<BreakKind> kinds,
        float pageHeight,
        bool constrainRuns,
        bool isApart = false,
        bool isHeld = false)
    {
        var units = Unbreakable(root, isHeld);
        var requests = new BreakRequests();
        requests.Read(root);

        var avoided = requests.Avoided();
        // One out of flow is at no place that a page could begin at.
        var isOut = root.Style.Float != FloatKind.None || root.Style.Position is PositionKind.Absolute or PositionKind.Fixed;
        var forced = isApart && isOut ? [] : requests.Forced();
        var positions = forced.Keys.ToList();
        var (headers, footers) = RepeatedGroups(root);

        var documentHeight = isApart ? Depth(root) : DocumentHeight(root, units);

        Trim(pages, kinds, units, pageHeight);

        while (true)
        {
            var top = pages[^1].Top;
            (pages[^1], var end) = Close(pages[^1], units, positions, avoided, footers, pageHeight, constrainRuns);

            var available = pageHeight - pages[^1].Reserved - pages[^1].ReservedBottom;

            // The second half is what a forced break adds. Without it the loop ends as soon as the
            // remaining content fits on one page, and a document asking to start a page is short
            // far more often than not: three boxes totalling 144px on a 1056px page still want two
            // pages if one of them said so.
            if (top + available >= documentHeight &&
                (positions.Count == 0 || positions[^1] <= top))
            {
                return;
            }

            pages.Add(Open(end, headers, pageHeight));
            kinds.Add(forced.GetValueOrDefault(end));
        }
    }

    /// <summary>
    /// Leaves out the pages from the first that begins inside something it cannot, on.
    /// </summary>
    /// <remarks>
    /// What a page was found to begin with can move after that. A marker that is a tall image moves the
    /// words of its item down once all of them are laid out.
    /// </remarks>
    static void Trim(List<PageStart> pages, List<BreakKind> kinds, List<PageUnit> units, float pageHeight)
    {
        var next = 0;

        for (var index = 1; index < pages.Count; index++)
        {
            var top = pages[index].Top;

            for (; next < units.Count && units[next].Bounds.Y < top - Tolerance; next++)
            {
                var bounds = units[next].Bounds;

                if (bounds.Bottom > top + Tolerance &&
                    bounds.Height <= pageHeight)
                {
                    pages.RemoveRange(index, pages.Count - index);
                    kinds.RemoveRange(index, kinds.Count - index);
                    return;
                }
            }
        }
    }

    /// <summary>
    /// The pages of a document with the blank ones.
    /// </summary>
    /// <remarks>
    /// A break that named a sheet gets a blank page inserted whenever the page it landed on
    /// is the wrong parity. The blank page begins where the next does: its slice runs from there to
    /// there, so it holds nothing but the canvas — which is what a blank page in a browser
    /// holds too, and why it repeats no header.
    /// </remarks>
    public static List<PageStart> WithBlanks(List<PageStart> pages, List<BreakKind> kinds)
    {
        var filled = new List<PageStart>();

        for (var index = 0; index < pages.Count; index++)
        {
            if (Misplaced(kinds[index], filled.Count + 1))
            {
                filled.Add(PageStart.At(pages[index].Top));
            }

            filled.Add(pages[index]);
        }

        return filled;
    }

    /// <summary>
    /// Finds where a page ends, and what is drawn again at its foot.
    /// </summary>
    public static (PageStart Page, float End) Close(
        PageStart page,
        List<PageUnit> units,
        List<float> forced,
        Dictionary<float, float> avoided,
        List<RepeatedRows> footers,
        float pageHeight,
        bool constrainRuns)
    {
        // How much of the page is left for document content. One repeating a table header holds less.
        var available = pageHeight - page.Reserved;

        // Where the page would end if nothing were reserved at its foot, which is what decides
        // whether anything IS. The order is not circular: reserving can only move the end
        // earlier, and a table that continued past the later end continues past the earlier
        // one too — so one refinement settles it.
        var end = NextTop(units, forced, avoided, page.Top, available, constrainRuns);
        var feet = FootersAt(footers, page.Top, end, pageHeight);
        var reserved = feet.Sum(_ => _.Band.Height);

        if (reserved > 0)
        {
            end = NextTop(units, forced, avoided, page.Top, available - reserved, constrainRuns);
        }

        // Stamped onto the page that was measured rather than the one about to start, because a
        // footer belongs to the page whose content it follows.
        return (page with {ReservedBottom = reserved, Footers = feet}, end);
    }

    /// <summary>
    /// The page that begins at a position, with what is drawn again above it.
    /// </summary>
    public static PageStart Open(float top, List<RepeatedRows> headers, float pageHeight)
    {
        var repeated = HeadersAt(headers, top, pageHeight);

        return new(top, repeated.Sum(_ => _.Band.Height), repeated, 0, []);
    }

    /// <summary>
    /// How far down the document reaches, which is how many pages it takes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The deepest BOX rather than the root's own edge, and the difference is a trailing margin.
    /// The root's margins do not collapse (CSS 2.1 §8.3.1), so the bottom margin of whatever ended
    /// the document is trapped inside the root's box — <c>body { margin-bottom: 30px }</c> makes
    /// the root thirty pixels taller than anything in it. Measured: a document whose content ends
    /// four pixels short of the sheet and whose root reaches past it prints on ONE page in
    /// Chromium, and used to produce a second, blank one here.
    /// </para>
    /// <para>
    /// A margin is the only thing this drops. An empty box a thousand pixels tall is content and
    /// takes the pages it asks for, which is why the walk is over boxes rather than over ink — and
    /// why a DECLARED height on the root counts, that being the one case where the root's own box
    /// is the deepest thing rather than an artefact of what it contains.
    /// </para>
    /// </remarks>
    static float DocumentHeight(LayoutBox root, List<PageUnit> units)
    {
        var deepest = root.Style.Height.Kind == LengthKind.Absolute ? root.BorderBox.Bottom : Inside(root);

        foreach (var unit in units)
        {
            deepest = Math.Max(deepest, unit.Bounds.Bottom);
        }

        return deepest;
    }

    /// <summary>
    /// How far down a box and what is in it reach, without what is absolute in it.
    /// </summary>
    public static float Depth(LayoutBox box) =>
        Math.Max(box.BorderBox.Bottom, Inside(box));

    static float Inside(LayoutBox box)
    {
        var deepest = 0f;

        foreach (var child in box.Children)
        {
            deepest = Math.Max(deepest, Depth(child));
        }

        foreach (var (floated, _) in box.Floats)
        {
            if (!floated.IsPaged)
            {
                deepest = Math.Max(deepest, Depth(floated));
            }
        }

        foreach (var line in box.Lines)
        {
            foreach (var atomic in line.AllBoxes())
            {
                deepest = Math.Max(deepest, Depth(atomic));
            }
        }

        return deepest;
    }

    /// <summary>The first thing in a box that a page cannot end in, or null when there is none.</summary>
    public static PageUnit? First(LayoutBox box)
    {
        if (Unbreakable(box) is [var first, ..])
        {
            return first;
        }

        return null;
    }

    /// <summary>
    /// Whether nothing in a box comes before the child at an index.
    /// </summary>
    /// <remarks>
    /// That goes for every cell of a row, and for the items of a flex container that begin where it does.
    /// A header that a table repeats is not before its first row either. Measured: no page ends with that
    /// alone.
    /// </remarks>
    public static bool Opens(LayoutBox box, int index)
    {
        if (index == 0)
        {
            return true;
        }

        return box.Style.Display switch
        {
            DisplayKind.TableRow => true,
            DisplayKind.Table => box.Children.Take(index).All(_ => _.Style.Display == DisplayKind.TableHeaderGroup),
            _ => box.Style.IsFlexContainer &&
                 box.Children[index].BorderBox.Y < box.ContentBox.Y + Tolerance
        };
    }

    /// <summary>Whether a table in a box is drawn with its header or its footer on every page.</summary>
    public static bool RepeatsRows(LayoutBox box) =>
        RepeatedGroups(box) is not ([], []);

    /// <summary>
    /// Whether a page cannot end in a box: a row, a picture, and a box that asks for it.
    /// </summary>
    public static bool IsWhole(LayoutBox box) =>
        box.Style.Display == DisplayKind.TableRow ||
        box.Style.BreakInside == BreakKind.Avoid ||
        box.Image is not null;

    /// <summary>
    /// Every table header group that is re-drawn when its table continues onto another page, with
    /// the extent over which it does.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A browser's printer repeats a <c>thead</c> at the top of every page a table continues onto,
    /// and the rest of the table moves down to make room. That is the one feature people expect
    /// from HTML-to-PDF conversion of a long table, and without it page two of a twenty-row report
    /// is a grid of unlabelled columns.
    /// </para>
    /// <para>
    /// A table may carry more than one header group — <see cref="TableGrid"/> renders them all
    /// first, in source order — so this yields each, and the caller sums their heights. Nested
    /// tables give the outer table's header first, by virtue of the walk order, which is the order
    /// they have to be stacked in on the page.
    /// </para>
    /// <para>
    /// <c>tfoot</c> is the same thing reflected, and is collected by the same walk: a band at the
    /// BOTTOM of a page rather than at the top, drawn where the page's content ended rather than
    /// where it began.
    /// </para>
    /// <para>
    /// A table in an ABSOLUTE box is not one of the document's, that box having pages of its own. So its
    /// header takes no room from the text beside it.
    /// </para>
    /// </remarks>
    public static (List<RepeatedRows> Headers, List<RepeatedRows> Footers) RepeatedGroups(LayoutBox root)
    {
        var headers = new List<RepeatedRows>();
        var footers = new List<RepeatedRows>();
        Walk(root);
        return (headers, footers);

        void Walk(LayoutBox box)
        {
            if (box.Style.Display == DisplayKind.Table)
            {
                foreach (var group in box.Children)
                {
                    if (group.BorderBox.Height <= 0)
                    {
                        continue;
                    }

                    if (group.Style.Display == DisplayKind.TableHeaderGroup)
                    {
                        headers.Add(new(group, box, AtFoot: false));
                    }
                    else if (group.Style.Display == DisplayKind.TableFooterGroup)
                    {
                        footers.Add(new(group, box, AtFoot: true));
                    }
                }
            }

            foreach (var child in box.Children)
            {
                if (!child.IsPaged)
                {
                    Walk(child);
                }
            }

            // A table inside a float or an inline-block is still a table, and the walk that finds
            // its rows for `Unbreakable` reaches it through the same three branches.
            foreach (var floated in box.Floats)
            {
                if (!floated.Box.IsPaged)
                {
                    Walk(floated.Box);
                }
            }

            foreach (var line in box.Lines)
            {
                foreach (var atomic in line.AllBoxes())
                {
                    Walk(atomic);
                }
            }
        }
    }

    /// <summary>
    /// The headers a page starting at <paramref name="top"/> has to re-draw.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A header repeats where the page begins after the header has ENDED — so a page that draws any
    /// of it in place does not draw it again — and before the table it belongs to has. Its end
    /// rather than the table's top, which are far apart as soon as the table has a border: a
    /// header that did not fit is itself the row the page begins at, and it is below that top.
    /// </para>
    /// <para>
    /// Bounded at half the page. A header taller than that would turn a continuation page into
    /// mostly header, and a header taller than the page itself would leave nothing for the slice
    /// to advance through, so the page count would grow with the document rather than with its
    /// height. A browser stops repeating for the same reason.
    /// </para>
    /// </remarks>
    static List<RepeatedRows> HeadersAt(List<RepeatedRows> headers, float top, float pageHeight)
    {
        var repeated = new List<RepeatedRows>();
        var height = 0f;

        foreach (var header in headers)
        {
            var band = header.Band;

            if (top < header.Group.BorderBox.Bottom - Tolerance ||
                top >= header.TableBottom ||
                height + band.Height > pageHeight / 2)
            {
                continue;
            }

            repeated.Add(header);
            height += band.Height;
        }

        return repeated;
    }

    /// <summary>
    /// The footers a page running from <paramref name="top"/> to <paramref name="end"/> has to
    /// re-draw.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The header's rule reflected. A footer repeats where the table has BEGUN by the time the page
    /// ends and the group's own band has not — so the page the group was laid out on draws it in
    /// place and no other does, and a page beginning past the table carries nothing.
    /// </para>
    /// <para>
    /// Bounded at half the page, for the reason the header is: a band taller than that would turn a
    /// continuation page into mostly footer, and one taller than the page would leave nothing for
    /// the slice to advance through.
    /// </para>
    /// </remarks>
    static List<RepeatedRows> FootersAt(
        List<RepeatedRows> footers,
        float top,
        float end,
        float pageHeight)
    {
        var repeated = new List<RepeatedRows>();
        var height = 0f;

        foreach (var footer in footers)
        {
            var band = footer.Band;

            if (footer.TableTop >= end ||
                end >= band.Bottom ||
                footer.TableBottom <= top ||
                height + band.Height > pageHeight / 2)
            {
                continue;
            }

            repeated.Add(footer);
            height += band.Height;
        }

        return repeated;
    }

    /// <summary>
    /// Whether a page of this number is the wrong sheet for the break that started it.
    /// </summary>
    /// <remarks>
    /// Page one is a RIGHT-hand sheet, which is the convention for a left-to-right book and what
    /// CSS's <c>recto</c> means — so odd pages are right-hand and even ones left. A break asking
    /// for the sheet it already landed on inserts nothing.
    /// </remarks>
    static bool Misplaced(BreakKind kind, int pageNumber) =>
        kind switch
        {
            BreakKind.Recto => pageNumber % 2 == 0,
            BreakKind.Verso => pageNumber % 2 == 1,
            _ => false
        };

    /// <summary>
    /// The document's unbreakable units, in document order: every line box, except that a table
    /// row is one unit and the lines inside it are not.
    /// </summary>
    /// <remarks>
    /// A row moves whole, and so does a box carrying <c>break-inside: avoid</c> — which reaches
    /// this by the same route and inherits the same answer for the case where it does not fit.
    ///
    /// Breaking at a line inside a row instead lands the break below the cell's
    /// top padding, so the row resumes overleaf missing that padding and everything after it on
    /// the page sits high by exactly it — and the sliver of the row above the break is stranded at
    /// the foot of the page before. A browser's printer moves the row, and <c>page/table_break</c>
    /// measures the difference at six pixels.
    ///
    /// A row taller than the page is handled the same way a line taller than the page is, by
    /// <see cref="NextTop"/>: it overflows rather than moving forever.
    ///
    /// What a box begins with takes the box with it, padding, border and all, and so on up for as long as
    /// there is nothing before it. Measured: a page never ends between the top of a box and its first line.
    ///
    /// A float that layout has put on pages has some of its own, and is not one of these.
    ///
    /// An absolute box is not moved, and <paramref name="isHeld"/> is for one. Measured: a row at the top of
    /// it, or a box that asks not to be broken, is broken like anything else. A line and a picture are still
    /// moved out of it, and the box itself is cut where it is a picture.
    /// </remarks>
    /// <param name="root">What to look in.</param>
    /// <param name="isHeld">Whether that stays where it is.</param>
    /// <param name="lead">The top of the outermost box that begins with it, where that is not its own.</param>
    public static List<PageUnit> Unbreakable(LayoutBox root, bool isHeld = false, float? lead = null)
    {
        var units = new List<PageUnit>();
        Walk(root, covered: false, isHeld, lead);
        units.Sort((left, right) => left.Bounds.Y.CompareTo(right.Bounds.Y));
        return units;

        void Walk(LayoutBox box, bool covered, bool isOpening, float? outer)
        {
            // The top of the outermost box that begins with this one, which is where a page begins when what
            // this one begins with has no room.
            float? lead = isOpening ? null : outer ?? box.BorderBox.Y;

            // A row is one by rule, an `avoid` box is one by request, and a replaced element is
            // one because there is nothing inside it to break BETWEEN — but all three are the
            // same thing to the slice: a rectangle that moves whole, rather than a run of lines
            // that move one at a time.
            //
            // The replaced case was invisible until an image grew tall enough to straddle a
            // boundary, which needs one about a page high and no corpus scenario had one. Chrome
            // moves such an image whole to the next page; slicing it instead draws its top on the
            // page before, which `image/svg` caught on its first render. An image taller than a
            // whole page still overflows rather than descending forever, by the same height guard
            // in `NextTop` that a too-tall row relies on.
            //
            // A flex LINE is deliberately NOT one of these, though it looks like a table row and
            // was written as one first. Measured, Chromium fragments a row flex container across a
            // page boundary rather than moving the line whole — CSS Flexbox §11's own rule, its
            // items being broken in parallel — so the ordinary line-based candidates are what
            // agree with it, and `page/flex_break` reads 0.9013 on its second page with the line
            // treated as a unit.
            if (IsWhole(box) &&
                (!isOpening || (box.Image is not null && !ReferenceEquals(box, root))))
            {
                units.Add(new(box.BorderBox, lead));

                // The row's own box stands in for every line under it, including the ones inside
                // a float in a cell: a cell establishes a formatting context, so it grows to
                // contain its floats and the row grows with it.
                covered = true;
            }
            else if (!covered)
            {
                // Each line carries which block generated it and where it sits in that block's
                // run, which is what `orphans` and `widows` need and what a flat sequence of
                // rectangles cannot say. A block of one line is exempt from both by construction:
                // a break can only fall inside a run of two or more.
                for (var index = 0; index < box.Lines.Count; index++)
                {
                    units.Add(new(
                        box.Lines[index].Bounds,
                        index == 0 ? lead : null,
                        new(
                            index,
                            box.Lines.Count,
                            box.Style.Orphans,
                            box.Style.Widows,
                            box.Lines[0].Bounds.Y,
                            box.Lines[^1].Bounds.Bottom,
                            lead,
                            isOpening)));
                }

                // An empty box can be cut anywhere, but not if it begins below the page and only the padding
                // round it does not.
                if (lead < box.BorderBox.Y &&
                    box is {Children: [], Lines: []})
                {
                    units.Add(new(box.BorderBox with {Height = 0}, lead));
                }

                if (box.MarkerImage is {} marker)
                {
                    units.Add(new(marker.Bounds, lead));
                }
            }

            for (var index = 0; index < box.Children.Count; index++)
            {
                if (box.Children[index].IsPaged)
                {
                    continue;
                }

                var opens = Opens(box, index);
                Walk(box.Children[index], covered, isOpening && opens, opens ? lead : null);
            }

            foreach (var floated in box.Floats)
            {
                if (!floated.Box.IsPaged)
                {
                    Walk(floated.Box, covered, isOpening: false, null);
                }
            }
        }
    }

    /// <summary>
    /// Where the page after the one starting at <paramref name="top"/> begins.
    /// </summary>
    /// <remarks>
    /// A forced break inside the page wins outright: it is a request for a page to end here,
    /// rather than a preference about where an unavoidable break falls, so it is taken even though
    /// the page has room left. Only when there is none does a straddling unit decide.
    ///
    /// A straddling unit moves whole to the next page, so the break goes at its top. When nothing
    /// straddles the boundary the break goes at the page edge itself — and that fallback is not a
    /// degenerate case, it is what carries a block taller than the page onto the next one. A tall
    /// <c>div</c> contains no lines at all, so there is no line-based candidate anywhere inside it;
    /// without the fallback the break lands after the whole block and everything between the page
    /// edge and the block's end is simply never drawn.
    /// </remarks>
    static float NextTop(
        List<PageUnit> units,
        List<float> forced,
        Dictionary<float, float> avoided,
        float top,
        float pageHeight,
        bool constrainRuns)
    {
        var chosen = Candidate(units, forced, top, pageHeight, constrainRuns);

        // Where a break asking not to be taken there goes instead. Chained, because the box it
        // moves to may itself be asking — a run of headings each kept with what follows it walks
        // back to the first of them — and bounded by the number of entries, since each step moves
        // strictly earlier and no position repeats.
        //
        // A move that would leave the page holding nothing is refused: `avoid` is a preference and
        // a break has to happen somewhere, so the alternative to taking it here is not taking it
        // at all.
        for (var step = 0; step <= avoided.Count; step++)
        {
            if (!avoided.TryGetValue(chosen, out var earlier) || earlier <= top)
            {
                break;
            }

            chosen = earlier;
        }

        return chosen;
    }

    /// <summary>
    /// Where the page would end with nothing asking otherwise: a forced break if one falls on this
    /// page, else the top of the first unbreakable unit straddling its edge, else the edge itself.
    /// </summary>
    static float Candidate(
        List<PageUnit> units,
        List<float> forced,
        float top,
        float pageHeight,
        bool constrainRuns)
    {
        var limit = top + pageHeight;

        foreach (var position in forced)
        {
            // Behind us, on a page already decided.
            if (position <= top)
            {
                continue;
            }

            // Ascending, so the first one past the boundary means every later one is too, and it
            // belongs to a page this call is not deciding.
            if (position > limit)
            {
                break;
            }

            return position;
        }

        foreach (var unit in units)
        {
            var bounds = unit.Bounds;

            // Units already on this page or an earlier one.
            if (bounds.Y <= top || bounds.Bottom <= limit)
            {
                continue;
            }

            // Beyond the boundary entirely: nothing straddles it, so the page ends at its edge. Only the
            // padding of a box that begins with this can be on the page, and it goes with it.
            if (bounds.Y > limit)
            {
                if (unit.From(top) is var whole &&
                    whole < limit)
                {
                    return whole;
                }

                break;
            }

            // A unit taller than the page is moved to the top of the next one and allowed to
            // overflow from there, which is what a browser does with a picture or a table row that
            // cannot fit on any sheet. Moving it is safe because it starts BELOW this page's top —
            // the loop advances — and a unit already at the top has nowhere better to go, so that
            // one is stepped over and the search continues past it. Without that second half it
            // would move to the top of the next page forever.
            if (bounds.Height > pageHeight &&
                bounds.Y <= top)
            {
                continue;
            }

            if (constrainRuns)
            {
                return Constrained(units, unit, top);
            }

            return unit.From(top);
        }

        return limit;
    }

    /// <summary>
    /// Moves a break earlier when <c>orphans</c> or <c>widows</c> would otherwise be violated.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Reached only under <see cref="HtmlOptions.HonourOrphansAndWidows"/>, which is on by default,
    /// Chromium honouring both. <c>page/orphans_widows</c> measures it.
    /// </para>
    /// <para>
    /// Both properties are counts of LINES either side of the break, so both are answered from the
    /// same two numbers: how many of the block's lines are above the candidate, and how many below.
    /// Too few above breaks <c>orphans</c>, too few below breaks <c>widows</c>, and the fix for
    /// either is the same in kind — move the break earlier, which is the only direction available.
    /// </para>
    /// <para>
    /// Widows is satisfied by moving up to the line that leaves enough below. Orphans cannot be
    /// satisfied that way at all — moving earlier only removes lines from above — so the whole run
    /// goes to the next page. A run too short for both counts keeps its break instead, which
    /// <c>page/break_between_lines</c> measures with a three-line paragraph.
    /// </para>
    /// <para>
    /// A run that goes whole takes its block with it, padding and border too, as a first line does.
    /// </para>
    /// </remarks>
    static float Constrained(List<PageUnit> units, PageUnit unit, float top)
    {
        if (unit.Group is not {} group)
        {
            return unit.From(top);
        }

        var above = group.Index;
        var below = group.Count - group.Index;

        // Nothing of the block is on this page: the break already falls at its start, so neither
        // constraint has anything to say.
        if (above == 0)
        {
            return unit.From(top);
        }

        if (above >= group.Orphans &&
            below >= group.Widows)
        {
            return unit.Bounds.Y;
        }

        // Too few ABOVE. Moving the break earlier only takes more lines off the top, so the whole
        // run has to go overleaf or nothing changes — which is what Chromium does with a paragraph
        // whose natural break would strand a single line at the foot of a page.
        //
        // Guarded against a run that starts at or above the page top, where moving to it would not
        // advance and the loop in `Paginate` would never terminate.
        if (above < group.Orphans)
        {
            if (group.FirstTop > top &&
                !group.IsHeld)
            {
                return From(group.Lead, group.FirstTop, top);
            }

            return unit.Bounds.Y;
        }

        // Too few BELOW, and enough above. The line that leaves exactly `Widows` below it, when
        // that still leaves `Orphans` above — which needs a run long enough to hold both at once.
        var wanted = group.Count - group.Widows;

        if (wanted >= group.Orphans &&
            Line(units, group, wanted) is {} moved &&
            moved > top)
        {
            return moved;
        }

        // Neither can be met: the run is too short to hold both counts, which under the initial
        // 2 and 2 means any paragraph of three lines. The break stays where it fell and the run
        // splits.
        //
        // MEASURED, and the opposite of what this did first. Moving the whole run overleaf is the
        // tidier-looking answer and is what a print engine is often described as doing; Chromium
        // splits, and `page/break_between_lines` holds the reference — two lines above the break
        // and one below, under the initial `widows: 2` that forbids exactly that. A run this short
        // has no arrangement that satisfies both, so honouring one of them by moving the whole
        // paragraph trades a stranded line for a page ending early, which is not obviously better
        // and is not what the browser does.
        return unit.Bounds.Y;
    }

    /// <summary>
    /// The top of one line of a block's run, found by its index.
    /// </summary>
    /// <remarks>
    /// Looked up rather than carried, because the units are sorted by position and a block's lines
    /// are interleaved with everything else at the same depth — a float beside a paragraph puts its
    /// own lines between two of the paragraph's. Matching on the run's extent and the index is what
    /// picks the right one without giving every block an identity of its own.
    /// </remarks>
    static float? Line(List<PageUnit> units, LineGroup group, int index)
    {
        foreach (var unit in units)
        {
            if (unit.Group is {} candidate &&
                candidate.Index == index &&
                candidate.FirstTop == group.FirstTop &&
                candidate.LastBottom == group.LastBottom)
            {
                return unit.Bounds.Y;
            }
        }

        return null;
    }

    /// <summary>
    /// Where a page begins for something at <paramref name="y"/> that goes to the next page: with the box
    /// it begins, unless this page begins there already.
    /// </summary>
    static float From(float? lead, float y, float top)
    {
        if (lead is {} outer &&
            outer > top + Tolerance)
        {
            return outer;
        }

        return y;
    }

    /// <summary>
    /// One thing a page break has to respect: a rectangle, and where it sits in a run of lines.
    /// </summary>
    /// <param name="Bounds">The rectangle a break must not fall inside.</param>
    /// <param name="Lead">The top of the outermost box that begins with it, where one does.</param>
    /// <param name="Group">
    /// Null for a rectangle that moves whole — a table row, or a box carrying
    /// <c>break-inside: avoid</c> — which has no lines either side of it to count.
    /// </param>
    public readonly record struct PageUnit(Rect Bounds, float? Lead, LineGroup? Group = null)
    {
        /// <summary>Where the next page begins if this goes to it from the one at <paramref name="top"/>.</summary>
        public float From(float top) =>
            Paginator.From(Lead, Bounds.Y, top);
    }

    /// <summary>
    /// Where a line sits in the run its block generated, and what that block asks of a break.
    /// </summary>
    /// <param name="Index">Which line of the run this is, from zero.</param>
    /// <param name="Count">How many lines the run holds.</param>
    /// <param name="Orphans">The fewest that may be left above a break.</param>
    /// <param name="Widows">The fewest that may be carried below one.</param>
    /// <param name="FirstTop">
    /// The top of the run's first line, which is where the whole run moves to when neither
    /// constraint can be met. It doubles as half the run's identity, since the units are sorted by
    /// position rather than grouped by block.
    /// </param>
    /// <param name="LastBottom">The bottom of the run's last line, the other half of that identity.</param>
    /// <param name="Lead">The top of the outermost box that begins with the run, where one does.</param>
    /// <param name="IsHeld">Whether the run cannot be moved, being the first thing in an absolute box.</param>
    public readonly record struct LineGroup(
        int Index,
        int Count,
        int Orphans,
        int Widows,
        float FirstTop,
        float LastBottom,
        float? Lead,
        bool IsHeld);
}
