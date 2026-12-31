/// <summary>
/// Paints the laid-out box tree onto a krilla surface.
/// </summary>
/// <remarks>
/// <para>
/// Layout works in CSS pixels and PDF works in points, so every page pushes one scale transform
/// and everything below it is painted in layout units. Doing the conversion once, in the graphics
/// state, is what keeps the painting code free of unit arithmetic — and unit arithmetic scattered
/// across painting code is exactly how a renderer ends up almost right.
/// </para>
/// <para>
/// Paint order follows CSS 2.1 Appendix E as far as the feature set goes, and follows it as
/// PHASES over the whole page rather than as an order within each box: every background and border
/// first, then the floats, then all the inline content, then everything positioned. The
/// distinction is invisible until two boxes overlap and decisive the moment they do — see
/// <see cref="PaintLayer"/>.
/// </para>
/// </remarks>
static class PdfPainter
{
    /// <summary>
    /// Paints what <paramref name="root"/> has on one page.
    /// </summary>
    /// <param name="surface">The page being drawn.</param>
    /// <param name="root">The laid-out tree.</param>
    /// <param name="flows">
    /// Where each page's content starts and ends, and the table headers re-drawn above it.
    /// </param>
    /// <param name="index">Which page this is, from zero.</param>
    /// <param name="content">The page's content box, in layout units.</param>
    /// <param name="paper">The whole page, in points. What the canvas background covers.</param>
    /// <param name="scale">Points per layout unit.</param>
    /// <param name="links">Where each fragment identifier resolves to, or null.</param>
    /// <param name="margins">
    /// The page's <c>@page</c> margin boxes, already laid out in the page's own coordinates, or null
    /// when the document declares none.
    /// </param>
    /// <param name="tags">
    /// Where each span of tagged content is recorded, or null for no structure tree.
    /// </param>
    /// <remarks>
    /// Where the content ends is not the same as the bottom of the page box. A line that straddles the page boundary
    /// is moved WHOLE to the next page by <see cref="Paginator"/>, so the last line on this page
    /// can end well short of the paper. Painting everything down to the paper's edge instead would
    /// draw that line here, clipped in half, and then draw it again in full overleaf.
    /// </remarks>
    public static void Paint(
        Surface surface,
        LayoutBox root,
        PageFlows flows,
        int index,
        Rect content,
        Size paper,
        float scale,
        LinkTargets? links = null,
        List<LayoutBox>? margins = null,
        DocumentTags? tags = null)
    {
        // The canvas, before anything else and outside the transform stack below, because it is
        // measured in page points rather than layout units and covers the margins as well as the
        // content.
        PaintCanvas(
            surface,
            root,
            paper,
            new(0, 0, 0, 0, null, _ => _, tags));

        using var _ = surface.PushTransform(Matrix3x2.CreateScale(scale));

        PaintContent(surface, root, new(flows, index, content, scale), links, tags);

        // OUTSIDE the clip the content is painted through, which is the whole point of a margin
        // box: it sits in the page margin, where nothing in the document can reach. After the
        // content rather than before it, so a running header is never buried by a box that
        // overflows its way — it cannot, being clipped, but the ordering costs nothing and the
        // alternative would have to be reasoned about.
        PaintMargins(surface, margins, scale, tags);
    }

    /// <summary>
    /// Paints the document's own slice of this page, clipped to the content box.
    /// </summary>
    static void PaintContent(
        Surface surface,
        LayoutBox root,
        PageFrame frame,
        LinkTargets? links,
        DocumentTags? tags)
    {
        var content = frame.Content;
        var slice = Slice(frame, root, links, tags);

        // Content is clipped to the page box so a box straddling a break stops at the edge rather
        // than painting over the margin, and so the next page's slice starts clean.
        //
        // To the paper, deliberately, and not to the break: a box the break falls INSIDE is
        // fragmented, and a browser fills the rest of the page with that fragment rather than
        // stopping it where the last line did. `page/multi_page_flow` measures exactly that — its
        // fifth paragraph keeps its background to the bottom edge with a line moved overleaf. The
        // boxes that must not paint here are the ones moved whole, which `Backgrounds` culls by
        // their top edge.
        using var clipPath = PdfPath.Rectangle(
            Rectangle.FromSize(content.X, content.Y, content.Width, content.Height));
        using var _ = surface.PushClip(clipPath);

        // Shift the document so this page's slice lands at the page's content origin, below
        // whatever band the repeated headers take. One transform for the whole page beats
        // offsetting every coordinate at every call site.
        using var __ = surface.PushTransform(Matrix3x2.CreateTranslation(content.X, slice.Shift));

        // The page is the initial stacking context, so everything on it goes down in the order
        // Appendix E gives that one — which is not the order it was declared in. A positioned box
        // belongs to the stacking layer of the page rather than to the flow position of whichever
        // box happened to contain it, and painting one inside its declaring parent buries it under
        // any later sibling; the box it is anchored to is frequently an ancestor of that sibling,
        // so the burial is the normal case rather than a corner one.
        PaintStack(surface, root, slice, collects: true);
    }

    /// <summary>
    /// What is on a page of the flow that <paramref name="box"/> is in.
    /// </summary>
    static PageSlice Slice(PageFrame frame, LayoutBox box, LinkTargets? links, DocumentTags? tags)
    {
        var (flows, index, content, scale) = frame;
        var flow = flows.Of(box);

        // A blank page has nothing on it of what is broken by itself, so that one is past the end of it.
        var (start, pageEnd) = flows.On(flow, index) ?? flow.On(int.MaxValue);
        var pageTop = start.Top;
        var reserved = start.Reserved;

        // How far the document is moved to put this page's slice at the page's content origin, and
        // SNAPPED to a whole pixel.
        //
        // Every rectangle this engine fills is already snapped, but in LAYOUT units — and that only
        // lands on a device pixel if the page's own offset is a whole number of them. It frequently
        // is not: a page begins at an unbreakable unit's top edge, and under `border-collapse` a
        // table row's top edge is half a rule below a whole pixel. Everything on such a page then
        // sits on a half pixel and is drawn antialiased down both sides of every edge, which is a
        // page's worth of soft edges from one fraction. Chromium starts a fragment on a whole
        // device pixel; this is that, applied in the one place a whole page passes through.
        //
        // It was invisible until a table with no header group broke across a page: a repeated
        // header's band is the table's top edge to the group's bottom, which carries the same half
        // pixel and cancels it — so `page/table_header` was already integral and said nothing.
        var shift = Snap(content.Y + reserved - pageTop);

        // Link annotations are queued and applied when the page closes, so they never see the
        // transform stack below and have to be given page coordinates directly. Everything else on
        // this page is painted in layout units through that stack, so the two coordinate spaces
        // coexist and only annotations use this one — through the same shift, or a link would sit
        // half a pixel off the text it names.
        var toPage = (Rect rect) => new Rect(
            (content.X + rect.X) * scale,
            (shift + rect.Y) * scale,
            rect.Width * scale,
            rect.Height * scale);

        // A footer band is placed against the end, which is infinite on the last page — and a page
        // holding no more of a table than its own end has no footer to repeat, so the two never
        // meet. Asserting it here rather than guarding for it keeps the arithmetic honest.
        Debug.Assert(start.Footers.Count == 0 || !float.IsInfinity(pageEnd));

        return new(
            pageTop,
            pageTop + content.Height - reserved,
            pageEnd,
            reserved,
            links,
            toPage,
            tags,
            Repeats(start),
            frame,
            flow,
            shift);
    }

    /// <summary>
    /// Goes on to what is on this page of the flow that <paramref name="box"/> is in, where that is not
    /// the one being painted.
    /// </summary>
    static LayerScope Enter(Surface surface, LayoutBox box, ref PageSlice page)
    {
        if (page.Frame is not {} frame ||
            ReferenceEquals(frame.Flows.Of(box), page.Flow))
        {
            return default;
        }

        var from = page.Shift;
        page = Slice(frame, box, page.Links, page.Tags);

        if (page.Shift == from)
        {
            return default;
        }

        return new(surface.PushTransform(Matrix3x2.CreateTranslation(0, page.Shift - from)));
    }

    /// <summary>A page, and what is the same for everything on it.</summary>
    /// <param name="Flows">What each part of the document is broken over pages with.</param>
    /// <param name="Index">Which page it is, from zero.</param>
    /// <param name="Content">Its content box, in layout units.</param>
    /// <param name="Scale">Points per layout unit.</param>
    sealed record PageFrame(PageFlows Flows, int Index, Rect Content, float Scale);

    /// <summary>
    /// What this page re-draws, or null when it re-draws nothing, which is nearly every page.
    /// </summary>
    /// <remarks>
    /// A repeated header pushes the whole slice down, so what a table's boxes had above the page's
    /// top now lands in the band rather than off the sheet. Most of them ended on the page before
    /// and are culled for it. The ones the break falls INSIDE, a row group with a fill of its own
    /// or a cell spanning rows on both sides, are fragments that resume below the header, and are
    /// what <see cref="PageRepeats.Floors"/> records. The table itself is not among them: its own
    /// background and side borders do run behind its header.
    /// </remarks>
    static PageRepeats? Repeats(PageStart start)
    {
        if (start.Headers.Count == 0 &&
            start.Footers.Count == 0)
        {
            return null;
        }

        var floors = new Dictionary<LayoutBox, float>();
        var floor = start.Top - start.Reserved;

        // Outermost table first, so a nested table's boxes are overwritten with the lower of the
        // two bands they have to clear.
        foreach (var header in start.Headers)
        {
            floor += header.Band.Height;

            foreach (var box in header.Table.Descendants())
            {
                var reach = Reach(box);

                if (!ReferenceEquals(box, header.Table) &&
                    reach.Y < start.Top &&
                    reach.Bottom > start.Top)
                {
                    floors[box] = floor;
                }
            }
        }

        return new(start.Headers, start.Footers, floors);
    }

    /// <summary>
    /// Paints the page's <c>@page</c> margin boxes — its running headers, footers and page number.
    /// </summary>
    /// <remarks>
    /// They are laid out in the page's OWN coordinates rather than the document's, so there is no
    /// translate here and nothing to undo: a box built by <see cref="PageMargins"/> already knows
    /// which strip of the margin it sits in. Its slice is its own extent, which culls nothing and
    /// is what lets the ordinary painting machinery draw it.
    /// </remarks>
    static void PaintMargins(Surface surface, List<LayoutBox>? margins, float scale, DocumentTags? tags)
    {
        if (margins is not {Count: > 0})
        {
            return;
        }

        var toPage = (Rect rect) => new Rect(
            rect.X * scale,
            rect.Y * scale,
            rect.Width * scale,
            rect.Height * scale);

        foreach (var box in margins)
        {
            var slice = new PageSlice(
                box.BorderBox.Y,
                box.BorderBox.Bottom,
                float.PositiveInfinity,
                0,
                null,
                toPage,
                tags);

            // A running header is an artifact by definition: it is not in the document, and its
            // page number differs on every sheet. `Tags` is carried so the artifact span opens at
            // all, and the whole box is inside one so nothing under it records a span of its own.
            using var artifact = Artifact(surface, slice, ArtifactKind.Header);

            PaintStack(surface, box, slice with {Tags = null}, collects: true);
        }
    }

    /// <summary>
    /// Re-draws <paramref name="table"/>'s header and footer in the bands this page reserved for
    /// them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Called with the table's own content rather than once for the page, because the copy belongs
    /// to whatever stacking layer the table does. A positioned table paints after everything in
    /// flow, and so does a table inside a faded or positioned box, so a header drawn with the
    /// page's in-flow content is under the background of the very table it labels. This is also
    /// what fades it with the table and clips it to the same <c>overflow</c>.
    /// </para>
    /// <para>
    /// Each group keeps the x it was laid out at — a browser puts a repeated header at the table's
    /// own left edge rather than at the page's — and is stacked past the one before it, which is
    /// what an outer table's group and a nested one's need.
    /// </para>
    /// <para>
    /// A header goes to the page's own origin and a footer to where the page's content ENDED,
    /// which is the whole of the difference between them: measured, Chromium draws the repeated
    /// footer immediately below the last row that fitted rather than flush with the paper, so the
    /// blank strip a short page leaves is BELOW the footer and not above it.
    /// </para>
    /// <para>
    /// The original box, drawn a second time through a translate. Copying the subtree instead
    /// would be a second thing to keep in step with layout, and the geometry the corpus compares
    /// would then have two answers for one element.
    /// </para>
    /// </remarks>
    static void PaintRepeats(Surface surface, LayoutBox table, PageSlice page)
    {
        if (page.Repeats is not {} repeats)
        {
            return;
        }

        PaintRepeats(surface, table, repeats.Headers, page, page.ToPageOrigin, ArtifactKind.Header);

        // Where the page's content ended, in the document coordinates everything here is drawn in.
        // `End` is the next page's top, so the footer's band begins exactly where the last row on
        // this page left off.
        PaintRepeats(surface, table, repeats.Footers, page, page.End, ArtifactKind.Footer);
    }

    static void PaintRepeats(
        Surface surface,
        LayoutBox table,
        List<RepeatedRows> groups,
        PageSlice page,
        float origin,
        ArtifactKind kind)
    {
        // Counted over every group on the page and not only this table's, since that is what the
        // bands were stacked by.
        var stacked = 0f;

        foreach (var group in groups)
        {
            var band = group.Band;
            var dy = origin + stacked - band.Y;
            stacked += band.Height;

            if (!ReferenceEquals(group.Table, table))
            {
                continue;
            }

            using var moved = surface.PushTransform(Matrix3x2.CreateTranslation(0, dy));

            // A whole artifact, and the slice carries no tags into it, which is what stops the
            // repeat from recording a SECOND span against the same cells. A screen reader meeting
            // both would read the header once per page it continued onto, where the point of the
            // structure tree is that it is read once.
            using var repeated = Artifact(surface, page, kind);

            var slice = page.Repeated(dy, band.Y, band.Bottom) with {Tags = null};

            PaintStack(surface, group.Group, slice, collects: true);
            PaintHeaderLines(surface, group.Table, band);
        }
    }

    /// <summary>
    /// Paints one stacking context: <paramref name="box"/>'s own decoration, the contexts inside
    /// it that sit under its content, its in-flow layer, and then the contexts above.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS 2.1 Appendix E's steps as far as the feature set reaches them. Step 1 is the box's own
    /// background and border, step 2 the negative <c>z-index</c> contexts, steps 3 to 5 the layer
    /// (see <see cref="PaintLayer"/>), and steps 6 and 7 everything left, ordered by
    /// <see cref="Ordered"/>.
    /// </para>
    /// <para>
    /// Step 1 is lifted out of the layer walk here rather than left where every other box's
    /// background is painted, and that lifting is the whole reason this method exists: a negative
    /// context paints UNDER its parent's content and OVER its parent's background, and those two
    /// are one walk until the background is taken out of it. Fusing them is what would make
    /// <c>z-index: -1</c> paint over the background of the very box that declares it, where a
    /// browser hides it behind — the property's most quoted surprise, and the row
    /// <c>position/z_index</c> keeps for it.
    /// </para>
    /// <para>
    /// <paramref name="collects"/> is false for a positioned box that establishes no context of
    /// its own. Its positioned descendants were flattened onto the page by the walk that found it,
    /// so gathering them again here would paint every one of them a second time.
    /// </para>
    /// </remarks>
    static void PaintStack(Surface surface, LayoutBox box, PageSlice page, bool collects, string? owner = null)
    {
        var contexts = Ordered(box, collects, owner);

        // Sorted, so the negative ones are a prefix and one scan finds where they end.
        var above = 0;

        while (above < contexts.Count &&
               contexts[above].Style.StackingOrder < 0)
        {
            above++;
        }

        Decorate(surface, box, page);

        for (var i = 0; i < above; i++)
        {
            PaintContext(surface, contexts[i], page);
        }

        PaintLayer(surface, box, page, decorated: true, owner: owner);

        for (var i = above; i < contexts.Count; i++)
        {
            PaintContext(surface, contexts[i], page);
        }
    }

    /// <summary>
    /// The contexts <paramref name="box"/> paints, in the order Appendix E paints them.
    /// </summary>
    /// <remarks>
    /// By <see cref="ComputedStyle.StackingOrder"/> and then by document order, which is what
    /// settles steps 6 and 7 between them: <c>auto</c> and <c>0</c> share step 6 and fall back to
    /// tree order. Read off <see cref="LayoutBox.Order"/> rather than taken from the walk, which
    /// reaches a box's children, floats, inline-blocks and absolute boxes one list at a time.
    ///
    /// Empty when <paramref name="collects"/> is false, which is the case for a positioned box
    /// that establishes no context: what is inside it belongs to the walk that found it.
    /// </remarks>
    static List<HoistedBox> Ordered(LayoutBox box, bool collects, string? owner)
    {
        if (!collects)
        {
            return [];
        }

        var hoisted = new List<HoistedBox>();
        Hoist(box, null, null, owner, hoisted);

        return hoisted
            .OrderBy(_ => _.Style.StackingOrder)
            .ThenBy(_ => _.Box.Order)
            .ToList();
    }

    /// <summary>
    /// A box painted away from the one that holds it, the clips it takes along, and the element its
    /// text belongs to where it has none of its own.
    /// </summary>
    readonly record struct HoistedBox(LayoutBox Box, ClipChain? Clips, string? Owner)
    {
        public ComputedStyle Style => Box.Style;
    }

    /// <summary>
    /// The boxes clipping something, innermost first.
    /// </summary>
    /// <remarks>
    /// Carried because the painting is not nested the way the boxes are. A clip pushed around a
    /// box's own phases reaches what is painted in them, and a float or a positioned box is not.
    /// </remarks>
    public sealed record ClipChain(LayoutBox Box, ClipChain? Outer)
    {
        /// <summary>What clips the contents of <paramref name="box"/>, itself included.</summary>
        public static ClipChain? Inside(LayoutBox box, ClipChain? outer)
        {
            if (box.ClipsOverflow)
            {
                return new(box, outer);
            }

            return outer;
        }
    }

    /// <summary>Paints something under every clip in a chain.</summary>
    static void Clipped(Surface surface, ClipChain? clips, PageSlice page, Action<PageSlice> paint)
    {
        if (clips is null)
        {
            paint(page);
            return;
        }

        using var moved = Enter(surface, clips.Box, ref page);
        using var _ = Clip(surface, clips.Box);
        Clipped(surface, clips.Outer, page, paint);
    }

    static void PaintContext(Surface surface, HoistedBox hoisted, PageSlice page) =>
        Clipped(
            surface,
            hoisted.Clips,
            page,
            inner =>
            {
                using var _ = Enter(surface, hoisted.Box, ref inner);
                PaintContext(surface, hoisted.Box, inner, hoisted.Owner);
            });

    /// <summary>
    /// Paints one hoisted box, and anything that establishes a context inside it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The recursion through <see cref="PaintStack"/> is what keeps a stacking context's contents
    /// INSIDE it. A positioned box is flattened to the page, which is Appendix E's rule and what
    /// <see cref="Hoist"/> does; a box establishing a context is not, because everything under it
    /// has to be composited as one group before that group is faded, and because a
    /// <c>z-index</c> inside it is measured against its siblings rather than against the page —
    /// which is what stops a descendant at <c>z-index: 100</c> climbing over a context its parent
    /// sits below.
    /// </para>
    /// <para>
    /// The fade wraps both, so a positioned descendant of a faded box is inside the group.
    /// </para>
    /// </remarks>
    static void PaintContext(Surface surface, LayoutBox box, PageSlice page, string? owner)
    {
        // A fixed box is anchored to the PAGE rather than to the document, so it is drawn on every
        // one. Everything below here is painted through a translate that has already subtracted
        // this page's top; adding it back lands the box at the same place on every sheet, and
        // makes the whole of the repetition one transform rather than a second walk.
        if (box.Style.RepeatsOnEveryPage)
        {
            var dy = page.ToPageOrigin;

            using var repeated = surface.PushTransform(Matrix3x2.CreateTranslation(0, dy));

            // The window is the whole page's content box rather than what the slice has left of
            // it: a fixed box is laid out against the page, so one anchored to the bottom edge
            // sits below anything a reserved band leaves room for.
            var window = page.Repeated(dy, 0, page.PageHeight);

            // Every sheet after the first is the same content drawn again, so it is an ARTIFACT —
            // the rule a repeated table header already follows, reached here from the other
            // direction. A header is drawn by a path that can suppress tagging wholesale; a fixed
            // box goes through the ordinary walk on every page, so which sheet this is has to be
            // asked. It is asked of the TAGS rather than of the page, because a page index reaches
            // neither this method nor the slice, and the box is one instance laid out once and
            // drawn per sheet in order — so the first sighting is page one by construction.
            //
            // The artifact opens INSIDE the transform, matching `PaintRepeats`, so the span brackets
            // the drawing rather than the state that positions it.
            if (page.Tags is {} seen &&
                !seen.FirstSighting(box))
            {
                using var artifact = Artifact(surface, page);
                using var once = Fade(surface, box);

                PaintStack(surface, box, window with {Tags = null}, collects: true);
                return;
            }

            using var faded = Fade(surface, box);

            PaintStack(surface, box, window, collects: true, owner);
            return;
        }

        using var _ = Fade(surface, box);

        PaintStack(surface, box, page, collects: box.Style.CreatesStackingContext, owner);
    }

    /// <summary>
    /// The transparency group an <c>opacity</c> box paints into, or nothing.
    /// </summary>
    /// <remarks>
    /// Isolated as well as faded. Without the isolation the alpha is applied to each drawing
    /// operation as it goes down rather than to the finished group, so two overlapping fills of
    /// the same colour composite to a darker shade in the overlap — which is exactly the
    /// difference between <c>opacity</c> and an alpha on the colour, and what
    /// <c>block/opacity</c>'s second row measures.
    /// </remarks>
    static LayerScope Fade(Surface surface, LayoutBox box)
    {
        var style = box.Style;

        // The transform goes outermost, so everything the fade covers is drawn through it.
        Layer? transform = style.Transform is {} css
            ? surface.PushTransform(css.Resolve(box.BorderBox))
            : null;

        if (style.Opacity >= 1)
        {
            return new(transform);
        }

        var opened = new LayerScope(transform);

        try
        {
            var isolated = surface.PushIsolated();
            opened = new(isolated, transform);
            return new(surface.PushOpacity(style.Opacity), isolated, transform);
        }
        catch
        {
            // There is a limit to how many layers can be in one another. Left open, these would be
            // what closing the page complains of instead.
            opened.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Collects every box under <paramref name="box"/> that is painted apart from it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Relatively positioned boxes as well as absolute and fixed ones: <c>position: relative</c>
    /// leaves a box in flow, and out of Appendix E's steps 3 and 7 all the same. Includes those
    /// nested inside floats and inside other positioned boxes, which land after their ancestor by
    /// virtue of the walk order.
    /// </para>
    /// <para>
    /// One FLAT list rather than a nested one, which is Appendix E's own rule: a positioned
    /// descendant of a float, or of a positioned box that took no context of its own, belongs to
    /// the PARENT stacking context and is ordered against that context's other children rather
    /// than against its own ancestor. The one thing that stops the walk is a box that DOES
    /// establish a context, whose contents are that context's to order and to composite.
    /// </para>
    /// <para>
    /// A float and an inline-block are collected like any other box. Painting one in its own phase
    /// instead puts a later sibling over it, which is only seen once it has been moved onto one.
    /// </para>
    /// <para>
    /// <paramref name="clips"/> is what clips the box's surroundings, and
    /// <paramref name="anchored"/> what clips the nearest positioned ancestor. An absolute box takes
    /// the second: CSS clips it by its containing block and what is around that, so a static
    /// <c>overflow</c> box on the way there lets it out. A fixed one is anchored to the page and
    /// takes neither.
    /// </para>
    /// </remarks>
    static void Hoist(
        LayoutBox box,
        ClipChain? clips,
        ClipChain? anchored,
        string? owner,
        List<HoistedBox> into)
    {
        clips = ClipChain.Inside(box, clips);
        owner = box.Selector ?? owner;

        if (box.Style.IsPositioned)
        {
            anchored = clips;
        }

        foreach (var inline in box.Apart)
        {
            Visit(inline, clips);
        }

        foreach (var child in box.Children.Where(box.Paints))
        {
            Visit(child, clips);
        }

        foreach (var floated in box.Floats)
        {
            if (box.Paints(floated.Box))
            {
                Visit(floated.Box, clips);
            }
        }

        // An inline-block hangs off a line rather than off Children.
        foreach (var line in box.Lines)
        {
            foreach (var atomic in line.Boxes)
            {
                Visit(atomic, clips);
            }
        }

        // An absolute box hangs off the box that DECLARED it, so this is where nearly every one of
        // them is met.
        foreach (var entry in box.Positioned)
        {
            if (box.Paints(entry.Box))
            {
                Visit(entry.Box, entry.Box.Style.Position == PositionKind.Fixed ? null : anchored);
            }
        }

        void Visit(LayoutBox inner, ClipChain? around)
        {
            if (inner.Style.PaintsApart)
            {
                into.Add(new(inner, around, owner));

                // Not descended into when it establishes a context: whatever is positioned inside
                // it belongs to that context and is collected by the walk over it instead. Doing
                // both paints it twice, the second time with its level compared against the page's
                // rather than against its siblings'. `position/z_index`'s last two rows found it.
                if (inner.Style.CreatesStackingContext)
                {
                    return;
                }
            }

            Hoist(inner, around, anchored, owner, into);
        }
    }

    /// <summary>
    /// Fills the whole page with the background that propagates to the canvas.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS 2.1 §14.2: the root element's background is not painted on the root box, it is handed
    /// to the canvas and covers the entire surface — margins, and every part of the page the root
    /// box does not reach. A document whose content stops halfway down still has a coloured page
    /// below it.
    /// </para>
    /// <para>
    /// When the root has no background of its own, <c>body</c>'s is taken instead and body then
    /// paints none. That transfer is what makes <c>body { background: … }</c> colour a whole page,
    /// which is how nearly every real document sets its background.
    /// </para>
    /// <para>
    /// Nothing in the corpus caught this for a long time, because <c>Inputs/reset.css</c> paints
    /// the root white and the page under it was white already. Acid1 found it in one render.
    /// </para>
    /// </remarks>
    static void PaintCanvas(Surface surface, LayoutBox root, Size page, PageSlice slice)
    {
        if (CanvasBackground(root) is not {} color)
        {
            return;
        }

        var bounds = Rectangle.FromSize(0, 0, page.Width, page.Height);

        using var _ = Artifact(surface, slice, ArtifactKind.Page, bounds);

        // The root box then paints this colour again over its own area, which is left alone: a
        // Color here is opaque by construction — Rgb, Gray and Cmyk, with no alpha — so the second
        // fill is provably identical to the first rather than merely close to it.
        surface.FillRectangle(bounds, color);
    }

    /// <summary>
    /// The colour the canvas takes, from the root or else from <c>body</c>.
    /// </summary>
    static Color? CanvasBackground(LayoutBox root) =>
        root.Style.BackgroundColor ?? Body(root)?.Style.BackgroundColor;

    /// <summary>
    /// The <c>body</c> box, whose background propagates when the root has none.
    /// </summary>
    static LayoutBox? Body(LayoutBox root) =>
        root.Children.FirstOrDefault(
            _ => _.Element?.LocalName.Equals("body", StringComparison.OrdinalIgnoreCase) == true);

    /// <summary>
    /// Paints <paramref name="root"/> and its in-flow subtree as one layer, in the order CSS 2.1
    /// Appendix E gives: every background and border first, then the floats, then all the inline
    /// content.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The phases are GLOBAL over the layer rather than applied box by box, and the difference is
    /// the whole point of the method. Painting each box's background immediately before its own
    /// lines is right until something overflows, at which point a later sibling's background
    /// covers an earlier sibling's text — a browser puts the text on top, because every background
    /// in the layer goes down before any content does. `block/overflow_paint` measures it.
    /// </para>
    /// <para>
    /// Called again for each float and each positioned box, which Appendix E paints as though they
    /// established stacking contexts. Their positioned descendants do not come with them: those
    /// belong to the parent context, which is why <see cref="Hoist"/> flattens the whole page into
    /// one list rather than nesting. Nor does a float or an inline-block that is positioned itself,
    /// which is in that list too.
    /// </para>
    /// </remarks>
    static void PaintLayer(
        Surface surface,
        LayoutBox root,
        PageSlice page,
        bool decorated = false,
        string? owner = null)
    {
        Backgrounds(surface, root, page, decorate: !decorated);

        foreach (var (floated, clips, holder) in Floats(root, null, owner))
        {
            if (floated.Style.PaintsApart)
            {
                continue;
            }

            Clipped(
                surface,
                clips,
                page,
                inner =>
                {
                    using var _ = Enter(surface, floated, ref inner);
                    PaintLayer(surface, floated, inner, owner: holder);
                });
        }

        Inlines(surface, root, page, owner);

        var outlines = new List<Outline>();
        Outlined(root, null, page, outlines);

        foreach (var outline in outlines)
        {
            Clipped(surface, outline.Clips, page, inner => PaintOutline(surface, outline, inner));
        }
    }

    /// <summary>
    /// The outlines of a layer that are on a page, those inside another before it.
    /// </summary>
    /// <remarks>
    /// Painted after everything else in the layer, which is step 10 of Appendix E. So an outline is
    /// over the background of whatever comes after its box, and over its text. What is positioned
    /// still covers it.
    /// </remarks>
    static void Outlined(LayoutBox box, ClipChain? clips, PageSlice page, List<Outline> into)
    {
        var inside = ClipChain.Inside(box, clips);

        foreach (var child in InFlow(box))
        {
            Outlined(child, inside, page, into);
        }

        if (box.Lines.Count > 0 &&
            !page.Skip(box))
        {
            var lines = box.Lines.Where(_ => IsOn(page, _)).ToList();

            foreach (var (style, rects) in InlineOutlines.On(box, lines))
            {
                into.Add(new(style, rects, box, lines[0].Bounds, inside));
            }
        }

        if (box.IsInline)
        {
            return;
        }

        var reach = Reach(box);

        // Its own clip is for what is in it, and the outline goes round it.
        if (box.Style is {OutlineWidth: > 0, Visibility: VisibilityKind.Visible} &&
            IsOn(page, box, reach))
        {
            into.Add(new(box.Style, [box.BorderBox], box, reach, clips));
        }
    }

    /// <summary>
    /// Appendix E steps 3 and 4: the backgrounds and borders of a layer's boxes, in tree order.
    /// </summary>
    /// <remarks>
    /// <paramref name="decorate"/> is false when the caller has already painted the top box's own
    /// decoration as step 1, which <see cref="PaintStack"/> does so that a negative <c>z-index</c>
    /// context can be painted between the two.
    /// </remarks>
    static void Backgrounds(Surface surface, LayoutBox box, PageSlice page, bool decorate = true)
    {
        if (page.Skip(box))
        {
            return;
        }

        if (decorate)
        {
            Decorate(surface, box, page);
        }

        // The clip covers the DESCENDANTS and not the box itself: `overflow` clips what overflows
        // a box, and the box's own border and background are drawn to its border edge, which is
        // outside the padding box this clips to.
        using var _ = Clip(surface, box);

        foreach (var child in InFlow(box))
        {
            Backgrounds(surface, child, page);
        }

        // AFTER the subtree, which is where CSS 2.1 Appendix E puts a collapsed table's rules:
        // below every background of the table's own elements comes the whole grid, in one pass.
        // Painting them with the table's own decoration instead puts them under every cell
        // background, and a cell's background reaches the middle of the line — so a header row
        // with a fill of its own erased the rule under it entirely, which is what
        // `page/table_header` found.
        if (box.Style.Visibility == VisibilityKind.Visible)
        {
            PaintCollapsedLines(surface, box, page);
        }
    }

    /// <summary>
    /// One box's own background and borders.
    /// </summary>
    static void Decorate(Surface surface, LayoutBox box, PageSlice page)
    {
        // An inline element's go behind its text, line by line.
        if (box.IsInline)
        {
            return;
        }

        var visible = box.Style.Visibility == VisibilityKind.Visible;
        var reach = Reach(box);

        // A hidden row still has a background behind any cell that is not.
        if (!IsOn(page, box, reach) ||
            (!visible && !IsRow(box)))
        {
            return;
        }

        using var resumed = Resume(surface, box, reach, page);
        using var _ = Artifact(surface, page);

        PaintSurround(surface, OnPaper(box, page), page);
    }

    /// <summary>
    /// A box as it is on a page that it goes on from, or ends on below the last line.
    /// </summary>
    /// <remarks>
    /// It is as far down as the paper then. As it was laid out it ends sooner, where what is left of it
    /// overleaf is less than what the page has left empty.
    /// </remarks>
    static LayoutBox OnPaper(LayoutBox box, PageSlice page)
    {
        var border = box.BorderBox;
        var bottom = border.Bottom;

        if (box.IsRoot ||
            box.GridBox is not null ||
            IsRow(box) ||
            border.Y >= page.End)
        {
            return box;
        }

        if (bottom > page.End + Paginator.Tolerance)
        {
            // Past the end of it, for its lower edge and what is round there to be overleaf.
            bottom = page.Bottom + box.Style.BorderBottom + (box.Style.HasRadius ? border.Width : 0);
        }
        else if (bottom > page.End - Paginator.Tolerance)
        {
            bottom += box.Under;
        }

        if (bottom <= border.Bottom)
        {
            return box;
        }

        var more = bottom - border.Bottom;

        return new()
        {
            Style = box.Style,
            BorderBox = border with {Height = border.Height + more},
            ContentBox = box.ContentBox with {Height = box.ContentBox.Height + more}
        };
    }

    /// <summary>
    /// What goes round the content of a box: its shadows, its background and its border.
    /// </summary>
    /// <remarks>
    /// A background filled out to the edge of a rounded border shows through the pixels the edge half
    /// covers, and Chromium keeps it from there. Under a border that hides it all the way round it fills
    /// only as far as the middle of that border. Under any other it is not rounded at all, and the two are
    /// drawn together inside a clip that is, the outside of the border no more rounded than the background.
    /// </remarks>
    static void PaintSurround(Surface surface, LayoutBox box, PageSlice page)
    {
        var style = box.Style;
        var isRow = IsRow(box);

        // Whatever `background-clip` says, which is about the background alone. A hidden row keeps
        // its shadow, being asked for only where a cell of it shows.
        PaintShadows(surface, style, box.Frame);

        var isTogether =
            style is {HasRadius: true, HasBorder: true, BorderHidesBackground: false} and
                not {BackgroundColor: null, BackgroundImage: null, BackgroundPicture: null} &&
            !isRow;

        using var together = isTogether ? Together(surface, style, box.Frame) : default;

        PaintBackground(surface, box, page, isTogether);

        // A row and a row group have no borders of their own. In a collapsed table theirs are
        // among the rules, and in any other CSS 2.1 §17.6 says they are ignored.
        if (!isRow)
        {
            PaintBorders(surface, style, box.Frame, isTogether);
        }
    }

    /// <summary>A group clipped to the rounded edge of a box.</summary>
    static LayerScope Together(Surface surface, ComputedStyle style, Rect border)
    {
        var clip = Rounded(surface, style, border, Pixels(border));

        try
        {
            return new(surface.PushIsolated(), clip);
        }
        catch
        {
            clip?.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Whether what goes round <paramref name="box"/> is drawn on a page.
    /// </summary>
    /// <remarks>
    /// A box beginning at or after the break was moved WHOLE to the next page and does not appear
    /// on this one at all — which is a different thing from a box the break falls inside, whose
    /// fragment here fills the rest of the page. Hence a test on the top edge rather than a clip
    /// at the break: the clip would truncate the straddling case too, and a browser paints that
    /// one down to the paper.
    ///
    /// Bounding only the lines is what left a table row moved overleaf with a sliver of its cell
    /// backgrounds stranded at the foot of the page before. `page/table_break` measures it.
    ///
    /// And one ENDING at or before this page's top is not on it either, which needs a test only
    /// where a repeated table header pushes the slice down: the row before the break otherwise
    /// shows through the header. `page/header_band` measures that one.
    /// </remarks>
    static bool IsOn(PageSlice page, LayoutBox box, Rect reach) =>
        !page.Skip(box) &&
        !page.Ended(reach) &&
        (reach.Y < page.End || page.Holds(box)) &&
        !Suppressed(box);

    /// <summary>
    /// Whether a line is on a page.
    /// </summary>
    /// <remarks>
    /// Bounded by where the next page starts, not by the paper. A line at or past the break belongs
    /// overleaf and must not be drawn here even though it overlaps this sheet. Nor, under a repeated
    /// header, must the last line of the page before, which ends exactly where this one begins.
    /// </remarks>
    static bool IsOn(PageSlice page, LineBox line) =>
        line.Bounds.Bottom >= page.Top &&
        !page.Ended(line.Bounds) &&
        line.Bounds.Y < page.End;

    /// <summary>
    /// Draws a collapsed table's grid lines, which belong to the table rather than to its cells.
    /// </summary>
    /// <remarks>
    /// One rectangle per line, drawn once. Letting the two boxes either side each paint their own
    /// half seams at any odd width — 3px gives two 1.5px halves meeting on a half pixel, which
    /// antialiases into a visible join down the middle of every line. <c>table/collapse</c> keeps a
    /// 3px table for exactly that reason.
    ///
    /// With the backgrounds and borders, not with the cells' content: a grid line is the table's
    /// own decoration, and a cell whose text overflows should sit over it the way it sits over any
    /// other background.
    /// </remarks>
    static void PaintCollapsedLines(Surface surface, LayoutBox box, PageSlice page)
    {
        if (box.CollapsedLines is not {Count: > 0} lines)
        {
            return;
        }

        using var _ = Artifact(surface, page);

        foreach (var line in lines)
        {
            // Bounded by the page the way every other piece of decoration is. A grid line belongs
            // to the table rather than to a row, so the list spans the whole table and a line
            // outside this page's slice used to be drawn and then clipped away by the page box.
            // That stopped being the same thing once a continuation page could push its content
            // down: a line from the page BEFORE then lands inside the band a repeated header
            // fills, which is where it does not belong.
            var bounds = line.Bounds;

            if (bounds.Bottom <= page.Top ||
                bounds.Y >= page.End)
            {
                continue;
            }

            // A vertical rule that has the crossing runs half a line past the end of its row, so the row
            // above the break reaches onto this page by that much and none of it is culled. In
            // front of a band it is cut to the page's own part instead. A horizontal one is centred
            // on the boundary and is this page's top rule, so it is drawn whole.
            if (page.Reserved > 0 &&
                bounds.Y < page.Top &&
                line.IsUpright)
            {
                bounds = bounds with
                {
                    Y = page.Top,
                    Height = bounds.Bottom - page.Top
                };
            }

            Rule(surface, box.Style, line with
            {
                Bounds = bounds
            });
        }
    }

    /// <summary>One collapsed grid line, at whatever opacity its colour carried.</summary>
    /// <remarks>
    /// <para>
    /// Snapped at each edge like every other rectangle this fills. A row takes a share of its
    /// table's height, so a line can fall anywhere between two pixels.
    /// </para>
    /// <para>
    /// A bevelled one is always in two shades, <c>inset</c> being drawn as a ridge and <c>outset</c> as a
    /// groove, which is what CSS 2.1 §17.6.2 asks for. The odd pixel goes to the first of the two.
    /// </para>
    /// </remarks>
    static void Rule(Surface surface, ComputedStyle table, CollapsedLine line)
    {
        var bounds = Pixels(line.Bounds);
        var thickness = line.IsUpright ? bounds.Width : bounds.Height;

        switch (line.Style)
        {
            case BorderStyleKind.Dashed or BorderStyleKind.Dotted:
                PaintPatternedEdges(surface, AsEdge(table, line, thickness), bounds);
                break;
            case BorderStyleKind.Double when thickness >= 3:
                var part = MathF.Floor((thickness + 1) / 3);
                Band(0, part, line.Color);
                Band(thickness - part, part, line.Color);
                break;
            case BorderStyleKind.Groove or BorderStyleKind.Outset when thickness >= 2:
                Halves(BorderStyleKind.Groove);
                break;
            case BorderStyleKind.Ridge or BorderStyleKind.Inset when thickness >= 2:
                Halves(BorderStyleKind.Ridge);
                break;
            default:
                Band(0, thickness, line.Color);
                break;
        }

        void Halves(BorderStyleKind style)
        {
            var half = MathF.Ceiling(thickness / 2);
            Band(0, half, Bevel.Shade(line.Color, style, near: true, outer: true, current: false));
            Band(half, thickness - half, Bevel.Shade(line.Color, style, near: true, outer: false, current: false));
        }

        void Band(float at, float width, Color color)
        {
            var band = line.IsUpright
                ? Rectangle.FromSize(bounds.X + at, bounds.Y, width, bounds.Height)
                : Rectangle.FromSize(bounds.X, bounds.Y + at, bounds.Width, width);

            using var paint = Krilla.Paint.Solid(color);
            using var path = PdfPath.Rectangle(band);
            surface.SetFill(new Fill(paint, line.Alpha)).DrawPath(path);
        }
    }

    /// <summary>A style with a grid line for its one border, at the top or at the left.</summary>
    static ComputedStyle AsEdge(ComputedStyle table, CollapsedLine line, float thickness)
    {
        var none = table with
        {
            BorderTop = 0,
            BorderRight = 0,
            BorderBottom = 0,
            BorderLeft = 0
        };

        if (line.IsUpright)
        {
            return none with
            {
                BorderLeft = thickness,
                BorderLeftStyle = line.Style,
                BorderLeftColor = line.Color,
                BorderLeftAlpha = line.Alpha
            };
        }

        return none with
        {
            BorderTop = thickness,
            BorderTopStyle = line.Style,
            BorderTopColor = line.Color,
            BorderTopAlpha = line.Alpha
        };
    }

    /// <summary>
    /// The grid lines that belong to a repeated table header, drawn with it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A collapsed table's rules belong to the TABLE, not to the boxes either side of them, so
    /// they are not in the header's own subtree and re-drawing the header alone leaves it as three
    /// unruled cells.
    /// </para>
    /// <para>
    /// Only the lines lying WITHIN the header's band, which takes in the vertical ones between its
    /// cells: those are one per row rather than one down the table. The tolerance is the line's own
    /// thickness, since a rule is centred ON the boundary and so hangs half its width above the
    /// header's top edge.
    /// </para>
    /// </remarks>
    static void PaintHeaderLines(Surface surface, LayoutBox table, Rect band)
    {
        if (table.CollapsedLines is not {Count: > 0} lines)
        {
            return;
        }

        foreach (var line in lines)
        {
            var thickness = Math.Min(line.Bounds.Width, line.Bounds.Height);

            if (line.Bounds.Y < band.Y - thickness ||
                line.Bounds.Bottom > band.Bottom + thickness)
            {
                continue;
            }

            Rule(surface, table.Style, line);
        }
    }

    /// <summary>
    /// Draws the outline, which sits outside the border edge and takes no space.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Its inner edge is the border box grown by <c>outline-offset</c>, and it reaches outward from
    /// there by its own width — measured: a 3px outline at an offset of 4 on a box starting at y=38
    /// paints rows 31 to 33, so the gap is the offset and the ink is entirely outside it.
    /// </para>
    /// <para>
    /// Drawn as one ring rather than four edges, for the reason a uniform border is: two
    /// antialiased edges meeting on a mitre diagonal do not composite to full coverage, and an
    /// outline is uniform by construction — it has one width and one colour on all four sides.
    /// </para>
    /// <para>
    /// Round several rectangles it is as many rings as there are pieces once each has been grown, so two
    /// lines a few pixels apart are joined by an outline wide enough to close the gap.
    /// </para>
    /// </remarks>
    static void PaintOutline(Surface surface, Outline outline, PageSlice page)
    {
        var style = outline.Style;
        var width = style.OutlineWidth;

        if (style.OutlineColor is not {} color)
        {
            return;
        }

        using var resumed = Resume(surface, outline.Box, outline.Reach, page);
        using var _ = Artifact(surface, page);

        var edges = outline.Rects.Select(Pixels).ToArray();
        var radii = RoundedBox.Resolve(style, edges[0]);

        if (edges is [var edge])
        {
            var (x, y) = Offset(edge);

            PaintRing(
                surface,
                radii.Grow(x + width, y + width),
                Grown(edge, width),
                radii.Grow(x, y),
                Grown(edge, 0),
                color,
                style.OutlineAlpha);

            return;
        }

        var radius = radii.TopLeft.X;
        var offset = style.OutlineOffset;
        var bounds = edges.Select(_ => Grown(_, width)).Aggregate(Rect.Union);

        using var outside = new PathBuilder();
        using var inside = new PathBuilder();

        AddRectangle(inside, bounds.X, bounds.Y, bounds.Right, bounds.Bottom, clockwise: true);

        foreach (var contour in Contour.Round(edges.Select(_ => Grown(_, width)).ToArray()))
        {
            contour.Trace(outside, forwards: true, Corner(offset + width), Corner(offset));
            contour.Shrink(width).Trace(inside, forwards: false, Corner(offset), Corner(offset + width));
        }

        // One clip for each edge and a fill of the lot, which is how a browser does it. Filled as a
        // ring instead, a pixel both edges cross comes out a little lighter.
        using var outsidePath = outside.Build();
        using var insidePath = inside.Build();
        using var _1 = surface.PushClip(outsidePath);
        using var _2 = surface.PushClip(insidePath);

        using var builder = new PathBuilder();
        AddRectangle(builder, bounds.X, bounds.Y, bounds.Right, bounds.Bottom, clockwise: true);

        using var path = builder.Build();
        using var paint = Krilla.Paint.Solid(color);
        surface.SetFill(new Fill(paint, style.OutlineAlpha)).DrawPath(path);

        // Rounded by as much more on the outside of the bend as the outline is wide, which at a corner
        // that goes in is the inside of the ring.
        float Corner(float by)
        {
            if (radius <= 0)
            {
                return 0;
            }

            return Math.Max(0, radius + by);
        }

        Rect Grown(Rect rect, float by)
        {
            var (x, y) = Offset(rect);

            return rect.Deflate(-y - by, -x - by, -y - by, -x - by);
        }

        // An offset inwards goes no further than the last whole pixel before the middle, on each axis by
        // itself.
        (float X, float Y) Offset(Rect rect) =>
            (
                Math.Max(style.OutlineOffset, -MathF.Floor(rect.Width / 2)),
                Math.Max(style.OutlineOffset, -MathF.Floor(rect.Height / 2)));
    }

    /// <summary>
    /// Paints what one inline element has on one line: its background and its border.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An inline element generates no box, so there is nothing for the background phase to paint.
    /// Its background belongs to step 7 with the inline content, a rectangle per line. One round the
    /// whole element would be wrong the moment it wrapped, colouring the blank space at the end of one
    /// line and the indent at the start of the next.
    /// </para>
    /// <para>
    /// It is painted whole, ahead of the first words in it. Painted a piece at a time with the words
    /// each piece is behind, a piece covers what the letter before it hangs over by.
    /// </para>
    /// <para>
    /// A fragment that does not carry the element's opening edge loses its two LEFT corners and its
    /// left border, and one that does not carry the closing edge loses the two on the right. The element
    /// did not end where the line did, so nothing is drawn there.
    /// </para>
    /// </remarks>
    static void PaintInlineFragment(Surface surface, InlineFragment fragment)
    {
        var style = fragment.Style;

        if (!fragment.Opening)
        {
            style = style with
            {
                BorderLeft = 0,
                RadiusTopLeft = default,
                RadiusBottomLeft = default
            };
        }

        if (!fragment.Closing)
        {
            style = style with
            {
                BorderRight = 0,
                RadiusTopRight = default,
                RadiusBottomRight = default
            };
        }

        var rect = Pixels(fragment.Bounds);

        if (rect.Width <= 0 || rect.Height <= 0)
        {
            return;
        }

        var radii = RoundedBox.Resolve(style, rect);

        PaintShadows(surface, style, rect, fragment);

        if (style.BackgroundColor is {} background)
        {
            Fill(Krilla.Paint.Solid(background), style.BackgroundAlpha);
        }

        // The gradient's box is the element's whole advance laid end to end, of which this fragment
        // shows one slice. Measured off the fragments rather than off `InlineRamps`, which counts
        // RUNS: a fragment reaches past its first and last run by the element's own padding and
        // border, and anchoring the ramp on the run puts it that far along.
        if (style.BackgroundImage is {} gradient)
        {
            Fill(
                GradientPaint.Create(
                    gradient,
                    rect with {X = rect.X - fragment.Before, Width = fragment.Total},
                    tiles: false));
        }

        if (style.BackgroundPicture is {} picture)
        {
            PaintInlinePicture(surface, fragment, rect, radii, picture);
        }

        foreach (var shadow in style.BoxShadows)
        {
            if (shadow.Inset)
            {
                PaintInsetShadow(surface, style, rect, shadow, fragment);
            }
        }

        PaintInlineBorder(surface, style, rect);

        void Fill(Paint paint, float opacity = 1f)
        {
            using var owned = paint;
            using var builder = new PathBuilder();

            if (radii.IsRounded)
            {
                radii.Trace(builder, rect, clockwise: true);
            }
            else
            {
                AddRectangle(builder, rect.X, rect.Y, rect.Right, rect.Bottom, clockwise: true);
            }

            using var path = builder.Build();
            surface.SetFill(new Fill(owned, opacity)).DrawPath(path);
        }
    }

    /// <summary>
    /// Paints the part of an inline element's background picture that is on one line.
    /// </summary>
    /// <remarks>
    /// The picture is placed in the element's lines laid end to end, as one box as wide as all of them,
    /// and each line shows its own part of that. So one that does not repeat is on the first line alone,
    /// or on the last where it is placed to the right, and one that does goes on after a break where it
    /// had got to. Measured, for every value of the properties that place one.
    /// </remarks>
    static void PaintInlinePicture(Surface surface, InlineFragment fragment, Rect rect, RoundedBox radii, ImageData picture)
    {
        var style = fragment.Style;
        var whole = Pixels(fragment.Bounds with
        {
            X = fragment.Bounds.X - fragment.Before,
            Width = fragment.Total
        });
        var clip = Area(style.BackgroundClip);
        var left = Math.Max(rect.X, clip.X);
        var painted = clip with
        {
            X = left,
            Width = Math.Min(rect.Right, clip.Right) - left
        };

        if (painted.Width <= 0 ||
            painted.Height <= 0)
        {
            return;
        }

        using var rounded = Round();

        PaintBackgroundImage(surface, style, painted, Area(style.BackgroundOrigin), picture);

        Rect Area(BoxArea area)
        {
            if (area == BoxArea.Border)
            {
                return whole;
            }

            var padding = whole.Deflate(style.BorderTop, style.BorderRight, style.BorderBottom, style.BorderLeft);

            if (area == BoxArea.Padding)
            {
                return padding;
            }

            return padding.Deflate(
                style.PaddingTop.Resolve(0),
                style.PaddingRight.Resolve(0),
                style.PaddingBottom.Resolve(0),
                style.PaddingLeft.Resolve(0));
        }

        Layer? Round()
        {
            if (!radii.IsRounded)
            {
                return null;
            }

            using var builder = new PathBuilder();
            radii.Trace(builder, rect, clockwise: true);

            using var path = builder.Build();
            return surface.PushClip(path);
        }
    }

    /// <summary>
    /// An atomic inline image: its background, its border, and the picture inside both.
    /// </summary>
    /// <remarks>
    /// The surround is the whole reason this is not a bare <see cref="PaintImage"/> call. An
    /// <c>&lt;img&gt;</c> in a paragraph is inline-level and takes its full box model, so it can
    /// carry a border the way <c>&lt;img border&gt;</c> asks for one — and the picture then goes
    /// inside that rather than filling the rectangle the line reserved.
    /// </remarks>
    static void PaintInlineImage(Surface surface, InlineImage image, PageSlice page)
    {
        var style = image.Style;

        if (!image.Decorated)
        {
            PaintImage(surface, image.Image, image.Content);
            return;
        }

        var box = new LayoutBox
        {
            Style = style,
            BorderBox = image.Bounds,
            ContentBox = image.Content
        };

        PaintSurround(surface, box, page);
        PaintReplaced(surface, image.Image, image.Bounds, image.Content, style);
    }

    /// <summary>
    /// The border around an inline fragment: one ring where the edges share a colour, and one
    /// mitre sector per edge, cut to that same ring, where they do not.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The ring is the construction a block's uniform border takes, and it is what makes a thick
    /// rounded border read as a ring rather than a tube — the inner corners are the outer radii
    /// less the edge running along them. Where the edges disagree there is no one ring to fill, so
    /// the same two contours become the CLIP and each edge fills its own share of what they
    /// enclose.
    /// </para>
    /// <para>
    /// That share is a sector rather than a band along the side, and the difference is the whole
    /// of what a rounded inner corner needs: part of the ring at a corner lies past the inner
    /// rectangle's corner and still short of the inner ARC, so no band covers it and no clip can
    /// put it back — a clip only takes area away. Splitting instead on the diagonal joining each
    /// outer corner to the inner one beside it reaches it, and is also where a browser divides a
    /// corner between two colours.
    /// </para>
    /// </remarks>
    static void PaintInlineBorder(Surface surface, ComputedStyle style, Rect rect)
    {
        static bool IsSolid(BorderStyleKind kind, float width) =>
            width <= 0 ||
            kind == BorderStyleKind.Solid;

        if (!style.HasBorder)
        {
            return;
        }

        if (!IsSolid(style.BorderTopStyle, style.BorderTop) ||
            !IsSolid(style.BorderRightStyle, style.BorderRight) ||
            !IsSolid(style.BorderBottomStyle, style.BorderBottom) ||
            !IsSolid(style.BorderLeftStyle, style.BorderLeft))
        {
            PaintBorders(surface, style, rect);
            return;
        }

        var innerLeft = Snap(Math.Min(rect.X + style.BorderLeft, rect.Right));
        var innerRight = Snap(Math.Max(rect.Right - style.BorderRight, innerLeft));
        var innerTop = Math.Min(rect.Y + style.BorderTop, rect.Bottom);
        var innerBottom = Math.Max(rect.Bottom - style.BorderBottom, innerTop);

        if (RingColor(style) is {} ring)
        {
            PaintUniformBorder(
                surface,
                style,
                ring.Color,
                ring.Alpha,
                rect,
                innerLeft,
                innerTop,
                innerRight,
                innerBottom);

            return;
        }

        var radii = RoundedBox.Resolve(style, rect);
        var inner = new Rect(innerLeft, innerTop, innerRight - innerLeft, innerBottom - innerTop);

        using var builder = new PathBuilder();
        radii.Trace(builder, rect, clockwise: true);

        // Wound the other way, so the non-zero rule cuts the middle out and the clip is the RING
        // between the two outlines rather than the whole of the outer one. That is what rounds the
        // INNER corner as well as the outer: the deflation is the same one the ring path takes,
        // each radius less the edge running along it. Skipped where the border has swallowed the
        // box whole and there is nothing left to cut.
        if (inner is { Width: > 0, Height: > 0 })
        {
            radii
                .Deflate(style.BorderTop, style.BorderRight, style.BorderBottom, style.BorderLeft)
                .Trace(builder, inner, clockwise: false);
        }

        using var outline = builder.Build();
        using var clip = surface.PushClip(outline);

        // The USED widths, which are the snapped ones on the horizontal pair. Read off the two
        // rectangles rather than off the style, so an edge and the contour it has to meet are
        // derived from the same number.
        var top = inner.Y - rect.Y;
        var right = rect.Right - inner.Right;
        var bottom = rect.Bottom - inner.Bottom;
        var left = inner.X - rect.X;

        // Each edge fills the SECTOR its two mitre diagonals cut out, where it used to fill the
        // axis-aligned band along its side. The band is what a square inner corner allowed and a
        // rounded one does not: part of the ring at a corner lies PAST the inner rectangle's
        // corner and still short of the inner ARC, so no band covers it however the bands are
        // clipped, and the corner came out square whatever the clip said. A sector reaches it,
        // and splitting on the diagonal joining each outer corner to the inner one beside it is
        // also where a browser divides a corner between two colours.
        Sector(
            style.BorderTopColor,
            style.BorderTopAlpha,
            top,
            (rect.X, rect.Y),
            (left, top),
            (rect.Right, rect.Y),
            (-right, top),
            MitreReach(rect.Height - bottom, top, rect.Width, left + right));

        Sector(
            style.BorderBottomColor,
            style.BorderBottomAlpha,
            bottom,
            (rect.X, rect.Bottom),
            (left, -bottom),
            (rect.Right, rect.Bottom),
            (-right, -bottom),
            MitreReach(rect.Height - top, bottom, rect.Width, left + right));

        Sector(
            style.BorderLeftColor,
            style.BorderLeftAlpha,
            left,
            (rect.X, rect.Y),
            (left, top),
            (rect.X, rect.Bottom),
            (left, -bottom),
            MitreReach(rect.Width - right, left, rect.Height, top + bottom));

        Sector(
            style.BorderRightColor,
            style.BorderRightAlpha,
            right,
            (rect.Right, rect.Y),
            (-right, top),
            (rect.Right, rect.Bottom),
            (-right, -bottom),
            MitreReach(rect.Width - left, right, rect.Height, top + bottom));

        // One edge's share of the ring: the quadrilateral from its two OUTER corners, run inward
        // along the diagonal each makes with the inner corner beside it. It starts at the sharp
        // corner of the border box rather than on the rounded outline because the clip is what
        // rounds it, and it runs past the inner outline for the same reason.
        void Sector(
            Color? color,
            float alpha,
            float width,
            (float X, float Y) a,
            (float X, float Y) inwardA,
            (float X, float Y) b,
            (float X, float Y) inwardB,
            float reach)
        {
            if (color is not {} painted || width <= 0)
            {
                return;
            }

            using var wedge = new PathBuilder();
            wedge.MoveTo(a.X, a.Y);
            wedge.LineTo(a.X + inwardA.X * reach, a.Y + inwardA.Y * reach);
            wedge.LineTo(b.X + inwardB.X * reach, b.Y + inwardB.Y * reach);
            wedge.LineTo(b.X, b.Y);
            wedge.Close();

            using var path = wedge.Build();
            using var paint = Krilla.Paint.Solid(painted);
            surface.SetFill(new Fill(paint, alpha)).DrawPath(path);
        }
    }

    /// <summary>
    /// How far along its diagonals one edge's share of a border runs, as a multiple of the distance from
    /// an outer corner to the inner one beside it.
    /// </summary>
    /// <remarks>
    /// Far enough to come to the border across from it, or for the two diagonals to meet, whichever is
    /// first. The first covers all of the edge without reaching the one across the box, and the second
    /// keeps the quadrilateral from folding through itself on a box narrower than its own borders are deep.
    /// </remarks>
    static float MitreReach(float depth, float width, float span, float closing)
    {
        return MathF.Min(Ratio(depth, width), Ratio(span, closing));

        // Guarded because a share faced by no border at all closes on nothing, and is bounded by the
        // box alone.
        static float Ratio(float have, float per)
        {
            if (per <= 0)
            {
                return float.PositiveInfinity;
            }

            return have / per;
        }
    }

    /// <summary>
    /// The colour and opacity an inline fragment's border ring takes, or null when its edges
    /// disagree.
    /// </summary>
    /// <remarks>
    /// Not <see cref="UniformColor"/>, which requires all four edges to be present: a fragment in
    /// the middle of a wrapped element has no left or right border at all, and that is the ordinary
    /// case here rather than a corner one. The sides with no width are skipped instead of failing
    /// the test.
    /// </remarks>
    static (Color Color, float Alpha)? RingColor(ComputedStyle style)
    {
        (float Width, Color? Color, float Alpha)[] sides =
        [
            (style.BorderTop, style.BorderTopColor, style.BorderTopAlpha),
            (style.BorderRight, style.BorderRightColor, style.BorderRightAlpha),
            (style.BorderBottom, style.BorderBottomColor, style.BorderBottomAlpha),
            (style.BorderLeft, style.BorderLeftColor, style.BorderLeftAlpha)
        ];

        Color? found = null;
        var alpha = 1f;

        foreach (var (width, color, sideAlpha) in sides)
        {
            if (width <= 0)
            {
                continue;
            }

            if (color is not {} painted)
            {
                return null;
            }

            if (found is {} already &&
                (already != painted || alpha != sideAlpha))
            {
                return null;
            }

            found = painted;
            alpha = sideAlpha;
        }

        if (found is {} result)
        {
            return (result, alpha);
        }

        return null;
    }

    /// <summary>
    /// Opens a marked-content span for <paramref name="selector"/>, to be closed by disposing the
    /// result.
    /// </summary>
    /// <remarks>
    /// Nothing at all when the caller asked for no structure tree, or when the content has no
    /// element to belong to — generated content and an anonymous box both reach here with no
    /// selector, and neither is something a reader is meant to meet.
    /// </remarks>
    static TagSpan Mark(Surface surface, PageSlice page, string? selector, int order, bool text)
    {
        if (page.Tags is {} tags &&
            selector is {} named)
        {
            return new(surface, tags, SelectorPath.Owner(named), order, text ? surface.BeginText() : surface.BeginContent());
        }

        return default;
    }

    /// <summary>
    /// Opens a span for a list item's MARKER, to be closed by disposing the result.
    /// </summary>
    /// <remarks>
    /// PDF's <c>Lbl</c>, which is content rather than decoration: a reader announcing "3" before an
    /// item is saying which item it is, where announcing "bullet" would only repeat what the list's
    /// own tag already said. So only a counter marker comes through here — a symbol is drawn as a
    /// shape and stays an artifact — and the identifier is recorded apart from the item's own text,
    /// because the two hang from different nodes of the item.
    /// </remarks>
    static TagSpan Label(Surface surface, PageSlice page, string? selector, int order)
    {
        if (page.Tags is {} tags &&
            selector != null)
        {
            return new(surface, tags, selector, order, surface.BeginText(), marker: true);
        }

        return Artifact(surface, page);
    }

    /// <summary>
    /// Opens an ARTIFACT span, to be closed by disposing the result.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Everything a reader is not meant to meet: a background, a border, an outline, a collapsed
    /// table's grid lines, a SYMBOL list marker, a text shadow, and a repeated table header — which
    /// is content, but content already read once on the page before. A COUNTER marker is not among
    /// them; it says which item this is, so it goes through <see cref="Label"/> instead.
    /// </para>
    /// <para>
    /// PDF/UA asks for every operator to be either inside a structure element or inside one of
    /// these, and the difference is not cosmetic: content in neither is content a reader may read
    /// out at a position nobody chose. It is also why the spans are so many and so small — krilla's
    /// marked content does not nest, so a phase that interleaves text with decoration has to open
    /// and close one per piece.
    /// </para>
    /// </remarks>
    static TagSpan Artifact(
        Surface surface,
        PageSlice page,
        ArtifactKind kind = ArtifactKind.Other,
        Rectangle? bounds = null)
    {
        if (page.Tags is null)
        {
            return default;
        }

        return new(surface, null, null, 0, surface.BeginArtifact(kind, bounds));
    }

    /// <summary>One open marked-content span, or nothing.</summary>
    /// <remarks>
    /// A struct so the common case — no tagging — allocates nothing and the <c>using</c> at each
    /// call site costs a branch.
    /// </remarks>
    readonly struct TagSpan(
        Surface? surface,
        DocumentTags? tags,
        string? selector,
        int order,
        TagIdentifier identifier,
        bool marker = false) :
        IDisposable
    {
        public void Dispose()
        {
            if (surface is null)
            {
                return;
            }

            surface.EndTagged();

            if (tags is null)
            {
                // An artifact has no element to belong to and no place in the tree — which is the
                // whole of what makes it an artifact, so its identifier is deliberately dropped.
                return;
            }

            if (marker)
            {
                tags.RecordMarker(selector!, order, identifier);
                return;
            }

            tags.Record(selector!, order, identifier);
        }
    }

    /// <summary>
    /// Rounds to the nearest whole pixel, halves upward.
    /// </summary>
    /// <remarks>
    /// Explicitly halves-up rather than through <see cref="MathF.Round(float)"/>, whose default is
    /// banker's rounding — which would send exactly one edge in a thousand the other way from the
    /// browser and leave a column of colour nobody could account for.
    /// </remarks>
    public static float Snap(float value) =>
        MathF.Floor(value + 0.5f);

    /// <summary>The same rectangle with each of its edges on a whole pixel.</summary>
    static Rect Pixels(Rect rect)
    {
        var left = Snap(rect.X);
        var top = Snap(rect.Y);

        return new(left, top, Snap(rect.Right) - left, Snap(rect.Bottom) - top);
    }

    /// <summary>
    /// The clip an <c>overflow</c> box imposes on its descendants, or nothing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Pushed inside each PHASE rather than once around the box, which is what lets clipping
    /// coexist with Appendix E's global phase order. Each phase visits a box's subtree as one
    /// contiguous stretch of its walk, so a clip pushed for the duration of that stretch covers
    /// exactly the right boxes and nothing else — and the backgrounds of the whole page still go
    /// down before any of its content.
    /// </para>
    /// <para>
    /// The alternative, painting an <c>overflow</c> box's subtree as one unit under a single clip,
    /// is what a stacking context would do and this is not one. It would put the box's text down
    /// during the background phase, where a later sibling's background could cover it — which is
    /// the defect <c>block/overflow_paint</c> exists to catch.
    /// </para>
    /// <para>
    /// To the padding box, per CSS 2.1 §11.1.1, so a box with padding shows its content inside the
    /// padding and clips at the inner edge of its border.
    /// </para>
    /// </remarks>
    static LayerScope Clip(Surface surface, LayoutBox box)
    {
        var style = box.Style;

        // An `<hr>` is one of these with nothing in it to clip.
        if (!box.ClipsOverflow ||
            (box is {Lines: [], Image: null, Marker: null} && !box.Descendants().Skip(1).Any()))
        {
            return default;
        }

        // The padding box, per CSS 2.1 section 11.1.1: the border box inset by the border alone,
        // so a box with padding shows its content inside that padding and clips at the inner edge
        // of the border rather than at the content edge.
        var padding = box.BorderBox.Deflate(
            style.BorderTop,
            style.BorderRight,
            style.BorderBottom,
            style.BorderLeft);

        if (Rounded(surface, style, box.BorderBox, Pixels(padding)) is {} rounded)
        {
            return new(rounded);
        }

        using var path = PdfPath.Rectangle(
            Rectangle.FromSize(padding.X, padding.Y, padding.Width, padding.Height));

        return new(surface.PushClip(path));
    }

    /// <summary>
    /// Clips to <paramref name="area"/> inside a box with a <c>border-radius</c>, or to nothing where no
    /// corner of the area is rounded.
    /// </summary>
    /// <remarks>
    /// The border box has the radii as they are declared, and something inside it has what the border and
    /// the padding leave of them. So a picture with a wide enough padding has square corners.
    /// </remarks>
    static Layer? Rounded(Surface surface, ComputedStyle style, Rect border, Rect area)
    {
        if (!style.HasRadius)
        {
            return null;
        }

        var radii = Radii(style, border, area);

        if (!radii.IsRounded)
        {
            return null;
        }

        using var builder = new PathBuilder();
        radii.Trace(builder, area, clockwise: true, CornerCurve.Clipped);

        using var path = builder.Build();
        return surface.PushClip(path);
    }

    /// <summary>What is left of a box's radii at the edge of <paramref name="area"/>, inside it.</summary>
    static RoundedBox Radii(ComputedStyle style, Rect border, Rect area)
    {
        var outer = Pixels(border);

        return RoundedBox
            .Resolve(style, outer)
            .Deflate(area.Y - outer.Y, outer.Right - area.Right, outer.Bottom - area.Bottom, area.X - outer.X);
    }

    /// <summary>
    /// Up to two graphics layers that may not be there, so a caller can <c>using</c> them
    /// unconditionally.
    /// </summary>
    /// <remarks>
    /// <see cref="Layer"/> is a struct, so a nullable one cannot be used in a <c>using</c>
    /// directly. Wrapping it beats the alternative of branching around each phase's whole walk,
    /// which would mean writing every recursion twice.
    ///
    /// Three of them because a faded, transformed box pushes a transform, an isolated group and an
    /// opacity, in that order, and releases them in the other.
    /// </remarks>
    readonly struct LayerScope(Layer? inner, Layer? middle = null, Layer? outer = null) :
        IDisposable
    {
        public void Dispose()
        {
            inner?.Dispose();
            middle?.Dispose();
            outer?.Dispose();
        }
    }

    /// <summary>
    /// Appendix E step 7: the content of a layer's boxes — lines, markers and replaced content —
    /// in tree order.
    /// </summary>
    /// <remarks>
    /// A block-level replaced element's content belongs here rather than with the backgrounds. It
    /// is content, and Appendix E paints it in the same step as the text around it, so an image
    /// hanging out of a short box sits over a later sibling for the same reason that box's text
    /// does.
    /// </remarks>
    static void Inlines(Surface surface, LayoutBox box, PageSlice page, string? owner = null)
    {
        if (page.Skip(box))
        {
            return;
        }

        // A run carries the selector of the innermost INLINE element it sits in, and null when it
        // is the block’s own text, so the block is what a structure tag hangs off. An anonymous
        // block has no element of its own, and its text belongs to whichever ancestor generated it.
        owner = box.Selector ?? owner;

        using var _ = Clip(surface, box);

        if (box.Image is {} replaced &&
            !page.Ended(box.BorderBox) &&
            box.BorderBox.Y < page.End &&
            box.Style.Visibility == VisibilityKind.Visible)
        {
            using var resumed = Resume(surface, box, box.BorderBox, page);
            using var image = Mark(surface, page, box.Selector ?? owner, box.Order, text: false);

            PaintReplaced(surface, replaced, box.BorderBox, box.ContentBox, box.Style);
        }

        if (box.Style.Visibility == VisibilityKind.Visible)
        {
            PaintMarker(surface, box, page.Top, page.End, page);
        }

        // Built before the lines are walked rather than during, because both of the things it
        // answers are properties of a whole element rather than of a run: where a rounded corner
        // goes, and how far along a gradient's ramp a fragment sits. The painter reaches the lines
        // one page at a time, so a fragment on the second page of a long paragraph still has to
        // know what stood before it on the first. Null for a box with no inline element that paints
        // anything, which is almost every box.
        var grouped = InlineFragments.For(box);

        foreach (var line in box.Lines)
        {
            if (!IsOn(page, line))
            {
                continue;
            }

            using var resumed = Resume(surface, box, line.Bounds, page);

            var fragments = grouped?.On(line)?.ToList() ?? [];

            // The piece of text that a run is in, which has one rule under or through all of it.
            var piece = default(TextRun);
            var pieceEnd = -1;

            for (var index = 0; index < line.Runs.Count; index++)
            {
                var run = line.Runs[index];
                PaintFragments(run);

                var startsPiece = index > pieceEnd;

                if (startsPiece)
                {
                    (piece, pieceEnd) = DecorationPainter.Piece(line.Runs, index);
                }

                // Per RUN rather than per box, because `visibility` inherits and a descendant can
                // set it back to `visible` — so one line can hold hidden and visible text at once.
                // A link annotation is still queued for a hidden run: it carries no appearance, so
                // hiding the text does not hide the rectangle in a browser either.
                if (run.Style.Visibility == VisibilityKind.Visible)
                {
                    var drawn = run with {Y = Baseline(line, run)};

                    // Behind the text and in front of its background, which is where CSS puts a
                    // text shadow — over the element's own background and under its glyphs. An
                    // artifact rather than content: it is the same words a second time, and a
                    // reader that read them twice would be reading the shadow.
                    using (Artifact(surface, page))
                    {
                        foreach (var shadow in run.Style.TextShadows)
                        {
                            PaintRun(
                                surface,
                                drawn with
                                {
                                    X = run.X + shadow.OffsetX,
                                    Y = drawn.Y + shadow.OffsetY,
                                    Style = run.Style with
                                    {
                                        Color = shadow.Color,
                                        TextShadows = []
                                    }
                                });
                        }
                    }

                    using (Mark(surface, page, run.Selector ?? owner, run.Order, text: true))
                    {
                        if (startsPiece)
                        {
                            DecorationPainter.Under(surface, line, piece);
                        }

                        PaintRun(surface, drawn);

                        if (index == pieceEnd)
                        {
                            DecorationPainter.Over(surface, line, piece);
                        }
                    }
                }


                PaintLink(surface, run, page, page.ToPage);
            }

            PaintFragments(null);

            foreach (var image in line.Images)
            {
                // A marker image is decoration rather than content: it stands in for a bullet, and
                // the list's own tag already says the item is one.
                using var span = image.Decorated
                    ? Mark(surface, page, image.Selector ?? owner, image.Order, text: false)
                    : Artifact(surface, page);

                PaintInlineImage(surface, image, page);
            }

            // With the image rather than at the end of the layer, for the same reason an inline-block's
            // is: the two are painted whole.
            foreach (var image in line.Images)
            {
                if (image is {Decorated: true, Style: {OutlineWidth: > 0, Visibility: VisibilityKind.Visible}})
                {
                    PaintOutline(surface, new(image.Style, [image.Bounds], box, line.Bounds, null), page);
                }
            }

            // Appendix E step 7.2.1: an inline-block paints as though it established a stacking
            // context, so its whole subtree goes down here as one unit rather than being spread
            // across this layer's phases. Its positioned descendants are the exception, and are
            // collected by `Hoist` into the page's own list, as it is itself when positioned.
            foreach (var atomic in line.Boxes)
            {
                if (atomic.Style.PaintsApart)
                {
                    continue;
                }

                PaintLayer(surface, atomic, page, owner: owner);
            }

            // Those that start before a run, or all that are left. Outermost first, so a highlight inside
            // another comes out on top. One with no text in it goes by where it is, or it would be under
            // what the letter before it hangs over by.
            void PaintFragments(TextRun? before)
            {
                for (var index = 0; index < fragments.Count; index++)
                {
                    var fragment = fragments[index];

                    if (before is {} run &&
                        (fragment.First is {} first
                            ? (first.X, first.Y) != (run.X, run.Y)
                            : fragment.Bounds.X > run.X))
                    {
                        continue;
                    }

                    fragments.RemoveAt(index);
                    index--;

                    // Text can be visible inside an element that is not, and the background is the
                    // element's.
                    if (fragment.Style.Visibility == VisibilityKind.Visible)
                    {
                        using var _ = Artifact(surface, page);

                        PaintInlineFragment(surface, fragment);
                    }
                }
            }
        }

        if (box is {MarkerImage: {} marker, Style.Visibility: VisibilityKind.Visible})
        {
            using (Artifact(surface, page))
            {
                PaintInlineImage(surface, marker, page);
            }
        }

        foreach (var child in InFlow(box))
        {
            Inlines(surface, child, page, owner);
        }

        // A flex item paints the way an inline-block does, all of it at once, so one drawn over
        // another covers its text and its outline too.
        if (box.Style.IsFlexContainer)
        {
            foreach (var item in box.Children.OrderBy(_ => _.Style.Order))
            {
                if (!item.Style.PaintsApart)
                {
                    var inner = page;
                    using var entered = Enter(surface, item, ref inner);
                    PaintLayer(surface, item, inner, owner: owner);
                }
            }
        }

        // Last, so it is over every background and line of the layer the table is in, and under
        // whatever is positioned above that layer, which is where a fixed running header has to
        // stay.
        PaintRepeats(surface, box, page);
    }

    /// <summary>
    /// The clip that keeps a box resuming on this page out of the header repeated above it, or
    /// nothing.
    /// </summary>
    /// <remarks>
    /// Only for what began on an earlier page. A box starting on this one is left alone, since its
    /// outline and its shadow may reach up over the header and do in a browser. Sideways the clip
    /// is as good as unbounded, for the same reason: it is there to cut one edge.
    /// </remarks>
    static LayerScope Resume(Surface surface, LayoutBox box, Rect bounds, PageSlice page)
    {
        if (page.Repeats is not {} repeats ||
            bounds.Y >= page.Top ||
            !repeats.Floors.TryGetValue(box, out var floor))
        {
            return default;
        }

        const float reach = 100_000;

        using var path = PdfPath.Rectangle(
            Rectangle.FromSize(-reach, floor, 2 * reach, page.Bottom - floor));

        return new(surface.PushClip(path));
    }

    /// <summary>
    /// The children a layer's own walks descend into: in flow, and not positioned.
    /// </summary>
    /// <remarks>
    /// A positioned child is in this list in the box tree — <c>position: relative</c> leaves a box
    /// in flow — and out of the layer for painting, because Appendix E's steps 3 and 7 are both
    /// about NON-positioned descendants. <see cref="Hoist"/> collects it instead. A flex item is a
    /// layer of its own, which <see cref="Inlines"/> paints.
    /// </remarks>
    static IEnumerable<LayoutBox> InFlow(LayoutBox box)
    {
        if (box.Style.IsFlexContainer)
        {
            return [];
        }

        return box.Children.Where(_ => !_.Style.PaintsApart && box.Paints(_));
    }

    /// <summary>
    /// Every float in a layer, in tree order, gathered across the whole in-flow subtree rather
    /// than one box at a time.
    /// </summary>
    /// <remarks>
    /// Same reason the backgrounds are gathered globally: a float belongs to the layer, not to the
    /// box that declared it, so it goes down after every background in the layer and before every
    /// line. A float nested inside another one is reached by that float's own layer instead.
    ///
    /// Descendants before the box's own, which is the order the per-box walk this replaced
    /// produced. Two floats settle against each other only when one is too wide to fit and
    /// overflows the other, so no corpus scenario measures their relative order and the safe
    /// choice is the one that changes nothing.
    ///
    /// Each with the clips around it, which its own phase puts it outside of.
    /// </remarks>
    static IEnumerable<HoistedBox> Floats(LayoutBox box, ClipChain? clips, string? owner)
    {
        clips = ClipChain.Inside(box, clips);
        owner = box.Selector ?? owner;

        foreach (var child in InFlow(box))
        {
            foreach (var floated in Floats(child, clips, owner))
            {
                yield return floated;
            }
        }

        foreach (var floated in box.Floats)
        {
            if (box.Paints(floated.Box))
            {
                yield return new(floated.Box, clips, owner);
            }
        }
    }

    /// <summary>
    /// The slice of the document one page shows, and what the painter needs to place a link on it.
    /// </summary>
    /// <param name="Top">Where this page's content starts, in layout units.</param>
    /// <param name="Bottom">The bottom of the paper, in layout units. Used only to cull.</param>
    /// <param name="End">
    /// Where the NEXT page's content starts, which is not the same as <paramref name="Bottom"/>:
    /// a unit straddling the boundary moves whole to the next page, so the last thing on this one
    /// can end well short of the sheet.
    /// </param>
    /// <param name="Reserved">
    /// The band at the top of the page that repeated table headers fill, and that the document
    /// slice is pushed below. Zero for nearly every page.
    /// </param>
    /// <param name="Links">Where each fragment identifier resolves to, or null.</param>
    /// <param name="ToPage">Layout units to page points, for annotations.</param>
    /// <param name="Tags">
    /// Where each span of tagged content is recorded, or null when the caller asked for no
    /// structure tree. Nothing here builds the tree; it only notes which element each span came
    /// from, because the order the painter emits content in is not reading order.
    /// </param>
    /// <param name="Repeats">
    /// The table headers and footers re-drawn on this page, or null for nearly every page.
    /// </param>
    /// <param name="Frame">
    /// The page, or null for what is painted at a place on it and not at one in the document.
    /// </param>
    /// <param name="Flow">What is painted here is broken over pages with this.</param>
    /// <param name="Shift">How far down what is painted here is moved.</param>
    readonly record struct PageSlice(
        float Top,
        float Bottom,
        float End,
        float Reserved,
        LinkTargets? Links,
        Func<Rect, Rect> ToPage,
        DocumentTags? Tags = null,
        PageRepeats? Repeats = null,
        PageFrame? Frame = null,
        PageFlow? Flow = null,
        float Shift = 0)
    {
        /// <summary>
        /// How far a box has to move to go from its position in the document to the same position
        /// on this page.
        /// </summary>
        /// <remarks>
        /// The page's transform stack has already subtracted <see cref="Top"/> and added
        /// <see cref="Reserved"/>, so undoing both is what puts a box at the page's own origin.
        /// Everything drawn per page rather than per document — a fixed box, a repeated header —
        /// starts from this.
        /// </remarks>
        public float ToPageOrigin => Top - Reserved;

        /// <summary>The height of the page's content box, the reserved band included.</summary>
        public float PageHeight => Bottom - Top + Reserved;

        /// <summary>
        /// Whether <paramref name="box"/>'s subtree can be skipped entirely for this page.
        /// </summary>
        /// <remarks>
        /// What keeps a long document's per-page cost proportional to what is on the page. Only
        /// leaves are culled: a box with a height smaller than its content lets that content
        /// overflow and paint outside the border box, so a parent that misses the page says
        /// nothing about where its children are.
        /// </remarks>
        public bool Skip(LayoutBox box) =>
            box.Children.Count == 0 &&
            box.Lines.Count == 0 &&
            box.Floats.Count == 0 &&
            (box.BorderBox.Bottom < Top || box.BorderBox.Y > Bottom);

        /// <summary>
        /// Whether a box begins on this page although all that is in it was moved overleaf.
        /// </summary>
        public bool Holds(LayoutBox box) =>
            Flow?.Held?.Contains(box) == true &&
            box.BorderBox.Y > Top - Paginator.Tolerance &&
            box.BorderBox.Y <= End + Paginator.Tolerance &&
            box.BorderBox.Y < Bottom;

        /// <summary>
        /// Whether something occupying <paramref name="bounds"/> was finished by the page before,
        /// and would show in the band above this one's content.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Ending exactly at the top counts, that being the ordinary case: a page starts where a
        /// row or a line starts, and the one before it ends there.
        /// </para>
        /// <para>
        /// Only where there IS a band. Without one the page's top is the sheet's top and what is
        /// above it is cut off by the paper, except for what hangs out of its own box: an outline,
        /// an offset shadow, the descenders of a line set tighter than its font. Chromium paints
        /// those onto the next sheet, so culling the box they belong to would lose them.
        /// </para>
        /// </remarks>
        public bool Ended(Rect bounds) =>
            Reserved > 0 &&
            bounds.Y < Top &&
            bounds.Bottom <= Top + Paginator.Tolerance;

        /// <summary>
        /// This slice as seen by content drawn at a page-relative position rather than a
        /// document-relative one.
        /// </summary>
        /// <param name="dy">
        /// The translate the caller pushed, which link annotations have to be offset by too —
        /// they never see the transform stack.
        /// </param>
        /// <param name="top">The top of the window such content is culled against.</param>
        /// <param name="bottom">Its bottom.</param>
        /// <remarks>
        /// <para>
        /// A repeated box — a fixed one, or a table header re-drawn at a continuation page's top —
        /// keeps the geometry layout gave it, which is a position on the one page it was laid out
        /// for. The caller paints it through a translate that puts it where this page wants it,
        /// and this moves the window to match: without it every such box is culled on every page
        /// but that one, which is the page nobody notices because it looks right.
        /// </para>
        /// <para>
        /// <see cref="End"/> goes to infinity for the same reason it exists at all — it culls a
        /// box that was moved WHOLE to a later page, and a box drawn again here was moved nowhere.
        /// The same goes for <see cref="Repeats"/>: what is drawn again here repeats nothing itself.
        /// </para>
        /// </remarks>
        public PageSlice Repeated(float dy, float top, float bottom)
        {
            // Copied out before the `with`, because a lambda inside a struct cannot capture
            // `this`.
            var toPage = ToPage;

            return this with
            {
                Top = top,
                Bottom = bottom,
                End = float.PositiveInfinity,
                Reserved = 0,
                ToPage = rect => toPage(rect.Offset(0, dy)),
                Repeats = null,
                Frame = null
            };
        }
    }

    /// <summary>
    /// What one page re-draws, and what has to stay clear of it.
    /// </summary>
    /// <param name="Headers">The table headers re-drawn at the top, outermost table first.</param>
    /// <param name="Footers">The table footers re-drawn at the foot, outermost table first.</param>
    /// <param name="Floors">
    /// The boxes of those tables that began on an earlier page and go on into this one, each with
    /// the document position it resumes at, which is the bottom of its own table's header.
    /// </param>
    sealed record PageRepeats(
        List<RepeatedRows> Headers,
        List<RepeatedRows> Footers,
        Dictionary<LayoutBox, float> Floors);

    static void PaintBackground(Surface surface, LayoutBox box, PageSlice page, bool isClipped)
    {
        var style = box.Style;

        PaintFill(surface, box, page, isClipped);

        // INSET shadows last: they shade the inside of the box, so they go OVER the background and
        // under the border — which is where CSS Backgrounds 3 puts them, and it is what makes an
        // inset shadow read as light falling into the box rather than as part of its fill. Across
        // the whole of a row, its cells having no say in it.
        foreach (var shadow in style.BoxShadows)
        {
            if (shadow.Inset)
            {
                PaintInsetShadow(surface, style, box.Frame, shadow);
            }
        }
    }

    /// <summary>The colour and the image of a box's background.</summary>
    static void PaintFill(Surface surface, LayoutBox box, PageSlice page, bool isClipped)
    {
        var style = box.Style;

        if (style is {BackgroundColor: null, BackgroundImage: null, BackgroundPicture: null})
        {
            return;
        }

        // `background-clip` decides where the whole background may be painted, and defaults to the
        // border box — which is why the strip under a border is painted at all.
        var rect = Area(box, style.BackgroundClip);
        var isRow = IsRow(box);
        var through = Through(box, page);

        if (through is {Count: 0})
        {
            return;
        }

        if (isRow)
        {
            rect = Around(through!);
        }

        if (rect.Width <= 0 || rect.Height <= 0)
        {
            return;
        }

        using var behind = Behind(surface, through, rect);

        // A row has no corners of its own to round, its background being its cells'.
        var isRounded = style.HasRadius && !isRow && !isClipped;
        var shape = Pixels(rect);

        if (isRounded &&
            style is {BackgroundClip: BoxArea.Border, BorderHidesBackground: true})
        {
            // The two lines of a double border are a third of it each, so a half would show between them.
            var part = style.HasDoubleBorder ? 1f / 6 : 1f / 2;

            shape = shape.Deflate(
                style.BorderTop * part,
                style.BorderRight * part,
                style.BorderBottom * part,
                style.BorderLeft * part);
        }

        // The colour first and the image over it: they are two layers of one background rather
        // than alternatives, so a translucent gradient shows the colour through it.
        if (style.BackgroundColor is {} color)
        {
            Fill(Krilla.Paint.Solid(color), style.BackgroundAlpha);
        }

        if (style.BackgroundImage is {} gradient)
        {
            // Sized to the PADDING box, which is `background-origin: padding-box`, and painted out
            // to the border box below — so the two differ exactly when the box has a border, which
            // is also the only time the browser's tiling of the image becomes visible.
            var origin = isRow ? box.Frame : Area(box, style.BackgroundOrigin);

            if (isRow &&
                origin.Height > 0 &&
                rect.Bottom > origin.Bottom + 1)
            {
                // Or when a cell spans out of the bottom of the row the gradient is sized to. The
                // copies are painted one at a time, since only a level or an upright ramp repeats
                // by itself.
                for (var tile = origin; tile.Y < rect.Bottom; tile = tile.Offset(0, origin.Height))
                {
                    using var path = PdfPath.Rectangle(
                        Rectangle.FromSize(rect.X, tile.Y, rect.Width, tile.Height));
                    using var _ = surface.PushClip(path);

                    Fill(GradientPaint.Create(gradient, tile, tiles: false));
                }
            }
            else
            {
                Fill(GradientPaint.Create(gradient, origin, tiles: style.HasBorder));
            }
        }

        if (style.BackgroundPicture is {} picture)
        {
            using var rounded = new LayerScope(isRounded ? Rounded(surface, style, box.Frame, shape) : null);

            PaintBackgroundImage(surface, style, rect, isRow ? box.Frame : Area(box, style.BackgroundOrigin), picture);
        }

        void Fill(Paint paint, float opacity = 1f)
        {
            using var owned = paint;
            var fill = new Fill(owned, opacity);

            // Snapped to whole pixels, because that is what the browser fills: a box from 786.5 to
            // 816.5 is painted over rows 787 to 816, not spread over 31 rows with half coverage at each
            // end. The same construction argument the inline background fill and the background image
            // both record.
            if (!isRounded)
            {
                using var rectangle = PdfPath.Rectangle(
                    Rectangle.FromSize(shape.X, shape.Y, shape.Width, shape.Height));

                surface.SetFill(fill).DrawPath(rectangle);
                return;
            }

            using var builder = new PathBuilder();
            Radii(style, box.Frame, shape).Trace(builder, shape, clockwise: true);

            using var path = builder.Build();
            surface.SetFill(fill).DrawPath(path);
        }
    }

    /// <summary>
    /// The rectangles a background shows through, or null for a box that is its own.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A row's background and a row group's are drawn behind each of their cells rather than across
    /// the row, which CSS 2.1 §17.5.1 leaves to be read either way. Measured in
    /// <c>table/row_backgrounds</c>: a cell spanning rows has its own row's background the whole way
    /// down, the spacing between two cells has none, and what is asked is whether the CELL is
    /// hidden. None at all is what leaves a row with no cell unpainted however tall it is.
    /// </para>
    /// <para>
    /// The padding box in a collapsed table that has had the box painted after its rules, for a cell
    /// as much as for a row or a group, or the background would cover half of each rule around it.
    /// <c>table/collapse_layers</c> measures that.
    /// </para>
    /// </remarks>
    /// <param name="box">The box whose background it is.</param>
    /// <param name="page">The page to leave out what is not on, or null for all of them.</param>
    static List<Rect>? Through(LayoutBox box, PageSlice? page = null)
    {
        if (!IsRow(box) &&
            !box.ClearsRules)
        {
            return null;
        }

        var area = box.ClearsRules ? BoxArea.Padding : BoxArea.Border;
        var cells = new List<Rect>();
        Add(box);

        return cells;

        void Add(LayoutBox part)
        {
            if (part.Style.Display != DisplayKind.TableCell)
            {
                foreach (var child in part.Children)
                {
                    Add(child);
                }

                return;
            }

            if (part.Style.Visibility != VisibilityKind.Visible)
            {
                return;
            }

            var cell = Area(part, area);

            // A long table's group has a rectangle for every cell in it, and is on every page.
            if (page is {} slice &&
                (cell.Bottom < slice.Top - slice.Reserved ||
                 cell.Y > slice.Bottom))
            {
                return;
            }

            var (left, top) = (Snap(cell.X), Snap(cell.Y));

            cells.Add(new(left, top, Snap(cell.Right) - left, Snap(cell.Bottom) - top));
        }
    }

    static bool IsRow(LayoutBox box) =>
        box.Style.Display == DisplayKind.TableRow ||
        box.Style.IsRowGroup;

    /// <summary>
    /// Where a box's own decoration can reach, which for a row takes in a cell spanning out of the
    /// bottom of it.
    /// </summary>
    static Rect Reach(LayoutBox box)
    {
        if (IsRow(box) &&
            Through(box) is {Count: > 0} cells)
        {
            return Around(cells.Append(box.BorderBox));
        }

        return box.BorderBox;
    }

    static Rect Around(IEnumerable<Rect> areas) =>
        areas.Aggregate((left, right) =>
        {
            var (x, y) = (Math.Min(left.X, right.X), Math.Min(left.Y, right.Y));

            return new(x, y, Math.Max(left.Right, right.Right) - x, Math.Max(left.Bottom, right.Bottom) - y);
        });

    /// <summary>
    /// The clip that lets a background show only through <paramref name="areas"/>, or nothing where
    /// they leave no gap in <paramref name="rect"/>, as the cells of an ordinary row do not.
    /// </summary>
    static LayerScope Behind(Surface surface, List<Rect>? areas, Rect rect)
    {
        if (areas is null ||
            Math.Abs(areas.Sum(_ => _.Width * _.Height) - rect.Width * rect.Height) < 0.01f)
        {
            return default;
        }

        using var builder = new PathBuilder();

        foreach (var area in areas)
        {
            builder.AddRectangle(Rectangle.FromSize(area.X, area.Y, area.Width, area.Height));
        }

        using var path = builder.Build();
        return new(surface.PushClip(path));
    }

    /// <summary>
    /// Tiles a raster background image across a box.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Two rectangles are in play and they are not the same one. The image is POSITIONED against
    /// the padding box and PAINTED out to the border box, which is what makes the strip under a
    /// border carry the tail of the previous tile rather than the start of the first — the same
    /// asymmetry a gradient background has, reached from the other direction.
    /// </para>
    /// <para>
    /// A percentage position aligns that fraction of the IMAGE with the same fraction of the box,
    /// so <c>25%</c> on a 64px image in a 200px box puts the tile at 34px rather than at 50. That
    /// is measured, and it is why the position cannot go through the ordinary percentage path: it
    /// resolves against the room left over rather than against the box.
    /// </para>
    /// <para>
    /// The tile count is bounded. A background-size that resolves to a fraction of a pixel would
    /// otherwise ask for hundreds of thousands of draws, and a page that takes a minute to write is
    /// a worse answer than one whose pathological background stops early.
    /// </para>
    /// </remarks>
    static void PaintBackgroundImage(
        Surface surface,
        ComputedStyle style,
        Rect painted,
        Rect origin,
        ImageData image)
    {
        if (image.Width <= 0 || image.Height <= 0)
        {
            return;
        }

        var (width, height) = Rounded(style, origin, image);

        if (width <= 0 || height <= 0)
        {
            return;
        }

        var across = Tiles(
            style.BackgroundRepeatX,
            style.BackgroundPositionX,
            origin.X,
            origin.Width,
            painted.X,
            painted.Right,
            width);

        var down = Tiles(
            style.BackgroundRepeatY,
            style.BackgroundPositionY,
            origin.Y,
            origin.Height,
            painted.Y,
            painted.Bottom,
            height);

        const int most = 512;

        using var clipPath = PdfPath.Rectangle(
            Rectangle.FromSize(painted.X, painted.Y, painted.Width, painted.Height));
        using var clip = surface.PushClip(clipPath);

        for (var row = 0; row < Math.Min(down.Count, most); row++)
        {
            for (var column = 0; column < Math.Min(across.Count, most); column++)
            {
                PaintImage(
                    surface,
                    image,
                    new(
                        across.Start + column * across.Step,
                        down.Start + row * down.Step,
                        width,
                        height));
            }
        }
    }

    /// <summary>
    /// Where the tiles along one axis start, how far apart they sit, and how many there are.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The three repeating values differ only in the step and in where the first tile sits, which
    /// is what lets one walk paint all of them. <c>repeat</c> and <c>round</c> step by the tile and
    /// take their phase from <c>background-position</c>; <c>space</c> steps by the tile plus the
    /// gap it shares out and starts on the positioning area's own edge, the position being ignored
    /// on an axis whose first and last tiles are pinned to the edges.
    /// </para>
    /// <para>
    /// <c>space</c> falls back to <c>no-repeat</c> when fewer than two whole tiles fit, which is
    /// the specification's own rule and Chromium's: with one tile there is no gap to share out, so
    /// the position is honoured again. A tile larger than the area is what makes it visible, and
    /// that is the common case — <c>space</c> is usually written for an image nobody measured
    /// against the box.
    /// </para>
    /// <para>
    /// Each repeating axis is backed up to the last tile that still reaches into the painted area,
    /// so the strip under a border carries the tail of the previous tile rather than starting the
    /// first one there.
    /// </para>
    /// </remarks>
    static (float Start, float Step, int Count) Tiles(
        BackgroundRepeatKind repeat,
        CssLength position,
        float areaStart,
        float areaSize,
        float paintedStart,
        float paintedEnd,
        float tile)
    {
        if (repeat == BackgroundRepeatKind.Space)
        {
            var whole = (int) MathF.Floor(areaSize / tile);

            if (whole > 1)
            {
                var step = tile + (areaSize - whole * tile) / (whole - 1);
                return Repeating(Snap(areaStart), step, paintedStart, paintedEnd);
            }

            repeat = BackgroundRepeatKind.NoRepeat;
        }

        // Snapped, because the browser snaps: `75%` of the 38px left over is 28.5, and Chrome
        // starts the tile on row 29 rather than straddling two rows at half coverage. The same
        // construction argument the inline background fill records.
        var start = Snap(Place(position, areaSize, tile) + areaStart);

        if (repeat == BackgroundRepeatKind.NoRepeat)
        {
            return (start, tile, 1);
        }

        return Repeating(start, tile, paintedStart, paintedEnd);
    }

    static (float Start, float Step, int Count) Repeating(
        float start,
        float step,
        float paintedStart,
        float paintedEnd)
    {
        start -= MathF.Ceiling((start - paintedStart) / step) * step;
        return (start, step, (int) MathF.Ceiling((paintedEnd - start) / step));
    }

    /// <summary>
    /// The size <see cref="TileSize"/> gives, rescaled by whichever axes asked to be rounded.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>round</c> is the one repeat value that changes the image's SIZE rather than only where
    /// its copies go: the tile is scaled so that a whole number of them fills the positioning area
    /// exactly, leaving nothing clipped at the far edge. The count is the NEAREST whole number
    /// rather than the largest that fits, so a tile is as often stretched as squeezed, and it never
    /// falls below one.
    /// </para>
    /// <para>
    /// Rounding ONE axis of an image whose other axis is <c>auto</c> rescales that other axis to
    /// restore the proportions, which is CSS Backgrounds 3 §3.6's third step. Without it a rounded
    /// axis distorts the picture, which is the one thing <c>round</c> is not meant to do while it
    /// has a free axis to spend.
    /// </para>
    /// </remarks>
    static (float Width, float Height) Rounded(ComputedStyle style, Rect origin, ImageData image)
    {
        var (width, height) = TileSize(style, origin, image);

        if (width <= 0 || height <= 0)
        {
            return (width, height);
        }

        var roundX = style.BackgroundRepeatX == BackgroundRepeatKind.Round;
        var roundY = style.BackgroundRepeatY == BackgroundRepeatKind.Round;

        if (!roundX &&
            !roundY)
        {
            return (width, height);
        }

        var ratio = height / width;

        if (roundX)
        {
            width = origin.Width / MathF.Max(1, MathF.Round(origin.Width / width));
        }

        if (roundY)
        {
            height = origin.Height / MathF.Max(1, MathF.Round(origin.Height / height));
        }

        if (roundX &&
            !roundY &&
            style.BackgroundSizeY.Kind == LengthKind.Auto)
        {
            height = width * ratio;
        }
        else if (roundY &&
                 !roundX &&
                 style.BackgroundSizeX.Kind == LengthKind.Auto)
        {
            width = height / ratio;
        }

        return (width, height);
    }

    /// <summary>
    /// Whether <c>empty-cells: hide</c> keeps this box's background and border off the page.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It suppresses the INK and nothing else. The cell keeps its place in the grid and the rows do
    /// not close up, which is what makes the geometry comparison confirm the property by staying
    /// still — and it is the whole difference from <c>display: none</c>.
    /// </para>
    /// <para>
    /// Empty means no box and no line was generated, which is exactly what a cell holding only
    /// white space produces: collapsible white space generates no inline content, so the cell comes
    /// out indistinguishable from one written with nothing in it. Measured, and what Chrome does.
    /// </para>
    /// </remarks>
    static bool Suppressed(LayoutBox box) =>
        box is
        {
            Style:
            {
                Display: DisplayKind.TableCell,
                HideEmptyCells: true
            },
            Children.Count: 0,
            Lines.Count: 0,
            Floats.Count: 0,
            Positioned.Count: 0,
            Image: null
        };

    /// <summary>One of a box's three nested rectangles.</summary>
    static Rect Area(LayoutBox box, BoxArea area)
    {
        var style = box.Style;

        return area switch
        {
            BoxArea.Border => box.Frame,
            BoxArea.Padding => box.Frame.Deflate(
                style.BorderTop,
                style.BorderRight,
                style.BorderBottom,
                style.BorderLeft),
            _ => box.ContentBox
        };
    }

    /// <summary>
    /// How large one tile is, under <c>background-size</c>.
    /// </summary>
    /// <remarks>
    /// <c>auto</c> on one axis of an explicit pair keeps the image's proportions against whatever
    /// the other axis resolved to, which is the same rule a replaced element's auto dimension
    /// follows.
    /// </remarks>
    static (float Width, float Height) TileSize(ComputedStyle style, Rect origin, ImageData image)
    {
        switch (style.BackgroundSize)
        {
            case BackgroundSizing.Cover:
            case BackgroundSizing.Contain:
            {
                // Something with no shape of its own takes the area's.
                if (image.Ratio is null)
                {
                    return (origin.Width, origin.Height);
                }

                var horizontal = origin.Width / image.Width;
                var vertical = origin.Height / image.Height;

                var scale = style.BackgroundSize == BackgroundSizing.Cover
                    ? MathF.Max(horizontal, vertical)
                    : MathF.Min(horizontal, vertical);

                return (image.Width * scale, image.Height * scale);
            }

            case BackgroundSizing.Explicit:
            {
                var width = style.BackgroundSizeX.ResolveOrNull(origin.Width);
                var height = style.BackgroundSizeY.ResolveOrNull(origin.Height);

                var (ownWidth, ownHeight) = image.Within(origin.Width, origin.Height);

                return (
                    width ?? (height is {} h ? h * image.Ratio : null) ?? ownWidth,
                    height ?? (width is {} w ? w / image.Ratio : null) ?? ownHeight);
            }

            default:
                return image.Within(origin.Width, origin.Height);
        }
    }

    /// <summary>
    /// Where one axis of the first tile starts, relative to the positioning area.
    /// </summary>
    /// <remarks>
    /// A percentage resolves against the SLACK — the area less the tile — which is what makes
    /// <c>50%</c> centre the image and <c>100%</c> put its far edge on the area's far edge. An
    /// absolute length is an offset from the near edge, as it reads.
    /// </remarks>
    static float Place(CssLength position, float area, float tile)
    {
        if (position.Kind == LengthKind.Percent)
        {
            return (area - tile) * position.Value / 100f;
        }

        return position.Resolve(area);
    }

    /// <summary>
    /// Paints one INSET box shadow: the sliver of the padding box the offset copy of it leaves
    /// uncovered.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An inset shadow is drawn inside the padding edge rather than the border edge — measured, and
    /// what CSS Backgrounds 3 says: a box with a 4px border and <c>inset 10px 8px</c> starts its
    /// shadow at the inside of that border, not at the box's own edge.
    /// </para>
    /// <para>
    /// With no blur and no spread it is a subtraction: everything, less the padding box moved by the
    /// offset, and clipped to the padding box where it is. A positive offset therefore leaves a band
    /// along the top and the left, which is what makes a box look pressed in.
    /// </para>
    /// <para>
    /// What is filled goes past the clip on every side. Filled up to the padding box and no further, a
    /// rounded edge was antialiased twice, once by the clip and once by the fill, and a faint ring was
    /// left on the sides that have no shadow.
    /// </para>
    /// </remarks>
    /// <param name="surface">What to draw on.</param>
    /// <param name="style">The style of the box.</param>
    /// <param name="border">Its border box.</param>
    /// <param name="shadow">The shadow.</param>
    /// <param name="fragment">
    /// The part of an inline element it is for. There is no shadow at the end of a line that the element
    /// goes on over.
    /// </param>
    static void PaintInsetShadow(
        Surface surface,
        ComputedStyle style,
        Rect border,
        BoxShadow shadow,
        InlineFragment? fragment = null)
    {
        var padding = border.Deflate(style.BorderTop, style.BorderRight, style.BorderBottom, style.BorderLeft);

        if (padding.Width <= 0 || padding.Height <= 0)
        {
            return;
        }

        var radii = RoundedBox
            .Resolve(style, border)
            .Deflate(style.BorderTop, style.BorderRight, style.BorderBottom, style.BorderLeft);

        using var clipBuilder = new PathBuilder();
        Contour(clipBuilder, padding, clockwise: true);
        using var clipPath = clipBuilder.Build();
        using var clip = surface.PushClip(clipPath);

        var hole = Beyond(padding.Offset(shadow.OffsetX, shadow.OffsetY), fragment, Math.Abs(shadow.OffsetX));

        using var builder = new PathBuilder();
        AddRectangle(
            builder,
            Math.Min(padding.X, hole.X) - 1,
            Math.Min(padding.Y, hole.Y) - 1,
            Math.Max(padding.Right, hole.Right) + 1,
            Math.Max(padding.Bottom, hole.Bottom) + 1,
            clockwise: true);
        Contour(builder, hole, clockwise: false);

        using var path = builder.Build();
        using var paint = Krilla.Paint.Solid(shadow.Color);
        surface.SetFill(new Fill(paint, shadow.Alpha)).DrawPath(path);

        void Contour(PathBuilder into, Rect rect, bool clockwise)
        {
            if (radii.IsRounded)
            {
                radii.Trace(into, rect, clockwise);
                return;
            }

            AddRectangle(into, rect.X, rect.Y, rect.Right, rect.Bottom, clockwise);
        }
    }

    /// <summary>
    /// A shadow's rectangle, taken further by <paramref name="by"/> where the element it is cast by goes
    /// on over the end of the line.
    /// </summary>
    static Rect Beyond(Rect cast, InlineFragment? fragment, float by)
    {
        var left = fragment is {Opening: false} ? by : 0;
        var right = fragment is {Closing: false} ? by : 0;

        return cast.Deflate(0, -right, 0, -left);
    }

    /// <summary>
    /// Paints the OUTER box shadows: the border box, moved by each offset, and only the part of it
    /// that falls outside the border box itself.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A shadow is never drawn UNDER the box that casts it, whatever the box is filled with: CSS
    /// Backgrounds 3 §7.1.1 clips it inside the border box, so a box with no background, a
    /// translucent one or a gap in a dashed border shows what is behind the box there and not the
    /// shadow. Drawing the whole rectangle is the same picture only under an opaque box.
    /// </para>
    /// <para>
    /// It keeps the box's corner radii, so a rounded box casts a rounded shadow, and is cut to a
    /// rounded edge as well. The box is snapped to whole pixels before it is moved, as its own
    /// background is, or the two would part along the edge they share.
    /// </para>
    /// <para>
    /// Under an OPAQUE background colour Chromium cuts a pixel further in, so that no seam shows
    /// between the antialiased edge of the one and of the other. It asks about the colour alone:
    /// where <c>background-clip</c> keeps that colour away from the edge, the pixel is there to see.
    /// </para>
    /// <para>
    /// It does neither for an inline element. Where one goes on over the end of a line, its shadow goes
    /// as far as that end and stops there, whichever way it is moved.
    /// </para>
    /// </remarks>
    static void PaintShadows(Surface surface, ComputedStyle style, Rect border, InlineFragment? fragment = null)
    {
        if (border.Width <= 0 || border.Height <= 0)
        {
            return;
        }

        var box = new Rect(
            Snap(border.X),
            Snap(border.Y),
            Snap(border.Right) - Snap(border.X),
            Snap(border.Bottom) - Snap(border.Y));

        var inset = fragment is null && style is {BackgroundColor: not null, BackgroundAlpha: >= 1} ? 1 : 0;

        // Farthest first, so the layer written first ends up on top. `BoxShadows` is already in
        // that order.
        foreach (var shadow in style.BoxShadows)
        {
            if (shadow.Inset)
            {
                continue;
            }

            var cast = Beyond(box.Offset(shadow.OffsetX, shadow.OffsetY), fragment, Math.Abs(shadow.OffsetX));

            // The box as a hole in something that covers everything the shadow could reach.
            using var clipBuilder = new PathBuilder();
            AddRectangle(
                clipBuilder,
                fragment is {Opening: false} ? box.X : Math.Min(box.X, cast.X) - 1,
                Math.Min(box.Y, cast.Y) - 1,
                fragment is {Closing: false} ? box.Right : Math.Max(box.Right, cast.Right) + 1,
                Math.Max(box.Bottom, cast.Bottom) + 1,
                clockwise: true);
            Contour(clipBuilder, box, inset, clockwise: false);
            using var clipPath = clipBuilder.Build();
            using var clip = surface.PushClip(clipPath);

            using var builder = new PathBuilder();
            Contour(builder, cast, 0, clockwise: true);

            using var path = builder.Build();
            using var paint = Krilla.Paint.Solid(shadow.Color);
            surface.SetFill(new Fill(paint, shadow.Alpha)).DrawPath(path);
        }

        void Contour(PathBuilder into, Rect whole, float by, bool clockwise)
        {
            var rect = whole.Deflate(by, by, by, by);

            if (style.HasRadius)
            {
                RoundedBox.Resolve(style, whole).Deflate(by, by, by, by).Trace(into, rect, clockwise);
                return;
            }

            AddRectangle(into, rect.X, rect.Y, rect.Right, rect.Bottom, clockwise);
        }
    }

    /// <summary>
    /// Paints the four border edges, mitred at the corners.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each edge is a trapezium running from its two outer corners to its two inner ones, so
    /// adjacent edges meet along the diagonal between the outer corner and the padding box's
    /// corner rather than overlapping in a square. That diagonal is what CSS specifies and what a
    /// browser draws.
    /// </para>
    /// <para>
    /// The diagonal is invisible whenever the four edges share a colour, however their widths
    /// differ, which is exactly why it is worth being deliberate about: a border of one colour
    /// proves nothing about the corners. <c>block/borders</c> uses four different widths and four
    /// different colours for that reason. A border that does share one colour goes through
    /// <see cref="PaintUniformBorder"/> instead, and has to.
    /// </para>
    /// <para>
    /// The degenerate cases fall out rather than needing to be handled. An edge whose neighbours
    /// are zero wide has its inner corners directly below its outer ones, which is the rectangle
    /// the un-mitred version drew.
    /// </para>
    /// </remarks>
    /// <param name="surface">What to draw on.</param>
    /// <param name="style">The style of the box.</param>
    /// <param name="frame">Its border box.</param>
    /// <param name="isClipped">Whether the outside is rounded already, by a clip.</param>
    static void PaintBorders(Surface surface, ComputedStyle style, Rect frame, bool isClipped = false)
    {
        if (!style.HasBorder)
        {
            return;
        }

        // Snapped at each edge, which everything below derives from — the ring, the mitred
        // trapezia and the patterned edges all measure from this rectangle, and snapping only the
        // inner one would leave a uniform border a fraction of a pixel wider on one side than the
        // other.
        var outer = Pixels(frame);

        // The padding box, which is where all four mitres converge. Clamped so that a border
        // thicker than the box it surrounds collapses to a degenerate inner rectangle rather than
        // an inside-out one.
        //
        // Snapped, the same way a block fill and a background image are, and for the same reason:
        // a browser puts a border edge on a pixel boundary, and a fractional one leaves a column of
        // half-covered pixels the reference does not have. Each EDGE is snapped rather than the
        // width, so a 3px border at x=10.5 stays 3px wide instead of becoming 2 or 4 depending on
        // where it fell — table columns make that case common, being fractional by nature.
        var innerLeft = Snap(Math.Min(outer.X + style.BorderLeft, outer.Right));
        var innerRight = Snap(Math.Max(outer.Right - style.BorderRight, innerLeft));
        var innerTop = Snap(Math.Min(outer.Y + style.BorderTop, outer.Bottom));
        var innerBottom = Snap(Math.Max(outer.Bottom - style.BorderBottom, innerTop));

        // Shared by the ring below and by every band: a band is the same ring taken between two
        // nested rounded rectangles, so the radii are resolved against the border box once.
        var radii = RoundedBox.Resolve(style, outer);

        if (UniformColor(style) is {} uniform &&
            style.PaintsBorderAsRing)
        {
            PaintUniformBorder(
                surface,
                style,
                uniform,
                style.BorderTopAlpha,
                outer,
                innerLeft,
                innerTop,
                innerRight,
                innerBottom,
                isClipped);
            return;
        }

        // Faded as one, or a corner two edges both reach is drawn twice.
        if (style.BorderAlpha is {} shared and < 1)
        {
            using var faded = surface.PushOpacity(shared);
            using var isolated = surface.PushIsolated();
            PaintBorders(surface, style.WithOpaqueBorder(), frame, isClipped);
            return;
        }

        // Every edge that is neither solid nor bevelled, drawn along its own centre line. A browser
        // does not mitre these into their neighbours — dashes and dots run past the corner and a
        // double border's two bands span the whole side — so the trapezium below, whose purpose is
        // to join two colours cleanly on a diagonal, is not what they want.
        PaintPatternedEdges(surface, style, outer);

        Edge(style.BorderTopStyle, style.BorderTop, style.BorderTopColor, style.BorderTopAlpha, Side.Top, style.BorderTopColorIsCurrent);
        Edge(style.BorderBottomStyle, style.BorderBottom, style.BorderBottomColor, style.BorderBottomAlpha, Side.Bottom, style.BorderBottomColorIsCurrent);
        Edge(style.BorderLeftStyle, style.BorderLeft, style.BorderLeftColor, style.BorderLeftAlpha, Side.Left, style.BorderLeftColorIsCurrent);
        Edge(style.BorderRightStyle, style.BorderRight, style.BorderRightColor, style.BorderRightAlpha, Side.Right, style.BorderRightColorIsCurrent);

        void Edge(BorderStyleKind kind, float width, Color? color, float alpha, Side side, bool current)
        {
            if (width <= 0 || color is not {} declared || !Mitred(kind))
            {
                return;
            }

            // The top and left edges are the ones a bevel darkens under `inset`. Nothing else here
            // distinguishes them.
            var near = side is Side.Top or Side.Left;

            // One band for a solid or a single-shade bevel, two for a groove or a ridge — which is
            // Chromium's construction: the outer half of a groove is an `inset` edge and the inner
            // half an `outset` one.
            var bands = kind is BorderStyleKind.Groove or BorderStyleKind.Ridge ? 2 : 1;

            for (var band = 0; band < bands; band++)
            {
                Band(
                    Bevel.Shade(declared, kind, near, outer: band == 0, current),
                    alpha,
                    (float) band / bands,
                    (float) (band + 1) / bands,
                    side);
            }
        }

        // The band between two rectangles nested inside the border box at `from` and `to` of the
        // way in — so 0 to 1 is the whole edge, and the two halves of a groove are 0 to 0.5 and
        // 0.5 to 1. All four sides step inward together, so the mitres still meet on the diagonal.
        void Band(Color color, float alpha, float from, float to, Side side)
        {
            var (aLeft, aTop, aRight, aBottom) = Nested(from);
            var (bLeft, bTop, bRight, bBottom) = Nested(to);

            // A rounded band is the same trapezium, curved. Rather than build the curve into each
            // side's outline - which would mean splitting an arc at the corner diagonal and
            // solving for where two edges of different widths hand over - the trapezium becomes a
            // CLIP and the full ring is drawn through it in this side's colour. The diagonal that
            // bounds the trapezium is exactly where a browser transitions between two adjacent
            // colours, so the split comes out right for free, and the arc is drawn once by the same
            // RoundedBox that draws a uniform border.
            //
            // Square borders keep the polygon path untouched, which is what leaves every existing
            // scenario identical: the clip is only reached when a radius is actually asked for.
            if (radii.IsRounded)
            {
                RoundedBand(color, alpha, from, to, side, (aLeft, aTop, aRight, aBottom), (bLeft, bTop, bRight, bBottom));
                return;
            }

            switch (side)
            {
                case Side.Top:
                    FillPolygon(
                        surface,
                        color,
                        alpha,
                        new(aLeft, aTop),
                        new(aRight, aTop),
                        new(bRight, bTop),
                        new(bLeft, bTop));
                    return;
                case Side.Bottom:
                    FillPolygon(
                        surface,
                        color,
                        alpha,
                        new(aRight, aBottom),
                        new(aLeft, aBottom),
                        new(bLeft, bBottom),
                        new(bRight, bBottom));
                    return;
                case Side.Left:
                    FillPolygon(
                        surface,
                        color,
                        alpha,
                        new(aLeft, aBottom),
                        new(aLeft, aTop),
                        new(bLeft, bTop),
                        new(bLeft, bBottom));
                    return;
                default:
                    FillPolygon(
                        surface,
                        color,
                        alpha,
                        new(aRight, aTop),
                        new(aRight, aBottom),
                        new(bRight, bBottom),
                        new(bRight, bTop));
                    return;
            }
        }

        void RoundedBand(
            Color color,
            float alpha,
            float from,
            float to,
            Side side,
            (float Left, float Top, float Right, float Bottom) a,
            (float Left, float Top, float Right, float Bottom) b)
        {
            // Taken on along its diagonals past the inner corners. A curved corner reaches further in than
            // the edge is wide, and with nothing on the side beside it that part belongs to this edge. It
            // goes no further than the two curves do, or it would reach the corners across the box, where
            // this edge has nothing and its colour would show in the antialiasing.
            var (left, top, right, bottom) = (b.Left - a.Left, b.Top - a.Top, a.Right - b.Right, a.Bottom - b.Bottom);
            var (width, height) = (a.Right - a.Left, a.Bottom - a.Top);
            var reach = side switch
            {
                Side.Top => MitreReach(Depth(height - bottom, top, radii.TopLeft.Y, radii.TopRight.Y), top, width, left + right),
                Side.Bottom => MitreReach(Depth(height - top, bottom, radii.BottomLeft.Y, radii.BottomRight.Y), bottom, width, left + right),
                Side.Left => MitreReach(Depth(width - right, left, radii.TopLeft.X, radii.BottomLeft.X), left, height, top + bottom),
                _ => MitreReach(Depth(width - left, right, radii.TopRight.X, radii.BottomRight.X), right, height, top + bottom)
            };

            static float Depth(float room, float wide, float first, float second) =>
                MathF.Min(room, MathF.Max(wide, MathF.Max(first, second)));

            if (!float.IsFinite(reach))
            {
                return;
            }

            var far = (
                Left: a.Left + left * reach,
                Top: a.Top + top * reach,
                Right: a.Right - right * reach,
                Bottom: a.Bottom - bottom * reach);

            var wedge = side switch
            {
                Side.Top => new Point[]
                {
                    new(a.Left, a.Top),
                    new(a.Right, a.Top),
                    new(far.Right, far.Top),
                    new(far.Left, far.Top)
                },
                Side.Bottom => [new(a.Right, a.Bottom), new(a.Left, a.Bottom), new(far.Left, far.Bottom), new(far.Right, far.Bottom)],
                Side.Left => [new(a.Left, a.Bottom), new(a.Left, a.Top), new(far.Left, far.Top), new(far.Left, far.Bottom)],
                _ => [new(a.Right, a.Top), new(a.Right, a.Bottom), new(far.Right, far.Bottom), new(far.Right, far.Top)]
            };

            using var clip = new PathBuilder();
            clip.MoveTo(wedge[0]);
            for (var index = 1; index < wedge.Length; index++)
            {
                clip.LineTo(wedge[index]);
            }

            clip.Close();

            using var wedgePath = clip.Build();
            using var _ = surface.PushClip(wedgePath);

            using var builder = new PathBuilder();

            var outerRect = new Rect(a.Left, a.Top, a.Right - a.Left, a.Bottom - a.Top);
            var innerRect = new Rect(b.Left, b.Top, b.Right - b.Left, b.Bottom - b.Top);

            var outside = radii.Deflate(style.BorderTop * from, style.BorderRight * from, style.BorderBottom * from, style.BorderLeft * from);

            if (isClipped && from == 0)
            {
                outside = default;
            }

            outside.Trace(builder, outerRect, clockwise: true);

            // Wound the other way so the non-zero rule cuts it out, and skipped once the band has
            // closed on itself and there is nothing left to remove.
            if (innerRect is {Width: > 0, Height: > 0})
            {
                radii
                    .Deflate(style.BorderTop * to, style.BorderRight * to, style.BorderBottom * to, style.BorderLeft * to)
                    .Trace(builder, innerRect, clockwise: false);
            }

            using var path = builder.Build();
            using var paint = Krilla.Paint.Solid(color);
            surface.SetFill(new Fill(paint, alpha)).DrawPath(path);
        }

        // Clamped the same way the padding box above is, so a border thicker than the box it
        // surrounds collapses to a degenerate rectangle rather than an inside-out one.
        (float Left, float Top, float Right, float Bottom) Nested(float fraction)
        {
            var left = Snap(Math.Min(outer.X + style.BorderLeft * fraction, outer.Right));
            var top = Snap(Math.Min(outer.Y + style.BorderTop * fraction, outer.Bottom));

            return (
                left,
                top,
                Snap(Math.Max(outer.Right - style.BorderRight * fraction, left)),
                Snap(Math.Max(outer.Bottom - style.BorderBottom * fraction, top)));
        }
    }

    /// <summary>Which of the four border edges is being drawn.</summary>
    enum Side
    {
        Top,
        Right,
        Bottom,
        Left
    }

    /// <summary>
    /// The widest dot Chromium draws as a crisp square rather than as an antialiased circle.
    /// </summary>
    /// <remarks>
    /// Measured at ten widths from 1 to 12 pixels. One, two and three come back with no
    /// antialiased pixel anywhere in them — a 3px dot is three solid pixels across — and four
    /// upward are genuine antialiased circles. Where between three and four the switch is made is
    /// not measurable, since a browser rounds a border's width to whole pixels first.
    /// </remarks>
    public const float SquareDot = 3;

    /// <summary>
    /// How much nearer to the last one Chromium puts each round dot than the pattern comes to, which it
    /// does so that the last of them is not lost to rounding.
    /// </summary>
    public const float DotSlack = 0.01f;

    /// <summary>
    /// Adds a round dot.
    /// </summary>
    /// <remarks>
    /// Not a line of dashes with no length and a round cap, which is the usual way to ask for dots.
    /// PDFium makes such a dash a tenth of a pixel long, and each dot is that much further out than the
    /// one before.
    /// </remarks>
    public static void AddDot(PathBuilder builder, float x, float y, float radius)
    {
        var (left, top, right, bottom) = (x - radius, y - radius, x + radius, y + radius);

        builder.MoveTo(right, y);
        CornerCurve.Add(builder, (right, y), (right, bottom), (x, bottom), CornerCurve.Drawn);
        CornerCurve.Add(builder, (x, bottom), (left, bottom), (left, y), CornerCurve.Drawn);
        CornerCurve.Add(builder, (left, y), (left, top), (x, top), CornerCurve.Drawn);
        CornerCurve.Add(builder, (x, top), (right, top), (right, y), CornerCurve.Drawn);
        builder.Close();
    }

    /// <summary>
    /// Whether the style is drawn as a mitred trapezium rather than as a stroked line.
    /// </summary>
    /// <remarks>
    /// The two groups are exactly the ones whose ends have to meet a neighbour cleanly. A solid or
    /// bevelled edge does; a dash, a dot or a double band runs past the corner instead, which is
    /// what <see cref="PaintPatternedEdges"/> draws.
    /// </remarks>
    static bool Mitred(BorderStyleKind kind) =>
        kind is BorderStyleKind.Solid
            or BorderStyleKind.Inset
            or BorderStyleKind.Outset
            or BorderStyleKind.Groove
            or BorderStyleKind.Ridge;

    /// <summary>
    /// Draws every border edge whose style is not solid.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The geometry was measured out of Chrome, which is the only way to get it: CSS says a dashed
    /// border is "a series of square-ended dashes" and leaves every length to the user agent. A
    /// dash is twice the border's width with a gap of its width, so the period is three times the
    /// width — an 8px border repeats every 24 pixels, 16 on and 8 off, and a 3px border every 9. One
    /// thinner than 3px has a dash of three widths and a gap of two.
    /// </para>
    /// <para>
    /// A dot is the border's width across and repeats at twice it, and its SHAPE depends on how
    /// big it is: at or below <see cref="SquareDot"/> pixels Chromium draws a crisp square snapped
    /// to the pixel grid, and above it an antialiased circle. Both are drawn here, because neither
    /// approximates the other — a circle at 3px is a soft blob where the browser has three solid
    /// pixels, and a square at 12px is a visibly different shape.
    /// </para>
    /// <para>
    /// A double border is two bands each a third of the width with a third-width gap between them,
    /// which is why a 6px double reads 2-2-2 down a column of pixels and why <c>border: 1px
    /// double</c> is indistinguishable from solid.
    /// </para>
    /// <para>
    /// The period is then ADJUSTED so the side ends flush, which is what
    /// <see cref="FlushPattern"/> does: the dash keeps its length and the gap gives, because a side is
    /// almost never a whole number of periods long. Left unadjusted, every side ended on a partial
    /// dash and the corners disagreed with the browser by up to a whole period.
    /// </para>
    /// </remarks>
    static void PaintPatternedEdges(Surface surface, ComputedStyle style, Rect outer)
    {
        Edge(style.BorderTopStyle, style.BorderTop, style.BorderTopColor, style.BorderTopAlpha, horizontal: true, near: true);
        Edge(style.BorderBottomStyle, style.BorderBottom, style.BorderBottomColor, style.BorderBottomAlpha, horizontal: true, near: false);
        Edge(style.BorderLeftStyle, style.BorderLeft, style.BorderLeftColor, style.BorderLeftAlpha, horizontal: false, near: true);
        Edge(style.BorderRightStyle, style.BorderRight, style.BorderRightColor, style.BorderRightAlpha, horizontal: false, near: false);

        void Edge(BorderStyleKind kind, float width, Color? color, float alpha, bool horizontal, bool near)
        {
            if (width <= 0 || Mitred(kind) || color is not {} paint)
            {
                return;
            }

            if (kind == BorderStyleKind.Double)
            {
                // Outer band then inner, each a third of the width and each centred within its own
                // third — which puts a third-width gap between them.
                var band = width / 3;
                Line(band, band / 2, paint, null);
                Line(band, width - band / 2, paint, null);
                return;
            }

            // The whole side, corner to corner, which is what the pattern is fitted into. Dashes
            // run past the corner rather than mitring, so this is the border box's own extent.
            var side = horizontal ? outer.Width : outer.Height;

            using var cut = new LayerScope(Cut(surface, style, outer, (kind, paint, alpha), horizontal, near));

            if (kind == BorderStyleKind.Dashed)
            {
                Line(width, width / 2, paint, Dashes(side, width));
                return;
            }

            // A SMALL dot is a snapped square rather than a circle, which is what Chromium draws
            // and is not something either shape can approximate: at three pixels it comes out of
            // the browser with no antialiased pixel anywhere in it.
            if (width <= SquareDot)
            {
                Squares(paint);
                return;
            }

            // A dot is the border's width across and repeats at twice it.
            var dots = FlushPattern(side, width, width);

            using var builder = new PathBuilder();
            AddDots(builder, dots.Count, width + dots.Gap);
            using var round = builder.Build();
            using var ink = Krilla.Paint.Solid(paint);
            surface.SetFill(new Fill(ink, alpha)).DrawPath(round);

            void AddDots(PathBuilder builder, int count, float pitch)
            {
                var radius = width / 2;

                for (var index = 0; index < count; index++)
                {
                    var along = radius + index * (pitch - DotSlack);

                    if (horizontal)
                    {
                        AddDot(builder, outer.X + along, near ? outer.Y + radius : outer.Bottom - radius, radius);
                    }
                    else
                    {
                        AddDot(builder, near ? outer.X + radius : outer.Right - radius, outer.Y + along, radius);
                    }
                }
            }

            void Squares(Color line)
            {
                using var dot = Krilla.Paint.Solid(line);

                foreach (var (along, size) in SquareDots(side, width))
                {
                    var rect = horizontal
                        ? Rectangle.FromSize(
                            outer.X + along,
                            near ? outer.Y : outer.Bottom - width,
                            size,
                            width)
                        : Rectangle.FromSize(
                            near ? outer.X : outer.Right - width,
                            outer.Y + along,
                            width,
                            size);

                    using var path = PdfPath.Rectangle(rect);
                    surface.SetFill(new Fill(dot, alpha)).DrawPath(path);
                }
            }

            void Line(float thickness, float offset, Color line, float[]? dashes)
            {
                var along = near ? offset : -offset;

                using var builder = new PathBuilder();

                if (horizontal)
                {
                    var y = (near ? outer.Y : outer.Bottom) + along;
                    builder.MoveTo(outer.X, y).LineTo(outer.Right, y);
                }
                else
                {
                    var x = (near ? outer.X : outer.Right) + along;
                    builder.MoveTo(x, outer.Y).LineTo(x, outer.Bottom);
                }

                using var path = builder.Build();

                // The fill is cleared first: `DrawPath` applies whichever of the two are set, and
                // a stroked line left with a fill from the previous call would be filled as a
                // degenerate polygon as well.
                surface.SetFill(null);

                using var paint = Krilla.Paint.Solid(line);

                surface.SetStroke(new Stroke(
                    paint,
                    thickness,
                    alpha,
                    LineCap.Butt,
                    DashArray: dashes));

                surface.DrawPath(path);
                surface.SetStroke(null);
            }
        }
    }

    /// <summary>
    /// Clips a dashed or dotted edge to its side of the diagonal at a corner, where the edge it meets there
    /// is of another colour or another kind.
    /// </summary>
    /// <remarks>
    /// Two alike both paint the corner, and so does one that meets a solid or a bevelled edge, which is
    /// drawn over it. An edge cut at one end alone goes a tenth of a pixel past the diagonal, as Chromium's
    /// does.
    /// </remarks>
    static Layer? Cut(
        Surface surface,
        ComputedStyle style,
        Rect outer,
        (BorderStyleKind Kind, Color Color, float Alpha) edge,
        bool horizontal,
        bool near)
    {
        var (left, top, right, bottom) = (style.BorderLeft, style.BorderTop, style.BorderRight, style.BorderBottom);

        var (first, last) = horizontal
            ? (Differs(left, style.BorderLeftStyle, style.BorderLeftColor, style.BorderLeftAlpha),
                Differs(right, style.BorderRightStyle, style.BorderRightColor, style.BorderRightAlpha))
            : (Differs(top, style.BorderTopStyle, style.BorderTopColor, style.BorderTopAlpha),
                Differs(bottom, style.BorderBottomStyle, style.BorderBottomColor, style.BorderBottomAlpha));

        if (!first && !last)
        {
            return null;
        }

        var past = first && last ? 0 : 0.1f;
        var start = first ? -past : 0;
        var end = last ? past : 0;

        using var builder = new PathBuilder();

        if (horizontal)
        {
            var (from, to) = near ? (outer.Y, outer.Y + top) : (outer.Bottom, outer.Bottom - bottom);

            builder
                .MoveTo(outer.X + start, from)
                .LineTo((first ? outer.X + left : outer.X) + start, to)
                .LineTo((last ? outer.Right - right : outer.Right) + end, to)
                .LineTo(outer.Right + end, from);
        }
        else
        {
            var (from, to) = near ? (outer.X, outer.X + left) : (outer.Right, outer.Right - right);

            builder
                .MoveTo(from, outer.Y + start)
                .LineTo(to, (first ? outer.Y + top : outer.Y) + start)
                .LineTo(to, (last ? outer.Bottom - bottom : outer.Bottom) + end)
                .LineTo(from, outer.Bottom + end);
        }

        builder.Close();

        using var path = builder.Build();
        return surface.PushClip(path);

        bool Differs(float width, BorderStyleKind kind, Color? color, float alpha) =>
            width > 0 &&
            !Mitred(kind) &&
            (kind != edge.Kind || color != edge.Color || alpha != edge.Alpha);
    }

    /// <summary>
    /// The colour all four edges share, or null when they do not all paint in one colour.
    /// </summary>
    /// <remarks>
    /// An edge that does not paint at all disqualifies the box, because the shortcut below draws a
    /// closed ring and a missing edge is a gap in it.
    /// </remarks>
    static Color? UniformColor(ComputedStyle style)
    {
        if (style.BorderTop <= 0 || style.BorderRight <= 0 ||
            style.BorderBottom <= 0 || style.BorderLeft <= 0)
        {
            return null;
        }

        if (style.BorderTopAlpha != style.BorderRightAlpha ||
            style.BorderTopAlpha != style.BorderBottomAlpha ||
            style.BorderTopAlpha != style.BorderLeftAlpha)
        {
            return null;
        }

        if (style.BorderTopColor is {} color &&
            style.BorderRightColor == color &&
            style.BorderBottomColor == color &&
            style.BorderLeftColor == color)
        {
            return color;
        }

        return null;
    }

    /// <summary>
    /// Paints a border whose four edges share a colour, as one ring.
    /// </summary>
    /// <remarks>
    /// Not an optimisation — a correctness fix, and the reason a browser has the same special
    /// case. Four separate trapezia abut along the mitre diagonals, and two antialiased edges
    /// meeting on a diagonal do not composite to full coverage: each corner pixel comes out part
    /// transparent, leaving a visible nick in what should be a solid corner. Measured against
    /// Chrome it was about six pixels per corner. Drawn as one ring there are no internal edges to
    /// seam, which is why the corners come out exact.
    /// </remarks>
    static void PaintUniformBorder(
        Surface surface,
        ComputedStyle style,
        Color color,
        float alpha,
        Rect outer,
        float innerLeft,
        float innerTop,
        float innerRight,
        float innerBottom,
        bool isClipped = false)
    {
        var radii = RoundedBox.Resolve(style, outer);

        // Each inner radius is the outer one less the edge it runs along, floored at zero, so a corner
        // rounded less than its border is thick comes to a square inner corner.
        PaintRing(
            surface,
            isClipped ? default : radii,
            outer,
            radii.Deflate(style.BorderTop, style.BorderRight, style.BorderBottom, style.BorderLeft),
            new(innerLeft, innerTop, innerRight - innerLeft, innerBottom - innerTop),
            color,
            alpha);
    }

    /// <summary>
    /// Fills what lies between two rounded rectangles.
    /// </summary>
    /// <remarks>
    /// One of the same width all the way round is STROKED along its middle, which is what a browser
    /// puts in its PDF, and the two come out a few shades apart at a rounded corner.
    /// </remarks>
    static void PaintRing(
        Surface surface,
        RoundedBox outside,
        Rect outer,
        RoundedBox inside,
        Rect inner,
        Color color,
        float alpha)
    {
        using var builder = new PathBuilder();
        using var paint = Krilla.Paint.Solid(color);

        if (outside.IsRounded &&
            Thickness() is {} thickness)
        {
            var half = thickness / 2;

            outside
                .Deflate(half, half, half, half)
                .Trace(builder, outer.Deflate(half, half, half, half), clockwise: true);

            using var middle = builder.Build();

            surface
                .SetFill(null)
                .SetStroke(new Stroke(paint, thickness, alpha))
                .DrawPath(middle)
                .SetStroke(null);

            return;
        }

        Add(outside, outer, clockwise: true);

        // Wound the other way, so the non-zero rule cuts it out. Skipped when the ring has swallowed
        // the box whole and there is nothing left to cut.
        if (inner is {Width: > 0, Height: > 0})
        {
            Add(inside, inner, clockwise: false);
        }

        using var path = builder.Build();
        surface.SetFill(new Fill(paint, alpha)).DrawPath(path);

        void Add(RoundedBox radii, Rect rect, bool clockwise)
        {
            if (radii.IsRounded)
            {
                radii.Trace(builder, rect, clockwise);
                return;
            }

            AddRectangle(builder, rect.X, rect.Y, rect.Right, rect.Bottom, clockwise);
        }

        // The width of the ring, or null where it is not the same all round, corners included.
        float? Thickness()
        {
            var width = inner.X - outer.X;

            if (width <= 0 ||
                inner is not {Width: > 0, Height: > 0} ||
                inner.Y - outer.Y != width ||
                outer.Right - inner.Right != width ||
                outer.Bottom - inner.Bottom != width ||
                !Follows(outside.TopLeft, inside.TopLeft) ||
                !Follows(outside.TopRight, inside.TopRight) ||
                !Follows(outside.BottomRight, inside.BottomRight) ||
                !Follows(outside.BottomLeft, inside.BottomLeft))
            {
                return null;
            }

            return width;

            bool Follows((float X, float Y) large, (float X, float Y) small)
            {
                if (large == (0, 0) &&
                    small == (0, 0))
                {
                    return true;
                }

                return Math.Abs(large.X - large.Y) < .01f &&
                       Math.Abs(small.X - small.Y) < .01f &&
                       Math.Abs(large.X - small.X - width) < .01f;
            }
        }
    }

    /// <summary>Adds a rectangular contour wound in the given direction.</summary>
    /// <remarks>
    /// Built from segments rather than through <see cref="PathBuilder.AddRectangle"/> because the
    /// winding is the whole point here, and a rectangle primitive does not let the caller choose
    /// it.
    /// </remarks>
    static void AddRectangle(
        PathBuilder builder,
        float left,
        float top,
        float right,
        float bottom,
        bool clockwise)
    {
        builder.MoveTo(left, top);

        if (clockwise)
        {
            builder.LineTo(right, top);
            builder.LineTo(right, bottom);
            builder.LineTo(left, bottom);
        }
        else
        {
            builder.LineTo(left, bottom);
            builder.LineTo(right, bottom);
            builder.LineTo(right, top);
        }

        builder.Close();
    }

    /// <summary>Fills a closed polygon with a solid colour.</summary>
    /// <summary>
    /// Where the square dots of a line go, and how long each is.
    /// </summary>
    /// <remarks>
    /// A dot and the space after it are the same number of whole pixels all the way along. What does not
    /// come out even is taken up at the two ends, in the first and the last space or in the dots beside
    /// them, by a pixel and no more. Measured at every length from 40 to 51 and each of the three widths.
    /// </remarks>
    static IEnumerable<(float At, float Size)> SquareDots(float length, float width)
    {
        var (first, start, end, last) = (width, length % (width * 2)) switch
        {
            (1, 0) => (1, 0, 0, 0),
            (2, 0) or (3, 1) => (0, -1, -1, 0),
            (2, 1) or (3, 2) => (0, -1, 0, 0),
            (2, 3) or (3, 4) => (0, 1, 0, 0),
            (3, 0) => (1, 0, 1, 1),
            (3, 5) => (0, 1, 1, 0),
            _ => (0, 0, 0, 0)
        };

        var final = length - width - last;

        if (final < width + first)
        {
            yield return (0, length);
            yield break;
        }

        yield return (0, width + first);

        for (var at = width * 2 + first + start; at + width * 2 + end <= final; at += width * 2)
        {
            yield return (at, width);
        }

        yield return (final, width + last);
    }

    /// <summary>
    /// How many dashes fit <paramref name="length"/> exactly, and the gap that makes them.
    /// </summary>
    /// <param name="length">The side's length, corner to corner.</param>
    /// <param name="dash">The dash's own length, which is held fixed.</param>
    /// <param name="wanted">The gap the pattern asks for, which is what the result is chosen near.</param>
    /// <remarks>
    /// <para>
    /// Chromium's rule, and it is the DASH that is held rather than the gap: two counts bracket the
    /// side — the most dashes that fit at the requested gap, and one more — and whichever leaves a
    /// gap closer to the one asked for wins. A 266px side under a 6px dash and a 3px gap takes 30
    /// dashes at 2.97 rather than 29 at 3.29, so the last dash ends on the corner.
    /// </para>
    /// <para>
    /// A side has one gap FEWER than it has dashes, because both ends carry a dash. Dividing by the
    /// dash count instead leaves the side ending on a gap, which is a whole period out at the far
    /// corner and looks like a phase error rather than a counting one.
    /// </para>
    /// </remarks>
    public static (int Count, float Gap) FlushPattern(float length, float dash, float wanted)
    {
        if (length <= 0 || dash <= 0 || wanted <= 0)
        {
            return (0, wanted);
        }

        // The last dash has no gap after it to fit.
        var fewer = MathF.Floor((length + wanted) / (dash + wanted));

        if (fewer < 1)
        {
            return (1, wanted);
        }

        var narrow = Spread(fewer + 1);

        // A single dash has no gap to give, so it keeps the one asked for.
        var wide = fewer > 1 ? Spread(fewer) : wanted;

        if (narrow > 0 &&
            (fewer < 2 || MathF.Abs(narrow - wanted) <= MathF.Abs(wide - wanted)))
        {
            return ((int) fewer + 1, narrow);
        }

        return ((int) fewer, wide);

        // One dash at each end and the rest shared out between them.
        float Spread(float count) =>
            (length - count * dash) / (count - 1);
    }

    /// <summary>
    /// The dash and the gap of a dashed side, or null where it is too short for two dashes and is drawn
    /// without a gap.
    /// </summary>
    /// <remarks>
    /// Measured. A side with room for two dashes and less than a whole gap between them has both drawn
    /// smaller, in proportion.
    /// </remarks>
    public static float[]? Dashes(float side, float width)
    {
        var (dash, gap) = width < 3 ? (width * 3, width * 2) : (width * 2, width);

        if (side <= 2 * dash)
        {
            return null;
        }

        var pair = 2 * dash + gap;

        if (side <= pair)
        {
            return [dash * side / pair, gap * side / pair];
        }

        return [dash, FlushPattern(side, dash, gap).Gap];
    }

    static void FillPolygon(Surface surface, Color color, float alpha, params ReadOnlySpan<Point> points)
    {
        using var path = PdfPath.Polygon(points);
        using var paint = Krilla.Paint.Solid(color);
        surface.SetFill(new Fill(paint, alpha)).DrawPath(path);
    }

    /// <summary>
    /// Draws a list item's marker.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Culled against where the NEXT page starts rather than against the paper, on the same
    /// reasoning as a line box: a marker belongs to the line it sits on, and drawing it on the
    /// sheet that line was moved off leaves a bullet with nothing beside it.
    /// </para>
    /// <para>
    /// A counter marker is a positioned run like any other text, so it goes through
    /// <see cref="PaintRun"/> and is drawn with the very glyphs it was measured with.
    /// </para>
    /// </remarks>
    static void PaintMarker(Surface surface, LayoutBox box, float top, float pageEnd, PageSlice page)
    {
        if (box.Marker is not {} marker ||
            marker.Bounds.Bottom < top ||
            marker.Bounds.Y >= pageEnd)
        {
            return;
        }

        // Against a repeated header it is the marker's MIDDLE that says which page it belongs to.
        // A counter's bounds are its em box, which under a tight `line-height` hangs out of the
        // line at both ends, so the last marker of the page before reaches past its own row.
        var upper = marker.Bounds with
        {
            Height = marker.Bounds.Height / 2
        };

        if (page.Ended(upper))
        {
            return;
        }

        // A counter marker is the item's LABEL — PDF's `Lbl`, which is content — while a disc, a
        // circle and a square are artifacts: a reader announcing "bullet" before every item would
        // be announcing what the list's own tag already said, where "3." says which item this is.
        if (marker.Run is {} run)
        {
            using var label = Label(surface, page, box.Selector, box.Order);

            if (ListMarkers.FirstLine(box) is not {} line)
            {
                PaintRun(surface, run);
                return;
            }

            if (box.Style.ListStylePosition != ListStylePositionKind.Inside)
            {
                PaintRun(surface, run with {Y = Baseline(line, run)});
                return;
            }

            // One inside is part of the text, and underlined with it. The space after it is dropped where
            // nothing else is on the line.
            var words = run;

            if (line is {Runs.Count: 0, Images.Count: 0, Boxes.Count: 0} &&
                ListMarkers.Advance(box.Style, run.Face, marker).Space is {} space)
            {
                words = run with {Width = run.Width - space};
            }

            DecorationPainter.Under(surface, line, words);
            PaintRun(surface, run with {Y = Baseline(line, run)});
            DecorationPainter.Over(surface, line, words);
            return;
        }

        using var _ = Artifact(surface, page);

        var bounds = Pixels(marker.Bounds);
        var color = box.Style.Color;

        if (marker.Kind == ListStyleKind.Square)
        {
            surface.FillRectangle(
                Rectangle.FromSize(bounds.X, bounds.Y, bounds.Width, bounds.Height),
                color);
            return;
        }

        var centreX = bounds.X + bounds.Width / 2;
        var centreY = bounds.Y + bounds.Height / 2;

        using var builder = new PathBuilder();
        AddCircle(builder, centreX, centreY, bounds.Width / 2);
        using var path = builder.Build();

        if (marker.Kind == ListStyleKind.Disc)
        {
            surface.SetFill(color).DrawPath(path);
            return;
        }

        // A hollow marker is the SAME circle, stroked one unit wide rather than filled — which is
        // why its ink reaches half a unit further out on every side than a disc of the same
        // nominal size. Stroking rather than filling a ring of two contours is not a stylistic
        // choice: it is what the browser puts in its PDF, and both sides of the corpus comparison
        // are rasterised by PDFium, so constructing the shape the same way is what makes the
        // pixels come out the same.
        //
        // The fill is cleared first because a path is drawn with whatever fill and stroke are
        // active, and the stroke afterwards so nothing later on the page is outlined.
        surface
            .SetFill(null)
            .SetStroke(color)
            .DrawPath(path)
            .SetStroke(null);
    }

    /// <summary>
    /// Adds a circular contour, as the four cubics every renderer approximates a circle with.
    /// </summary>
    /// <remarks>
    /// The control points sit <c>kappa</c> of the radius beyond each quadrant end, the constant
    /// that makes a cubic hug a quarter circle to within about one part in ten thousand — far
    /// below a pixel at any size a marker is drawn at.
    /// </remarks>
    static void AddCircle(PathBuilder builder, float x, float y, float radius)
    {
        const float kappa = 0.5522847498307936f;

        var pull = radius * kappa;

        builder.MoveTo(x + radius, y);
        builder.CubicTo(x + radius, y + pull, x + pull, y + radius, x, y + radius);
        builder.CubicTo(x - pull, y + radius, x - radius, y + pull, x - radius, y);
        builder.CubicTo(x - radius, y - pull, x - pull, y - radius, x, y - radius);
        builder.CubicTo(x + pull, y - radius, x + radius, y - pull, x + radius, y);
        builder.Close();
    }

    /// <summary>
    /// Draws a replaced element's content into its content box under <c>object-fit</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The four values differ only in what rectangle the image is drawn into, and every one of them
    /// was checked against Chrome with a 64x32 image in a 160x60 box: <c>fill</c> stretches to the
    /// whole box, <c>contain</c> gives 120x60 centred, <c>cover</c> gives 160x80 clipped, and
    /// <c>none</c> gives 64x32 centred. The centring is <c>object-position</c>'s initial value,
    /// which is the centre.
    /// </para>
    /// <para>
    /// A clip is pushed only where the content can reach outside the box, which is
    /// <c>cover</c> and an oversized <c>none</c>. It is not free — every clip is a graphics state
    /// push in the PDF — and <c>fill</c> and <c>contain</c> never need one.
    /// </para>
    /// </remarks>
    static void PaintReplaced(Surface surface, ImageData image, Rect border, Rect content, ComputedStyle style)
    {
        using var rounded = new LayerScope(Rounded(surface, style, border, Pixels(content)));
        var fit = style.ObjectFit;

        // An `<svg>` in the document fits itself into its box, and `object-fit` has no say in it.
        if (fit == ObjectFitKind.Fill || image.IsInline || image.Width <= 0 || image.Height <= 0)
        {
            PaintImage(surface, image, content);
            return;
        }

        var (ownWidth, ownHeight) = image.Within(content.Width, content.Height);
        var horizontal = content.Width / ownWidth;
        var vertical = content.Height / ownHeight;

        var scale = fit switch
        {
            ObjectFitKind.Contain => MathF.Min(horizontal, vertical),
            ObjectFitKind.Cover => MathF.Max(horizontal, vertical),
            ObjectFitKind.ScaleDown => MathF.Min(1, MathF.Min(horizontal, vertical)),
            _ => 1f
        };

        var width = ownWidth * scale;
        var height = ownHeight * scale;

        var bounds = new Rect(
            content.X + Place(style.ObjectPositionX, content.Width, width),
            content.Y + Place(style.ObjectPositionY, content.Height, height),
            width,
            height);

        if (width <= content.Width &&
            height <= content.Height)
        {
            PaintImage(surface, image, bounds);
            return;
        }

        using var clipPath = PdfPath.Rectangle(
            Rectangle.FromSize(content.X, content.Y, content.Width, content.Height));
        using var clip = surface.PushClip(clipPath);

        PaintImage(surface, image, bounds);
    }

    /// <summary>
    /// Draws an image into <paramref name="bounds"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// krilla stretches an image to whatever size it is given without preserving the aspect ratio,
    /// which is what lets the rectangle its caller computed decide the shape on its own.
    /// </para>
    /// <para>
    /// The one place the two kinds of image differ. Everything upstream — replaced sizing,
    /// <c>object-fit</c>, background tiling — has already reduced its question to a rectangle,
    /// and krilla-svg fills one the same way krilla's image drawing does.
    /// </para>
    /// </remarks>
    static void PaintImage(Surface surface, ImageData image, Rect bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        // Snapped to whole pixels the way a block fill and a background image already are, and for
        // the same reason: the browser draws an image edge on a pixel boundary, and left fractional
        // the rasteriser reading the PDF picks up a column of half-covered pixels along the edge
        // that the reference does not have. Snapped at each EDGE rather than by rounding the size,
        // or a box at x=10.5 with width 63 comes out a pixel narrower than the same box at x=10.
        var left = Snap(bounds.X);
        var top = Snap(bounds.Y);

        var rectangle = Rectangle.FromSize(
            left,
            top,
            Snap(bounds.Right) - left,
            Snap(bounds.Bottom) - top);

        if (image.IsVector)
        {
            surface.DrawSvg(image.SvgFor(bounds.Width, bounds.Height), rectangle);
            return;
        }

        surface.DrawImage(image.Image, rectangle);
    }

    /// <summary>
    /// Adds a link annotation over <paramref name="run"/>, when it sits inside an anchor.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The rectangle covers the run's em box — ascent above the baseline, descent below — rather
    /// than the whole line box. A line can be much taller than its text under a generous
    /// <c>line-height</c>, and a link that reaches into the blank space above and below its own
    /// words is clickable where nothing appears clickable.
    /// </para>
    /// <para>
    /// A <c>#fragment</c> becomes an internal link when the document actually has that id, and no
    /// annotation at all when it does not — a link that silently goes to the wrong page is worse
    /// than one that is absent.
    /// </para>
    /// <para>
    /// With a structure tree, the annotation is added TAGGED and recorded against the anchor's own
    /// selector, so it lands under the same <c>Link</c> element the anchor's text does — which is
    /// what PDF asks for and what lets a reader announce the two together. The anchor's selector is
    /// carried on the run rather than read off it: a run takes the INNERMOST inline element's path,
    /// so an anchor holding a <c>&lt;b&gt;</c> is named by nothing the run itself carries.
    /// </para>
    /// </remarks>
    static void PaintLink(Surface surface, TextRun run, PageSlice page, Func<Rect, Rect> toPage)
    {
        if (run.Link is not {Href.Length: > 0} anchor || run.Width <= 0)
        {
            return;
        }

        var href = anchor.Href;
        var area = toPage(InlineMetrics.Bounds(run));
        var bounds = Rectangle.FromSize(area.X, area.Y, area.Width, area.Height);

        if (!href.StartsWith('#'))
        {
            if (page.Tags is {} external)
            {
                external.Record(anchor.Selector, run.Order, surface.AddTaggedLink(bounds, href));
                return;
            }

            surface.AddLink(bounds, href);
            return;
        }

        if (page.Links is not {} links || !links.TryResolve(href[1..], out var index, out var target))
        {
            return;
        }

        if (page.Tags is {} tags)
        {
            tags.Record(anchor.Selector, run.Order, surface.AddTaggedLink(bounds, index, target));
            return;
        }

        surface.AddLink(bounds, index, target);
    }

    /// <summary>
    /// The baseline a run is drawn from: the top of its line on a whole pixel, and how far down the
    /// line it is on another.
    /// </summary>
    /// <remarks>
    /// Measured. Rounding the two together puts the text of every other line with a <c>&lt;sup&gt;</c>
    /// in it a pixel low, such a line being a third of a pixel taller than a whole number. In an inline
    /// element it is the outermost one that goes on a whole pixel, and what is in it moves along, so
    /// text raised by half a pixel comes out a row lower there than it does beside that element.
    /// </remarks>
    static float Baseline(LineBox line, TextRun run)
    {
        var baseline = run.Y - line.Bounds.Y;

        if (run.Backdrops is {Count: > 0} backdrops)
        {
            var outer = baseline + backdrops[^1].Offset;
            baseline += Snap(outer) - outer;
        }

        return Snap(line.Bounds.Y) + Snap(baseline);
    }

    static void PaintRun(Surface surface, TextRun run)
    {
        if (run.Text.Length == 0)
        {
            return;
        }

        if (run.Glyphs is not {Count: > 0} glyphs)
        {
            return;
        }

        using var paint = Krilla.Paint.Solid(run.Style.Color);
        surface.SetFill(new Fill(paint, run.Style.TextAlpha));

        // The very glyphs the line was measured with, so what is painted is what was laid out.
        // Drawn from the baseline, which is where krilla positions a run's origin.
        surface.DrawGlyphs(
            new(run.X, run.Y),
            run.Face.Font,
            run.Style.FontSize,
            run.Text,
            glyphs);
    }
}
